# The window of the daily check, started by the Task Scheduler while another program has the keyboard.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8; Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type 'using System; using System.Text; using System.Runtime.InteropServices; public static class U { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr w, out uint p); [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr w, StringBuilder s, int n); public static uint Front() { uint p; GetWindowThreadProcessId(GetForegroundWindow(), out p); return p; } public static string Class() { var s = new StringBuilder(99); GetClassName(GetForegroundWindow(), s, 99); return s.ToString(); } }'
$i = "$env:ProgramFiles\GoogleSapi"; $s = 'HKCU:\Software\GoogleSapi'; $m = Get-Item out\release\GoogleSapi-Setup-1.15.exe
$p = Start-Process $m.FullName '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/LANG=en' -PassThru -Wait; "installed over 1.14: $($p.ExitCode), $((Get-Item "$i\GoogleSapi.exe").VersionInfo.FileVersion)"; if ($p.ExitCode) { throw 'setup' }
New-Item "$i\voices" -ItemType Directory -Force | Out-Null; Copy-Item devdata\voices\ru-ru-x-multi.zvoice "$i\voices"; Start-Process "$i\GoogleSapi.exe" '--register' -Wait
function Mine { Get-Process GoogleSapi -EA SilentlyContinue }
function Open($how) { Remove-ItemProperty $s Checked, Told -EA SilentlyContinue; $n = Start-Process notepad -PassThru; Start-Sleep 3
  "before: in front $((Get-Process -Id ([U]::Front())).Name)"
  if ($how -eq 'task') { schtasks /Run /TN 'SAPI Link for Google TTS updates' } else { Start-Process "$i\GoogleSapi.exe" '--check' }
  foreach ($x in 1..60) { Start-Sleep -Milliseconds 500; $g = Mine; if ($g -and [U]::Front() -in $g.Id -and [U]::Class() -eq '#32770') { break } }
  $f = Get-Process -Id ([U]::Front()); "${how}: running $([bool]$g), in front $($f.Name), class $([U]::Class())"; $n.Kill()
  if ($f.Name -ne 'GoogleSapi' -or [U]::Class() -ne '#32770') { return $false }
  $e = [Windows.Automation.AutomationElement]::FromHandle([U]::GetForegroundWindow()); "  title: $($e.Current.Name)"
  foreach ($c in $e.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition)) { "  $($c.Current.ControlType.ProgrammaticName) '$($c.Current.Name)' focus $($c.Current.HasKeyboardFocus)" }
  return $true }
$r = Open 'task'; $r; if ($r[-1] -ne $true) { throw 'the window is not in front' }
[Windows.Forms.SendKeys]::SendWait('n'); Start-Sleep 2; "after No: running $([bool](Mine)), told $((Get-ItemProperty $s).Told)"; if (Mine) { throw 'still there' }
Remove-ItemProperty $s Checked; $p = Start-Process "$i\GoogleSapi.exe" '--check' -PassThru; $null = $p.Handle; "quiet the second time: $($p.WaitForExit(30000))"; if (-not $p.HasExited) { throw 'told twice' }
$r = Open 'program'; $r; if ($r[-1] -ne $true) { throw 'the window is not in front' }
[Windows.Forms.SendKeys]::SendWait('y'); Start-Sleep 6; $g = Mine; "after Yes: $($g.MainWindowTitle), in front $((Get-Process -Id ([U]::Front())).Name)"; if (-not $g) { throw 'no manager' }; $g | Stop-Process
