param($Then = 'ci\new19.ps1')
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$i = "$env:ProgramFiles\GoogleSapi"; New-Item "$i\voices" -ItemType Directory -Force | Out-Null; Copy-Item devdata\voices\*.zvoice "$i\voices"
Start-Process "$i\GoogleSapi.exe" '--register' -Wait
$k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'
Set-ItemProperty $k VoiceId 'ru-ru-x-multi:dfc'; Set-ItemProperty $k Auto '1'; Set-ItemProperty $k AutoVoices 'Cyrl=ru-ru-x-multi:dfc|Hebr=he-il-x-multi:hea|Latn=en-au-x-multi:afh'
function State($w) { $a = Get-ItemProperty $k; "${w}: $((Get-Item "$i\GoogleSapi.exe").VersionInfo.FileVersion) $($a.VoiceId) auto $($a.Auto) $($a.AutoVoices) lang $($a.Language)" }
function Say($t) { $v = New-Object -ComObject SAPI.SpVoice; $v.Voice = @($v.GetVoices() | Where-Object { $_.GetDescription() -like 'Google TTS*' })[0]
  $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak($t, 0); $n = [int]($m.GetData().Length / 48); "   '$t' $n ms"; if ($n -lt 200) { throw 'silent' } }
State before; Say 'Windows 11'
$s = (Get-Item out\release\GoogleSapi-Setup-1.15.exe).FullName; "setup version $((Get-Item $s).VersionInfo.FileVersion)"
$p = Start-Process $s '/SILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/LANG=en' -PassThru -Wait; "exit $($p.ExitCode)"; if ($p.ExitCode) { throw 'setup failed' }
State after; Say 'Windows 11 50% off & more'; Say 'שלום 2024'
Set-ItemProperty $k AutoVoices ('Zsym=he-il-x-multi:hea|' + (Get-ItemProperty $k).AutoVoices); State 'Hebrew reads signs'; Say 'Windows 11 50% off & more'
if ((Get-ItemProperty $k).AutoVoices -notlike '*Hebr=he-il-x-multi:hea*') { throw 'choice lost' }
if ((Get-Item "$i\GoogleSapi.exe").VersionInfo.FileVersion -ne '1.15.0.0') { throw 'old version' }
Set-ItemProperty $k VoiceRate '50'; $p = Get-ItemProperty $k; Set-ItemProperty $k AutoVoices ($p.AutoVoices -replace 'Latn=en-au-x-multi:afh', 'Latn=en-au-x-multi:afh*75'); 'English 75'; Say 'good morning everybody'; Set-ItemProperty $k AutoVoices $p.AutoVoices; 'English 50'; Say 'good morning everybody'
Get-FileHash out\release\* | ForEach-Object { "$($_.Hash) $($_.Path)" }

# This process still holds the engine of the old version, as NVDA does until its restart. A new one loads the new engine.
powershell -NoProfile -ExecutionPolicy Bypass -File ci\rates.ps1; if ($LASTEXITCODE) { throw 'the rate has no effect' }
powershell -NoProfile -ExecutionPolicy Bypass -File $Then; if ($LASTEXITCODE) { throw '1.9 tests failed' }
