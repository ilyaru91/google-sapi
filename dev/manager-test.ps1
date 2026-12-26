# Runs the real install, package and uninstall code against a temporary folder and the current user's registry.
param([Parameter(Mandatory)][string]$Temp)
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$app = "$(Split-Path $PSScriptRoot)\out\app"; $inst = "$Temp\Program Files\inst"; if (Test-Path $inst) { throw 'temporary folder is not empty' }
$asm = [Reflection.Assembly]::LoadFrom("$app\GoogleSapi.exe"); Add-Type -AssemblyName System.Windows.Forms
$any = [Reflection.BindingFlags]'NonPublic,Public,Static,Instance'; $core = $asm.GetType('GoogleSapi.Manager.Core')
function Put($n, $v) { $core.GetField($n, $any).SetValue($null, $v) }
function Call($n, [object[]]$a) { try { $core.GetMethod($n, $any).Invoke($null, $a) } catch { throw $_.Exception.GetBaseException() } }
Put Installed $inst; Put Here $app; Put Staging "$Temp\staging"; $lnk = Join-Path $Temp (Split-Path $core.GetField('Shortcut', $any).GetValue($null) -Leaf); "shortcut name: $(Split-Path $lnk -Leaf)"; Put Shortcut $lnk; Put Hive ([Microsoft.Win32.RegistryHive]::CurrentUser)
$tok = 'HKCU:\Software\Microsoft\Speech\Voices\Tokens'; $un = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GoogleSapi'
$cls = 'HKCU:\Software\Classes\CLSID\{7E0B5C1D-3C5E-4B52-9C59-5B8B0E0C6A11}'
function State($what) { $t = @(Get-ChildItem $tok -EA SilentlyContinue | Where-Object PSChildName -like 'GoogleSapi_*').Count; "${what}: voices $t, files: $((Get-ChildItem "$inst\voices" -EA SilentlyContinue).Name -join ' ')" }
$noDownload = [Action[int]] { param($p) throw 'must not download' }
function Speak($id) {
    $t = New-Object -ComObject SAPI.SpObjectToken; $t.SetId("HKEY_CURRENT_USER\Software\Microsoft\Speech\Voices\Tokens\GoogleSapi_$($id -replace ':','_')", '', $false)
    $v = New-Object -ComObject SAPI.SpVoice; $v.Voice = $t; $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m
    [void]$v.Speak('Кнопка', 0); "speaks as '$($t.GetDescription())': $($m.GetData().Length) bytes"
}
try {
    Call Install; "installed: exe $(Test-Path "$inst\GoogleSapi.exe"), class $(Test-Path $cls), uninstall entry $(Test-Path $un), shortcut $(Test-Path $lnk)"
    $dir = (New-Object -ComObject Shell.Application).NameSpace($Temp); $l = $dir.ParseName((Split-Path $lnk -Leaf)).GetLink; "shortcut opens: $($l.Path), folder $($l.WorkingDirectory), correct $($l.Path -eq "$inst\GoogleSapi.exe")"
    Put Here $inst; State 'after install'
    New-Item -ItemType Directory -Force "$Temp\staging" | Out-Null
    foreach ($ps in 'System32', 'SysWOW64') { & "$env:windir\$ps\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -File "$PSScriptRoot\like-nvda.ps1" }
    $cat = Call Load @($inst); $pk = $cat.GetType().GetField('Packages', $any).GetValue($cat); $N = 'ru-ru-x-multi-seanet'; $B = 'ru-ru-x-multi'; $H = 'he-il-x-multi'
    Call Remove @($B); State 'delete Russian base package (takes Natural with it)'
    Call Fetch @($cat, $pk[$N], $noDownload); Call Add @($N, "$Temp\staging"); State 'add whole Natural package'
    Speak "${N}:dfc"
    Call Remove @("${N}:dfc"); State 'remove one voice'
    Call Remove @($N); State 'delete Natural package'
    Call Fetch @($cat, $pk[$N], $noDownload); Call Add @("${N}:dfc", "$Temp\staging"); Call Add @($B, "$Temp\staging"); State 'one Natural voice + base package'
    Call Refresh @(,$cat)
    $w = [Activator]::CreateInstance($asm.GetType('GoogleSapi.Manager.Window'), $any, $null, @($cat), $null)
    $w.StartPosition = 'Manual'; $w.Location = New-Object Drawing.Point -30000, -30000; $w.ShowInTaskbar = $false; $w.Show()
    function G($n) { $w.GetType().GetField($n, $any).GetValue($w) }
    $s = G search; $l = G packages; $vl = G voices
    "all packages: $($l.Items.Count), selected '$($l.SelectedItem)'"
    foreach ($q in 'иврит', 'he-IL', 'русский', 'en-US', 'zzzz') { $s.Text = $q; "search '$q':"; foreach ($i in $l.Items) { "   $i" }; "   buttons: " + (('get', 'drop', 'play', 'add', 'remove' | Where-Object { (G $_).Enabled }) -join ' ') + ", voices $($vl.Items.Count)" }
    $s.Text = ''; (G onlyLocal).Checked = $true; "only downloaded: $($l.Items.Count)"; (G onlyLocal).Checked = $false
    $c = $s; $seen = @(); while ($c) { if ($c.CanSelect -and $c.TabStop) { $seen += "$($c.GetType().Name):$($c.AccessibilityObject.Name)" }; $c = $w.GetNextControl($c, $true) }; 'Tab: ' + ($seen -join ' > ')
    $w.Dispose()
    Call Remove @($B); State 'delete base package (Natural voice depends on it)'
    foreach ($bad in 'nope', '..\x:y') { try { Call Remove @($bad); "BAD accepted $bad" } catch { "refused '$bad': $($_.Exception.Message)" } }
    Call Uninstall; "uninstalled: class $(Test-Path $cls), entry $(Test-Path $un), shortcut $(Test-Path $lnk)"; State 'after uninstall'
    "left until restart: $((Get-ChildItem $inst -Recurse -EA SilentlyContinue).Name -join ' ')"
    Put Here $app; Call Install; Put Here $inst; State 'reinstalled at once'; Call Remove @('he-il-x-multi'); Put Here $app; Call Install; Put Here $inst; State 'update after deleting Hebrew'; Call Uninstall; State 'uninstalled again'
} finally {
    foreach ($k in $cls, $un) { if (Test-Path $k) { Remove-Item -Recurse -Force $k } }
    Get-ChildItem $tok -EA SilentlyContinue | Where-Object PSChildName -like 'GoogleSapi_*' | Remove-Item -Recurse -Force
}
