# Reads a phrase in two languages with the voice "Google TTS" and reports what was heard.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$t = New-Object -ComObject SAPI.SpObjectToken; $t.SetId('HKEY_CURRENT_USER\Software\Microsoft\Speech\Voices\Tokens\GoogleSapi', '', $false)
$v = New-Object -ComObject SAPI.SpVoice; $v.Voice = $t
function Length($x) { $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak($x, 0); [int]($m.GetData().Length / 48) }
"Hebrew word alone $(Length 'שלום') ms, Russian word alone $(Length 'Слово') ms, both $(Length 'Слово שלום') ms"
