$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; [Console]::OutputEncoding = [Text.Encoding]::UTF8; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$i = "$env:ProgramFiles\GoogleSapi"; $k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'
"licence: $((Get-Item "$i\licenses\eld.txt").Length), recogniser: $((Get-ChildItem "$i\server\eld" -Recurse -File | Measure-Object Length -Sum).Sum) bytes"
$all = Get-Content "$i\engine\voices.json" -Raw -Encoding UTF8 | ConvertFrom-Json; $id = @{}
foreach ($n in 'fr-fr-x-multi', 'uk-ua-x-multi') { $v = $all | Where-Object id -eq $n; Invoke-WebRequest $v.url -OutFile "$i\voices\$n.zvoice" -UseBasicParsing; $id[$n] = "$n`:$($v.speakers[0].speaker)"; "$($id[$n]) $((Get-FileHash "$i\voices\$n.zvoice").Hash -eq $v.sha256Checksum)" }
& "$i\node.exe" ci\letters.js "$i\server\server.js" "$i\engine" "$i\voices"; if ($LASTEXITCODE) { throw 'letters' }
# The same through SAPI, with the choice written and read back by the manager.
$fr = $id['fr-fr-x-multi']; $uk = $id['uk-ua-x-multi']
Set-ItemProperty $k VoiceId 'ru-ru-x-multi:dfc'; Set-ItemProperty $k Auto '1'; Set-ItemProperty $k AutoVoices "Cyrl=ru-ru-x-multi:dfc|Hebr=he-il-x-multi:hea|Latn=en-au-x-multi:afh|Latn=$fr|Cyrl=$uk"
Start-Process "$i\GoogleSapi.exe" '--register' -Wait; $a = Get-ItemProperty $k; "after the manager: $($a.AutoVoices) lang $($a.Language)"
foreach ($x in 'Latn=en-au', "Latn=$fr", 'Cyrl=ru-ru', "Cyrl=$uk") { if ($a.AutoVoices -notlike "*$x*") { throw "lost $x" } }
$v = New-Object -ComObject SAPI.SpVoice; $v.Voice = @($v.GetVoices() | Where-Object { $_.GetDescription() -like 'Google TTS*' })[0]
function Ms($t) { $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak($t, 0); [int]($m.GetData().Length / 48) }
[void](Ms 'La maison est grande'); Start-Sleep 5; $f = 'La maison est grande et belle'; $u = "$([char]0x412)$([char]0x456)$([char]0x43D) учора прийшов додому пізно"
$x = Ms $f; $y = Ms $u; Set-ItemProperty $k Auto '0'; Set-ItemProperty $k VoiceId $fr; $x1 = Ms $f; Set-ItemProperty $k VoiceId $uk; $y1 = Ms $u
Set-ItemProperty $k VoiceId 'en-au-x-multi:afh'; $x2 = Ms $f; "SAPI: French $x, its own voice $x1, English voice $x2; Ukrainian $y, its own voice $y1"; if ($x -ne $x1 -or $y -ne $y1) { throw 'wrong voice' }
