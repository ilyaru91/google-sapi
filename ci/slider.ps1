# The rate slider as a screen reader gets it, in Hebrew and English, in the version before and in this one.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8; Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type 'using System; using System.Runtime.InteropServices; public static class U { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w); }'
$i = "$env:ProgramFiles\GoogleSapi"; $k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'
New-Item "$i\voices" -ItemType Directory -Force | Out-Null; Copy-Item devdata\voices\ru-ru-x-multi.zvoice "$i\voices"; Start-Process "$i\GoogleSapi.exe" '--register' -Wait; Set-ItemProperty $k VoiceId 'ru-ru-x-multi:dfc'
$bad = @()
function Slide($version, $tongue, $strict) {
  Remove-Item HKCU:\Software\GoogleSapi -Recurse -EA SilentlyContinue
  $g = Start-Process "$i\GoogleSapi.exe" '--first', $tongue -PassThru; Start-Sleep 5; $g.Refresh(); [void][U]::SetForegroundWindow($g.MainWindowHandle)
  $w = [Windows.Automation.AutomationElement]::FromHandle($g.MainWindowHandle)
  $s = $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Slider)))
  if (-not $s) { "window '$($w.Current.Name)' $($w.Current.ClassName) handle $($g.MainWindowHandle) exited $($g.HasExited)"; $w.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { "  $($_.Current.ControlType.ProgrammaticName) | $($_.Current.ClassName) | $($_.Current.Name) | $($_.Current.IsEnabled)" }; Get-ChildItem $i, "$i\voices", "$i\engines" -EA SilentlyContinue | ForEach-Object Name; throw 'no slider' }; $s.SetFocus(); Start-Sleep -Milliseconds 400
  foreach ($key in '', '{HOME}', '{RIGHT}', '{LEFT}', '{UP}', '{DOWN}', '{PGUP}', '{PGDN}', '{END}', '{LEFT}', '{RIGHT}') {
    if ($key) { [Windows.Forms.SendKeys]::SendWait($key); Start-Sleep -Milliseconds 500 }
    $read = $s.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).Current.Value
    $saved = (Get-ItemProperty $k).VoiceRate; if ($null -eq $saved) { $saved = 50 }
    "$version $tongue key $($key.PadRight(7)) read $read saved $saved"
    if ($strict -and "$read" -ne "$saved") { $script:bad += "$tongue $key" } }
  $g.Kill(); Start-Sleep 1; Set-ItemProperty $k VoiceRate '50' }
Slide 'before' 'he' $false
$p = Start-Process (Get-Item out\release\GoogleSapi-Setup-1.16.exe).FullName '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait; if ($p.ExitCode) { throw 'setup' }
Slide '1.16' 'he' $true; Slide '1.16' 'en' $true
if ($bad) { throw "differs: $($bad -join ', ')" }
