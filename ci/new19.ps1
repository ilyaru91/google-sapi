# The dictionary through SAPI, the daily task, and newer voices from Google's server, with the installed program.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$i = "$env:ProgramFiles\GoogleSapi"; $k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'; $d = "$env:ProgramData\GoogleSapi"
"beside the voices: $((Get-ChildItem "$i\voices").Name -join ' ')"
"rights: $((icacls $d) -join ' ; ')"
schtasks /Query /TN 'SAPI Link for Google TTS updates' /V /FO LIST | Select-String 'Status|Run As|Task To Run|Next Run|Schedule Type'
$v = New-Object -ComObject SAPI.SpVoice; $v.Voice = @($v.GetVoices() | Where-Object { $_.GetDescription() -like 'Google TTS*' })[0]
function Ms($t) { $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak($t, 0); [int]($m.GetData().Length / 48) }
function Dict($e) { [IO.File]::WriteAllText("$d\dictionary.json", (@{ entries = @($e) } | ConvertTo-Json -Depth 5)) }
$a = Ms 'Это ЮАР'; Dict @{ from = 'юар'; to = 'Южно-Африканская Республика'; word = $true; case = $false }; $b = Ms 'Это ЮАР'; Dict @{ from = 'юар'; to = ''; word = $true; case = $false }; $c = Ms 'Это ЮАР'
"dictionary: without $a ms, long $b ms, silent word $c ms"; if (-not ($b -gt $a + 500 -and $c -lt $a)) { throw 'the dictionary has no effect' }
Remove-Item "$d\dictionary.json"

$asm = [Reflection.Assembly]::LoadFrom("$i\GoogleSapi.exe"); $any = [Reflection.BindingFlags]'NonPublic,Public,Static,Instance'
function T($n) { $asm.GetType("GoogleSapi.Manager.$n") }
function F($o, $n) { , $o.GetType().GetField($n, $any).GetValue($o) }
$pr = T Pronunciation; $x = "$env:TEMP\x.json"; [IO.File]::WriteAllText("$d\dictionary.json", '{"entries":[{"from":"юар","to":"Южно-Африканская Республика","word":true,"case":false}]}')
foreach ($n in 1..2) { $pr.GetMethod('Write', $any).Invoke($null, @($pr.GetMethod('Load', $any).Invoke($null, @()), $x)) }
Remove-Item "$d\dictionary.json"; $l = $pr.GetMethod('Import', $any).Invoke($null, @($x)); $pr.GetMethod('Save', $any).Invoke($null, (, $l)); $e = Ms 'Это ЮАР'
[IO.File]::WriteAllText($x, 'hello'); "dictionary exported, removed, imported: $($l.Count) entry, $e ms; not a dictionary refused: $($null -eq $pr.GetMethod('Import', $any).Invoke($null, @($x)))"; if ($e -ne $b) { throw 'export or import' }; Remove-Item "$d\dictionary.json"
$cat = (T Core).GetMethod('Load', $any).Invoke($null, @($i))
$t = [Diagnostics.Stopwatch]::StartNew(); $news = (T News).GetMethod('Check', $any).Invoke($null, @($cat)); $p = F $news 'Problem'
"news in $($t.ElapsedMilliseconds) ms: $($news.GetType().GetProperty('Text').GetValue($news)) problem: $p"; if ($p) { throw 'not checked' }
foreach ($e in (F $news 'Voices')) { "  $((F $e 'Revision')) $((F $e 'Bytes')) bytes, $($e.GetType().GetProperty('Title').GetValue($e))" }
if ((F $news 'Voices').Count -ne 3) { throw 'three languages have newer voices' }
Add-Type -TypeDefinition 'public static class Nothing { public static void Do(int x) { } public static void Start(object x) { } }'
$on = T Online; $all = New-Object Collections.ArrayList; $needed = [string[]]('ru-ru-x-multi:dfc', 'he-il-x-multi:hea', 'en-au-x-multi:afh', 'en-au-x-multi-seanet:afh')
$say = [Delegate]::CreateDelegate([Action`1].MakeGenericType((T Edition)), [Nothing].GetMethod('Start')); $step = [Delegate]::CreateDelegate([Action[int]], [Nothing].GetMethod('Do'))
$stage = "$env:TEMP\stage"; New-Item $stage -ItemType Directory -Force | Out-Null
foreach ($e in (F $news 'Voices')) { $t.Restart()
  $r = $on.GetMethod('Prepare', $any).Invoke($null, @("$stage\try", $on.GetMethod('From', $any).Invoke($null, @($cat, $e)), $needed, $say, $step))
  if (-not $r) { "  none fits"; continue }; Get-ChildItem "$stage\try\*.zvoice" | Move-Item -Destination $stage
  foreach ($x in (F $r 'Files')) { [void]$all.Add($x); "  chosen $((F $x 'FileId')) in $([int]$t.Elapsed.TotalSeconds) s, voices $($x.GetType().GetProperty('Entry').GetValue($x)['speakers'].Count)" } }
$list = [Array]::CreateInstance((T Package), $all.Count); foreach ($n in 0..($all.Count - 1)) { $list[$n] = $all[$n] }
$sum = $on.GetMethod('Describe', $any).Invoke($null, @($stage, $list))
function Node { $id = @(Get-CimInstance Win32_Process -Filter "Name='node.exe'" | Where-Object CommandLine -like "*GoogleSapi-1.15.0.0-*")[0].ProcessId; Get-Process -Id $id }
$a = Ms 'Проверка hello שלום'; Start-Sleep 3; $n = Node; "background process $($n.Id), CPU $($n.CPU) s, $([int]($n.PrivateMemorySize64 / 1MB)) MB"; Start-Sleep 8; $n = Node; "  idle: CPU $($n.CPU) s"; $idle = $n.CPU
$p = Start-Process "$i\GoogleSapi.exe" '--add', $stage, $sum -PassThru -Wait; "installed: $($p.ExitCode)"; if ($p.ExitCode) { throw 'add failed' }
foreach ($x in 1..6) { Start-Sleep 5; $m = Node; "  after the change: process $($m.Id), CPU $($m.CPU) s, $([int]($m.PrivateMemorySize64 / 1MB)) MB" }
if ($m.Id -ne $n.Id -or $m.CPU -lt $idle + 1.5) { throw 'the running process did not take the new packages' }; "  speaks $(Ms 'Проверка hello שלום') ms (before $a)"
Set-ItemProperty $k VoiceId 'en-au-x-multi-seanet:afh'; Set-ItemProperty $k Auto '0'; "Natural English of the new edition: $(Ms 'good morning everybody') ms"
Set-ItemProperty $k VoiceId 'ru-ru-x-multi-seanet:dfc'; $z = "$i\voices"
"entries: $((Get-ChildItem "$z\*.json" | ForEach-Object { (Get-Content $_ -Raw -Encoding UTF8 | ConvertFrom-Json).fileId }) -join ' ')"
$again = (T News).GetMethod('Check', $any).Invoke($null, @((T Core).GetMethod('Load', $any).Invoke($null, @($i)))); "second check: '$($again.GetType().GetProperty('Text').GetValue($again))'"
if ((F $again 'Voices').Count) { throw 'offered again' }

# The daily check: tells once, then stays quiet. The old packages come back to have something to tell.
Remove-Item "$z\*.json"; Copy-Item devdata\voices\*.zvoice $z -Force; Start-Process "$i\GoogleSapi.exe" '--register' -Wait
$s = 'HKCU:\Software\GoogleSapi'; $p = Start-Process "$i\GoogleSapi.exe" '--check' -PassThru; Start-Sleep 25; "the check waits with its notification: $(-not $p.HasExited), told: $((Get-ItemProperty $s).Told)"; if (-not $p.HasExited) { $p.Kill() }
Remove-ItemProperty $s Checked; $p = Start-Process "$i\GoogleSapi.exe" '--check' -PassThru; $null = $p.Handle; "quiet the second time: $($p.WaitForExit(40000)) $($p.ExitCode)"; if (-not $p.HasExited) { $p.Kill(); throw 'told twice' }
