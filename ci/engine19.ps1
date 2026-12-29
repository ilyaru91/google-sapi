# A newer engine from Google: download, trial, installation, the running process, and going back when an engine is bad.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$i = "$env:ProgramFiles\GoogleSapi"; $k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'
$v = New-Object -ComObject SAPI.SpVoice; $v.Voice = @($v.GetVoices() | Where-Object { $_.GetDescription() -like 'Google TTS*' })[0]
function Ms($t) { $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak($t, 0); [int]($m.GetData().Length / 48) }
$asm = [Reflection.Assembly]::LoadFrom("$i\GoogleSapi.exe"); $any = [Reflection.BindingFlags]'NonPublic,Public,Static,Instance'
function T($n) { $asm.GetType("GoogleSapi.Manager.$n") }
function F($o, $n) { , $o.GetType().GetField($n, $any).GetValue($o) }
function Current { (T SpeechEngine).GetProperty('Current', $any).GetValue($null) }
function News { (T News).GetMethod('Check', $any).Invoke($null, @((T Core).GetMethod('Load', $any).Invoke($null, @($i)))) }
$news = News; $e = F $news 'Engine'; "current $(Current); news: $($news.GetType().GetProperty('Text').GetValue($news)); problem $(F $news 'Problem')"
if (-not $e) { throw 'no engine found' }
Add-Type -TypeDefinition 'public static class Nothing { public static void Do(int x) { } public static void Wait() { } }'
$step = [Delegate]::CreateDelegate([Action[int]], [Nothing].GetMethod('Do')); $wait = [Delegate]::CreateDelegate([Action], [Nothing].GetMethod('Wait'))
$t = [Diagnostics.Stopwatch]::StartNew(); $e.GetType().GetMethod('Fetch', $any).Invoke($e, @(, $step)); "downloaded in $($t.ElapsedMilliseconds) ms"; $t.Restart()
$fits = $e.GetType().GetMethod('Try', $any).Invoke($e, @(, $wait)); "fits: $fits in $([int]$t.Elapsed.TotalSeconds) s"
$file = $e.GetType().GetProperty('File').GetValue($e); $try = "$(Split-Path $file)\try"
$ErrorActionPreference = 'Continue'; & "$i\node.exe" "$i\server\check.js" --engine "$i\engine" "$i\voices" $try 2>&1 | ForEach-Object { "  $_" }; $ErrorActionPreference = 'Stop'
if (-not $fits) { throw 'does not fit' }
function Node { $id = @(Get-CimInstance Win32_Process -Filter "Name='node.exe'" | Where-Object CommandLine -like '*GoogleSapi-1.13.0.0-*')[0].ProcessId; Get-Process -Id $id }
$a = Ms 'Проверка hello שלום'; Start-Sleep 3; $n = Node; $cpu = $n.CPU; "process $($n.Id), CPU $cpu"
$p = Start-Process "$i\GoogleSapi.exe" '--engine', $file, ('0' * 64) -PassThru; Start-Sleep 5; "a wrong checksum: folder made $(Test-Path "$i\engines")"; if (-not $p.HasExited) { $p.Kill() }
$p = Start-Process "$i\GoogleSapi.exe" '--engine', $file, (F $e 'Sha256') -PassThru -Wait; "installed: $($p.ExitCode), current $(Current), files $((Get-ChildItem "$i\engines" -Recurse -File).Name -join ' ')"; if ($p.ExitCode) { throw 'not installed' }
Start-Sleep 25; $m = Node; "same process: $($m.Id -eq $n.Id), CPU $($m.CPU)"; if ($m.Id -ne $n.Id -or $m.CPU -lt $cpu + 1.5) { throw 'the running process did not take the engine' }
"speaks $(Ms 'Проверка hello שלום') ms (before $a)"
$news = News; "after it: engine offered $((F $news 'Engine') -ne $null), voices $(@(F $news 'Voices' | ForEach-Object { $_ } | ForEach-Object { F $_ 'Revision' }) -join ' ')"; if (F $news 'Engine') { throw 'offered again' }

# Bad newer engines: one that does not load, one that loads and cannot speak. A new process must still speak.
$ps = "[Console]::OutputEncoding = [Text.Encoding]::UTF8; `$v = New-Object -ComObject SAPI.SpVoice; `$v.Voice = @(`$v.GetVoices() | Where-Object { `$_.GetDescription() -like 'Google TTS*' })[0]; `$m = New-Object -ComObject SAPI.SpMemoryStream; `$m.Format.Type = 26; `$v.AudioOutputStream = `$m; [void]`$v.Speak('one two three', 0); [int](`$m.GetData().Length / 48)"
foreach ($bad in 'garbage(', 'module.exports = async () => ({ FS: { mkdir() {}, mkdirTree() {} }, _malloc: () => 8, _free() {}, HEAPU8: new Uint8Array(4e7), _GoogleTtsInstallVoice: () => 1, _GoogleTtsInit: () => 0 });') {
  New-Item "$i\engines\99999999.1" -ItemType Directory -Force | Out-Null; Set-Content "$i\engines\99999999.1\bindings_main.js" $bad -Encoding ASCII; Set-Content "$i\engines\99999999.1\manifest.json" '{"version":"99999999.1"}' -Encoding ASCII
  Get-Process node | Where-Object Path -eq "$i\node.exe" | Stop-Process -Force; Start-Sleep 1
  $r = powershell -NoProfile -Command $ps; "with a bad engine: $r ms"; if (-not ([int]$r -gt 300)) { throw 'silent' } }
Remove-Item "$i\engines\99999999.1" -Recurse
Get-Process node | Where-Object Path -eq "$i\node.exe" | Stop-Process -Force
$p = Start-Process "$i\unins000.exe" '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART' -PassThru -Wait; Start-Sleep 5; "uninstalled: engines left $(Test-Path "$i\engines"), task left $([bool](schtasks /Query /FO CSV | Select-String 'Google Voices for SAPI'))"
