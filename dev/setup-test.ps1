# Installs, updates while a program is speaking, and uninstalls, with the real installer built by "build.sh test".
# Works in a temporary folder and in the registry of the current user.
param([Parameter(Mandatory)][string]$Temp, [string]$Version = '1.12')
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path $PSScriptRoot; $inst = "$Temp\Program Files\app"; if (Test-Path $inst) { throw 'temporary folder is not empty' }
$sk = 'Software\Microsoft\Speech\Voices\Tokens\GoogleSapi'; $cls = 'HKCU:\Software\Classes\CLSID\{7E0B5C1D-3C5E-4B52-9C59-5B8B0E0C6A11}'
$entry = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GoogleSapiTest_is1'
function State($what) {
    $a = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("$sk\Attributes")
    "${what}: version $((Get-ItemProperty $entry -EA SilentlyContinue).DisplayVersion), class $(Test-Path $cls), voice $(if ($a) { $a.GetValue('VoiceId') + ' auto ' + $a.GetValue('Auto') } else { 'none' }), shortcut $(Test-Path "$Temp\Program Files\Google Voices test.lnk")"
    "   files: $((Get-ChildItem $inst -EA SilentlyContinue | ForEach-Object { $_.Name -replace '\.[0-9a-f]{32}\.', '.*.' }) -join ' ') | voices: $((Get-ChildItem "$inst\voices" -EA SilentlyContinue).BaseName -join ' ')"
}
function Setup($v, $lang) { $t = [Diagnostics.Stopwatch]::StartNew()
    $p = Start-Process "$root\out\test\GoogleSapi-Setup-$v.exe" -PassThru -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LANG=$lang", "/DIR=`"$inst`"", "/LOG=`"$Temp\setup-$v.log`""
    $null = $p.Handle; if (-not $p.WaitForExit(60000)) { throw 'the installer hangs' }; "setup $v ($lang): exit code $($p.ExitCode), $([int]$t.Elapsed.TotalSeconds) s" }
# A program that keeps the engine loaded and speaks when asked, as NVDA does.
Set-Content "$Temp\speaker.ps1" -Encoding UTF8 @'
param($Dir)
$token = New-Object -ComObject SAPI.SpObjectToken; $token.SetId('HKEY_CURRENT_USER\Software\Microsoft\Speech\Voices\Tokens\GoogleSapi', '', $false)
$v = New-Object -ComObject SAPI.SpVoice; $v.Voice = $token; $n = 0
while (-not (Test-Path "$Dir\stop")) {
    if (Test-Path "$Dir\say") { Remove-Item "$Dir\say"; $n++
        try { $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 22; $v.AudioOutputStream = $m; [void]$v.Speak('Проверка голоса', 0); $r = "$([int]($m.GetData().Length / 44.1)) ms of sound" } catch { $r = "ERROR $($_.Exception.Message)" }
        Set-Content "$Dir\said$n.tmp" $r; Rename-Item "$Dir\said$n.tmp" "said$n" }
    Start-Sleep -Milliseconds 50 }
'@
function Speaker($name) { New-Item "$Temp\$name" -ItemType Directory | Out-Null
    $p = Start-Process powershell.exe -PassThru -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$Temp\speaker.ps1`" -Dir `"$Temp\$name`""; @{ Dir = "$Temp\$name"; P = $p; N = 0 } }
function Ask($s, $what) { $s.N++; $f = "$($s.Dir)\said$($s.N)"; New-Item "$($s.Dir)\say" -ItemType File | Out-Null
    $end = (Get-Date).AddSeconds(25); while (-not (Test-Path $f) -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 50 }; "   ${what}: $(if (Test-Path $f) { Get-Content $f } else { 'NO ANSWER' })" }
$all = @()
try {
    Setup $Version 'ru'; State 'fresh install'
    New-Item "$inst\voices" -ItemType Directory -Force | Out-Null
    foreach ($v in 'ru-ru-x-multi', 'he-il-x-multi') { Copy-Item "$root\out\app\voices\$v.zvoice" "$inst\voices" }
    Start-Process "$inst\GoogleSapi.exe" '--register' -Wait; [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey("$sk\Attributes", $true).SetValue('VoiceId', 'ru-ru-x-multi:dfc'); State 'with voices'
    $old = Speaker 'old'; $all += $old; Ask $old 'a program speaks'
    Setup '9.9' 'he'; State 'updated while the program holds the engine'
    Ask $old 'the same program after the update'
    $new = Speaker 'new'; $all += $new; Ask $new 'a program started after the update'
    foreach ($s in $all) { New-Item "$($s.Dir)\stop" -ItemType File | Out-Null; [void]$s.P.WaitForExit(5000) }
    Expand-Archive "$root\out\test\bridge.zip" "$Temp\update"; $env:GOOGLESAPI_TEST = $inst
    $p = Start-Process "$Temp\update\GoogleSapi\GoogleSapi.exe" '--install' -PassThru; $null = $p.Handle; if (-not $p.WaitForExit(60000)) { throw 'the update of 1.3 hangs' }; "the way version 1.3 updates: exit code $($p.ExitCode)"
    State 'installed again that way, nothing holds the engine'
    $new = Speaker 'third'; $all += $new; Ask $new 'a program speaks'
    $t = [Diagnostics.Stopwatch]::StartNew(); Start-Process "$inst\unins000.exe" '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait
    while ((Test-Path "$inst\unins000.exe") -and $t.Elapsed.TotalSeconds -lt 20) { Start-Sleep -Milliseconds 100 }; State 'uninstalled while a program holds the engine'
    "background processes left: $(@(Get-Process node -EA SilentlyContinue | Where-Object { $_.Path -like "$Temp*" }).Count)"
} finally {
    foreach ($s in $all) { if (-not $s.P.HasExited) { New-Item "$($s.Dir)\stop" -ItemType File -Force | Out-Null; if (-not $s.P.WaitForExit(5000)) { $s.P.Kill() } } }
    Get-Process node -EA SilentlyContinue | Where-Object { $_.Path -like "$Temp*" } | Stop-Process -Force
    foreach ($k in $cls, $entry, "HKCU:\$sk", 'HKCU:\Software\GoogleSapi') { if (Test-Path $k) { Remove-Item -Recurse -Force $k } }
}
