$ErrorActionPreference = 'Stop'; $k = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi\Attributes'
$v = New-Object -ComObject SAPI.SpVoice; $v.Voice = @($v.GetVoices() | Where-Object { $_.GetDescription() -like 'Google TTS*' })[0]
$ms = foreach ($a in '1', '0') { Set-ItemProperty $k Auto $a; foreach ($r in '25', '50', '75') { Set-ItemProperty $k VoiceRate $r
  $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak('Сегодня хорошая погода', 0); [int]($m.GetData().Length / 48) } }
Set-ItemProperty $k VoiceRate '50'; Set-ItemProperty $k Auto '1'; "main voice, new process, rate 25 50 75, switching on then off: $ms ms"
if (-not ($ms[0] -gt $ms[1] -and $ms[1] -gt $ms[2] -and $ms[3] -gt $ms[4] -and $ms[4] -gt $ms[5])) { exit 1 }
