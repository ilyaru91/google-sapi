# The rate slider as a screen reader gets it, in Hebrew and English, in the version before and in this one.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8; Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type -ReferencedAssemblies Accessibility 'using System; using System.Runtime.InteropServices; public static class U { [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w);
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr w, int m, IntPtr a, IntPtr b); public static void Key(IntPtr w, int k) { SendMessage(w, 0x100, (IntPtr)k, (IntPtr)1); SendMessage(w, 0x101, (IntPtr)k, (IntPtr)1); } public static int Pos(IntPtr w) { return (int)SendMessage(w, 0x400, IntPtr.Zero, IntPtr.Zero); }
 [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr w, uint id, ref Guid g, [MarshalAs(UnmanagedType.Interface)] out object o);
 public static string Read(IntPtr w) { var g = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); object o; AccessibleObjectFromWindow(w, 0xFFFFFFFC, ref g, out o); return ((Accessibility.IAccessible)o).get_accValue(0); } }'
$i = "$env:ProgramFiles\GoogleSapi"; $k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'
New-Item "$i\voices" -ItemType Directory -Force | Out-Null; Copy-Item devdata\voices\ru-ru-x-multi.zvoice "$i\voices"; Start-Process "$i\GoogleSapi.exe" '--register' -Wait; Set-ItemProperty $k VoiceId 'ru-ru-x-multi:dfc'
$bad = @()
function Slide($version, $tongue, $strict) {
  Remove-Item HKCU:\Software\GoogleSapi -Recurse -EA SilentlyContinue
  $g = Start-Process "$i\GoogleSapi.exe" '--first', $tongue -PassThru; Start-Sleep 5; $g.Refresh(); [void][U]::SetForegroundWindow($g.MainWindowHandle)
  $w = [Windows.Automation.AutomationElement]::FromHandle($g.MainWindowHandle)
  $s = @($w.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.ClassName -like '*trackbar*' })[0]; $h = [IntPtr]$s.Current.NativeWindowHandle
  if ($h -eq [IntPtr]::Zero) { throw 'no slider' }
  $keys = @{ HOME = 0x24; END = 0x23; LEFT = 0x25; UP = 0x26; RIGHT = 0x27; DOWN = 0x28; PGUP = 0x21; PGDN = 0x22 }
  foreach ($key in '', 'HOME', 'RIGHT', 'LEFT', 'UP', 'DOWN', 'PGUP', 'PGDN', 'END', 'LEFT', 'RIGHT') {
    if ($key) { [U]::Key($h, $keys[$key]); Start-Sleep -Milliseconds 500 }
    $read = [U]::Read($h)
    $saved = (Get-ItemProperty $k).VoiceRate; if ($null -eq $saved) { $saved = 50 }
    "$version $tongue key $($key.PadRight(7)) read $read position $([U]::Pos($h)) saved $saved"
    if ($strict -and "$read" -ne "$saved") { $script:bad += "$tongue $key" } }
  $g.Kill(); Start-Sleep 1; Set-ItemProperty $k VoiceRate '50' }
Slide 'before' 'he' $false
$p = Start-Process (Get-Item out\release\GoogleSapi-Setup-1.16.exe).FullName '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait; if ($p.ExitCode) { throw 'setup' }
Slide '1.16' 'he' $true; Slide '1.16' 'en' $true
if ($bad) { throw "differs: $($bad -join ', ')" }
