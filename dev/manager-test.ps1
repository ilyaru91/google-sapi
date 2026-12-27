# Runs the real install, package and uninstall code against a temporary folder and the current user's registry.
param([Parameter(Mandatory)][string]$Temp)
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$app = "$(Split-Path $PSScriptRoot)\out\app"; $inst = "$Temp\Program Files\inst"; if (Test-Path $inst) { throw 'temporary folder is not empty' }
$asm = [Reflection.Assembly]::LoadFrom("$app\GoogleSapi.exe"); Add-Type -AssemblyName System.Windows.Forms
$any = [Reflection.BindingFlags]'NonPublic,Public,Static,Instance'; $core = $asm.GetType('GoogleSapi.Manager.Core')
function Put($n, $v) { $core.GetField($n, $any).SetValue($null, $v) }
function Call($n, [object[]]$a) { try { $core.GetMethod($n, $any).Invoke($null, $a) } catch { throw $_.Exception.GetBaseException() } }
Put Installed $inst; Put Here $app; Put Staging "$Temp\staging"; Put Hive ([Microsoft.Win32.RegistryHive]::CurrentUser)
$tok = 'HKCU:\Software\Microsoft\Speech\Voices\Tokens'; function Copy-App { foreach ($f in 'GoogleSapi.exe', 'GoogleSapiEngine.dll', 'node.exe') { if (Test-Path "$inst\$f") { Call Free @("$inst\$f") } }; New-Item $inst -ItemType Directory -Force | Out-Null; Get-ChildItem $app | Where-Object { $_.Name -ne 'voices' -or -not (Test-Path "$inst\voices") } | Copy-Item -Destination $inst -Recurse -Force }   # what the installer does
$un = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\GoogleSapi'
$cls = 'HKCU:\Software\Classes\CLSID\{7E0B5C1D-3C5E-4B52-9C59-5B8B0E0C6A11}'
$hk = [Microsoft.Win32.Registry]::CurrentUser
function State($what) { $names = @(Get-ChildItem $tok -EA SilentlyContinue | Where-Object PSChildName -like 'GoogleSapi*' | ForEach-Object { "$($_.PSChildName)='$($_.GetValue(''))'" }) -join ' '
    $a = $hk.OpenSubKey('Software\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'); "${what}: [$names] $(if ($a) { $a.GetValue('VoiceId') + ' lang ' + $a.GetValue('Language') + ' ' + $a.GetValue('Gender') }) files: $((Get-ChildItem "$inst\voices" -EA SilentlyContinue).BaseName -join ' ')" }
$noDownload = [Action[int]] { param($p) throw 'must not download' }
$loc = $asm.GetType('GoogleSapi.Manager.L'); function Tongue($x) { $loc.GetMethod('Choose', $any).Invoke($null, @($x)) }
try {
    Tongue 'ru'
    foreach ($o in 'GoogleSapi_a', 'GoogleSapi_b') { New-Item "$tok\$o\Attributes" -Force | Out-Null }   # left by version 1.0
    New-Item $un -Force | Out-Null; Copy-App; Put Here $inst; Call Register; "installed: exe $(Test-Path "$inst\GoogleSapi.exe"), class $(Test-Path $cls), entry of 1.3 $(Test-Path $un)"
    Put Here $inst; State 'after install over 1.0'
    foreach ($k in 'GoogleSapi', 'GoogleSapi\Attributes') { $rk = $hk.OpenSubKey("Software\Microsoft\Speech\Voices\Tokens\$k"); $r = $rk.GetAccessControl().GetAccessRules($true, $false, [Security.Principal.SecurityIdentifier]) | Where-Object IdentityReference -eq 'S-1-5-32-545'; "  rights of ordinary users on ${k}: $($r.RegistryRights)" }
    $cat = Call Load @($inst); $pk = $cat.GetType().GetField('Packages', $any).GetValue($cat); $N = 'ru-ru-x-multi-seanet'; $B = 'ru-ru-x-multi'; $H = 'he-il-x-multi'
    $byId = @{}; foreach ($x in $cat.GetType().GetField('Voices', $any).GetValue($cat)) { $byId[$x.GetType().GetField('Id').GetValue($x)] = $x.PSObject.BaseObject }
    Call Select @($cat, $byId["${N}:dfc"]); State 'chosen Russian'
    $jobs = foreach ($ps in 'System32', 'SysWOW64') { Start-Process "$env:windir\$ps\WindowsPowerShell\v1.0\powershell.exe" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Temp\$ps.txt" -RedirectStandardError "$Temp\$ps.err" -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\like-nvda.ps1`" -Go `"$Temp\go`" -Ready `"$Temp\$ps.ready`"" }
    $end = (Get-Date).AddSeconds(40); while (-not ((Test-Path "$Temp\System32.ready") -and (Test-Path "$Temp\SysWOW64.ready")) -and (Get-Date) -lt $end) { Start-Sleep -Milliseconds 50 }
    Call Select @($cat, $byId['he-il-x-multi:hea']); State 'chosen Hebrew'; New-Item "$Temp\go" -ItemType File | Out-Null
    $jobs | ForEach-Object { [void]$_.WaitForExit(20000) }; foreach ($ps in 'System32', 'SysWOW64') { Get-Content "$Temp\$ps.txt", "$Temp\$ps.err" -Encoding UTF8 }
    Call Sample @($byId["${B}:dfc"], '1', $true); 'silent sample of a voice that is not chosen: ok'
    $w = [Activator]::CreateInstance($asm.GetType('GoogleSapi.Manager.Window'), $any, $null, @($cat, $null), $null)
    $w.StartPosition = 'Manual'; $w.Location = New-Object Drawing.Point -30000, -30000; $w.ShowInTaskbar = $false; $w.Show()
    function G($n) { $w.GetType().GetField($n, $any).GetValue($w) }
    $vo = G voice; $s = G search; $pl = G packages; "status: $((G status).Text)"
    "voices: $($vo.Items.Count), first '$($vo.Items[0])'; selected '$($vo.SelectedItem)'"
    function IdOf($v) { $v.GetType().GetField('Id').GetValue($v) }
    function Pick($id) { foreach ($i in 0..($vo.Items.Count - 1)) { if ((IdOf $vo.Items[$i]) -eq $id) { $vo.SelectedIndex = $i; return } }; throw "no voice $id" }
    Pick "${N}:dfc"
    (G use).PerformClick(); $end = (Get-Date).AddSeconds(15); while ((G busy) -and (Get-Date) -lt $end) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 }; "after the button: $((G status).Text)"; State 'button'
    # Application.Run keeps this context for the whole life of the real window, DoEvents drops it every time.
    function Click($n) { $script:lost = [Threading.SynchronizationContext]::Current -isnot [Windows.Forms.WindowsFormsSynchronizationContext]
        [Threading.SynchronizationContext]::SetSynchronizationContext((New-Object Windows.Forms.WindowsFormsSynchronizationContext)); (G $n).PerformClick(); Pump; if (G busy) { throw "window is stuck after $n" } }
    function Menu { $w.GetType().GetMethod('VoiceMenu', $any).Invoke($w, $null).MenuItems }
    function Choose($branch, $i) { [Threading.SynchronizationContext]::SetSynchronizationContext((New-Object Windows.Forms.WindowsFormsSynchronizationContext)); (Menu)[$branch].MenuItems[$i].PerformClick(); Pump; if (G busy) { throw 'window is stuck after the menu' } }
    function Pump { $end = (Get-Date).AddSeconds(15); while ((G busy) -and (Get-Date) -lt $end) { [Windows.Forms.Application]::DoEvents(); Start-Sleep -Milliseconds 20 } }
    function Auto($what) { $a = $hk.OpenSubKey('Software\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'); "${what}: '$((G status).Text)' | auto $($a.GetValue('Auto')) lang $($a.GetValue('Language')) $($a.GetValue('AutoVoices'))"; foreach ($i in (G readers).Items) { "     $i" } }
    $solo = Start-Process "$env:windir\System32\WindowsPowerShell\v1.0\powershell.exe" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Temp\off.txt" -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\mixed.ps1`""; [void]$solo.WaitForExit(20000); "switching off: $(Get-Content "$Temp\off.txt" -Encoding UTF8)"
    (G auto).Checked = $true; Auto 'switching on'
    $jobs = foreach ($ps in 'System32', 'SysWOW64') { Start-Process "$env:windir\$ps\WindowsPowerShell\v1.0\powershell.exe" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$Temp\$ps.txt" -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSScriptRoot\mixed.ps1`"" }
    $jobs | ForEach-Object { [void]$_.WaitForExit(20000) }; foreach ($ps in 'System32', 'SysWOW64') { "switching on, ${ps}: $(Get-Content "$Temp\$ps.txt" -Encoding UTF8)" }
    "menu: $((Menu | ForEach-Object { "$($_.Text) ($($_.MenuItems.Count))" }) -join ', ')"; Choose 0 3; Auto 'another voice from the menu'
    Pick "${H}:hea"; Click use; "context was lost by the test: $lost"; Auto 'Hebrew becomes the main voice'
    (G readers).SelectedIndex = 0; Click dismiss; Auto 'first in the list removed'
    Choose 0 0; (G auto).Checked = $false; Auto 'off'; (G auto).Checked = $true; Auto 'on again'
    foreach ($q in 'иврит', 'русский', 'en-US', 'zzzz') { $s.Text = $q; "search '$q': $($pl.Items.Count), '$($pl.SelectedItem)', download $((G get).Enabled), delete $((G drop).Enabled)" }; $s.Text = ''
    (G onlyLocal).Checked = $true; "only downloaded: $($pl.Items.Count)"; (G onlyLocal).Checked = $false; $pl.SelectedIndex = 0
    $c = $vo; $seen = @(); while ($c) { if ($c.CanSelect -and $c.TabStop) { $seen += "$($c.GetType().Name):$($c.AccessibilityObject.Name)" }; $c = $w.GetNextControl($c, $true) }; 'Tab: ' + ($seen -join ' > ')
    $w.Dispose()
    foreach ($code in 'ru', 'en', 'he') {
        Tongue $code; $w = [Activator]::CreateInstance($asm.GetType('GoogleSapi.Manager.Window'), $any, $null, @($cat, $null), $null)
        $w.StartPosition = 'Manual'; $w.Location = New-Object Drawing.Point -30000, -30000; $w.ShowInTaskbar = $false; $w.Show()
        $texts = @(); $names = @(); $cut = @(); $q = New-Object Collections.Queue; $q.Enqueue($w)
        while ($q.Count) { $c = $q.Dequeue(); foreach ($x in $c.Controls) { $q.Enqueue($x) }
            if ($c -is [Windows.Forms.ButtonBase] -or $c -is [Windows.Forms.Label]) { $texts += $c.Text; if ($c.Right -gt $c.Parent.ClientSize.Width + 1 -or $c.Left -lt -1) { $cut += $c.Text } } }
        $keys = $texts | ForEach-Object { if ($_ -match '&(.)') { $matches[1].ToLower() } else { "none:$_" } }
        $c = (G voice); while ($c) { if ($c.CanSelect -and $c.TabStop) { $names += $c.AccessibilityObject.Name }; $c = $w.GetNextControl($c, $true) }
        "== ${code}: '$($w.Text)', right to left $($w.RightToLeftLayout), letters $($keys.Count), repeated: $(($keys | Group-Object | Where-Object Count -gt 1).Name -join ' '), cut off: $($cut -join ' | ')"; "   $($names -join ' > ')"; "   $((G status).Text)"; "   $((G packages).SelectedItem)"; (G readers).Items | ForEach-Object { "   $_" }
        foreach ($s2 in 'иврит', 'hebrew', 'עברית') { (G search).Text = $s2; "   search ${s2}: $((G packages).Items.Count)" }
        $w.Dispose()
    }
    Tongue 'ru'
    Call Select @($cat, $byId["${N}:dfc"]); Call Remove @($N); State 'deleted the package in use, same language is left'
    Call Remove @($B); State 'deleted the last Russian package'; "  auto voices left: $($hk.OpenSubKey('Software\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes').GetValue('AutoVoices'))"
    Copy-App; Call Register; State 'update keeps the choice and deleted packages'
    Call Remove @($H); State 'deleted everything'
    Call Fetch @($cat, $pk[$N], $noDownload); Call Add @($N, "$Temp\staging"); State 'downloaded one package'
    try { Call Remove @('..\x'); 'BAD' } catch { "refused bad name: $($_.Exception.Message)" }
    Call Unregister; "uninstalled: class $(Test-Path $cls), user key $(Test-Path HKCU:\Software\GoogleSapi)"; State 'after uninstall'
} finally {
    foreach ($k in $cls, $un, 'HKCU:\Software\GoogleSapi') { if (Test-Path $k) { Remove-Item -Recurse -Force $k } }
    Get-ChildItem $tok -EA SilentlyContinue | Where-Object PSChildName -like 'GoogleSapi*' | Remove-Item -Recurse -Force
}
