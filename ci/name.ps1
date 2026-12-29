# 1.15 over 1.14: the new name everywhere, nothing left of the old one, the voice still speaks.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8; $i = "$env:ProgramFiles\GoogleSapi"
function Look($w) {
  $script:links = @(Get-ChildItem "$env:ProgramData\Microsoft\Windows\Start Menu\Programs" -Recurse -Filter *.lnk | Where-Object Name -match 'SAPI').Name -join ' | '
  $script:tasks = @(schtasks /Query /FO CSV | Select-String 'SAPI' | ForEach-Object { "$_".Split(',')[0] }) -join ' | '
  $script:apps = @(Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' | Where-Object DisplayName -match 'SAPI' | ForEach-Object { "$($_.DisplayName) $($_.DisplayVersion)" }) -join ' | '
  "${w}: shortcut [$links] task [$tasks] in Settings [$apps]" }
function Speaks { $v = New-Object -ComObject SAPI.SpVoice; $v.Voice = @($v.GetVoices() | Where-Object { $_.GetDescription() -like 'Google TTS*' })[0]; $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak('one two three 12345', 0); $n = [int]($m.GetData().Length / 48); "speaks $n ms"; if ($n -lt 500) { throw 'silent' } }
New-Item "$i\voices" -ItemType Directory -Force | Out-Null; Copy-Item devdata\voices\ru-ru-x-multi.zvoice "$i\voices"; Start-Process "$i\GoogleSapi.exe" '--register' -Wait
Set-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes' VoiceId 'ru-ru-x-multi:dfc'
Look '1.14'
$p = Start-Process (Get-Item out\release\GoogleSapi-Setup-1.15.exe).FullName '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait; if ($p.ExitCode) { throw 'setup' }
Look '1.15'; Speaks
if ("$links$tasks$apps" -match 'Google Voices' -or $links -ne 'SAPI Link for Google TTS.lnk' -or $apps -ne 'SAPI Link for Google TTS 1.15' -or $tasks -notmatch 'SAPI Link for Google TTS updates') { throw 'names' }
$g = Start-Process "$i\GoogleSapi.exe" '--first', 'ru' -PassThru; Start-Sleep 6; $g.Refresh(); "window: $($g.MainWindowTitle)"; $g.Kill()
Start-Process "$i\unins000.exe" '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait; Start-Sleep 5; Look 'removed'; if ("$links$tasks$apps") { throw 'left behind' }
