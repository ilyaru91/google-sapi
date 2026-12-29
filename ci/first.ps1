# 1.15 over 1.13, then on a clean computer: the engine comes from Google, offered by the window.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8; Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type 'using System; using System.Runtime.InteropServices; public static class U { [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr w); }'
$i = "$env:ProgramFiles\GoogleSapi"; $setup = (Get-Item out\release\GoogleSapi-Setup-1.15.exe).FullName; $k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'
"in the installer: $((Get-ChildItem out\app -Recurse -File | Where-Object Name -match 'wasm|bindings|offscreen').Name -join ' ') ; engine folder $((Get-ChildItem out\app\engine).Name -join ' '); size $((Get-Item $setup).Length)"
if (Get-ChildItem out\app -Recurse -File | Where-Object Name -match 'wasm|bindings_main') { throw 'the engine is in the installer' }
function Setup { $p = Start-Process $setup '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/LANG=en' -PassThru -Wait; if ($p.ExitCode) { throw 'setup' } }
# Every time in a process of its own, as a program started after the installation.
$ps = "`$v = New-Object -ComObject SAPI.SpVoice; `$v.Voice = @(`$v.GetVoices() | Where-Object { `$_.GetDescription() -like 'Google TTS*' })[0]; `$m = New-Object -ComObject SAPI.SpMemoryStream; `$m.Format.Type = 26; `$v.AudioOutputStream = `$m; [void]`$v.Speak('one two three 12345', 0); [int](`$m.GetData().Length / 48)"
function Speaks($w) { $r = powershell -NoProfile -Command $ps; "${w}: speaks $r ms, engines $((Get-ChildItem "$i\engines" -EA SilentlyContinue).Name), beside the list: $(Test-Path "$i\engine\bindings_main.wasm")"; if (-not ([int]$r -gt 500)) { throw 'silent' } }
function Voice { New-Item "$i\voices" -ItemType Directory -Force | Out-Null; Copy-Item devdata\voices\ru-ru-x-multi.zvoice "$i\voices"; Start-Process "$i\GoogleSapi.exe" '--register' -Wait; Set-ItemProperty $k VoiceId 'ru-ru-x-multi:dfc' }
Voice; Speaks '1.13'; Setup; Speaks 'updated to 1.15, nothing downloaded'
Start-Process "$i\unins000.exe" '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -Wait; Start-Sleep 4; "after uninstall: $(Test-Path $i) $((Get-ChildItem $i -Recurse -File -EA SilentlyContinue).Name -join ' ')"
if (Test-Path "$i\engine\bindings_main.wasm") { throw 'the old engine stayed' }
Setup; "clean: engine there $((Test-Path "$i\engines") -or (Test-Path "$i\engine\bindings_main.wasm")), licences $((Get-ChildItem "$i\licenses").Name -join ' ')"

function Dialog { foreach ($x in 1..40) { Start-Sleep -Milliseconds 500; $e = [Windows.Automation.AutomationElement]::FromHandle([U]::GetForegroundWindow()); if ($e.Current.ClassName -eq '#32770') { return ($e.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join ' | ' } }; throw "no question, in front: $($e.Current.Name) $($e.Current.ClassName)" }
function Status { $w = [Windows.Automation.AutomationElement]::FromHandle($g.MainWindowHandle); $c = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::NameProperty, 'Status'); $s = $w.FindFirst('Descendants', $c); if ($s) { $s.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value } }
$g = Start-Process "$i\GoogleSapi.exe" '--first', 'en' -PassThru; "question: $(Dialog)"
[Windows.Forms.SendKeys]::SendWait('n'); Start-Sleep 2; $g.Refresh(); "refused: '$(Status)', engine $(Test-Path "$i\engines")"; $g.Kill(); Start-Sleep 1
$g = Start-Process "$i\GoogleSapi.exe" '--first', 'en' -PassThru; [void](Dialog); [Windows.Forms.SendKeys]::SendWait('y'); $t = [Diagnostics.Stopwatch]::StartNew()
while (-not (Test-Path "$i\engines\20261221.1\bindings_main.wasm") -and $t.Elapsed.TotalSeconds -lt 60) { Start-Sleep -Milliseconds 300 }; Start-Sleep 3; $g.Refresh()
"accepted: $((Get-ChildItem "$i\engines" -Recurse -File -EA SilentlyContinue).Name -join ' ') in $([int]$t.Elapsed.TotalSeconds) s, '$(Status)'"; if (-not (Test-Path "$i\engines\20261221.1\bindings_main.wasm")) { throw 'not downloaded' }; $g.Kill()
Voice; Speaks 'clean 1.15'

# The way of the button "Download package": the voice is tried with the engine that has just come.
$asm = [Reflection.Assembly]::LoadFrom("$i\GoogleSapi.exe"); $any = [Reflection.BindingFlags]'NonPublic,Public,Static,Instance'; function T($n) { $asm.GetType("GoogleSapi.Manager.$n") }
Add-Type -TypeDefinition 'public static class Nothing { public static void Do(int x) { } public static void Start(object x) { } }'
$say = [Delegate]::CreateDelegate([Action`1].MakeGenericType((T Edition)), [Nothing].GetMethod('Start')); $step = [Delegate]::CreateDelegate([Action[int]], [Nothing].GetMethod('Do'))
$cat = (T Core).GetMethod('Load', $any).Invoke($null, @($i)); $pk = $cat.GetType().GetField('Packages', $any).GetValue($cat)['he-il-x-multi']
$r = (T Online).GetMethod('Prepare', $any).Invoke($null, @("$env:TEMP\try", (T Online).GetMethod('ForDownload', $any).Invoke($null, @($cat, $pk)), [string[]]@(), $say, $step)); "Hebrew downloaded and tried: $([bool]$r)"; if (-not $r) { throw 'the voice does not fit' }
# Google no longer has the tested engine: the newest is taken if it starts. Here they are the same, so only the error is seen.
"check --start: "; & "$i\node.exe" "$i\server\check.js" --start "$i\engine" "$i\voices" "$i\engines\20261221.1"; "exit $LASTEXITCODE"; if ($LASTEXITCODE) { throw 'start' }
