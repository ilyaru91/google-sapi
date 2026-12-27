# The same voice check (Core.Sample) in the published 1.5 and in this build, plus where a refusal comes from.
$ErrorActionPreference = 'Continue'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$i = "$env:ProgramFiles\GoogleSapi"; New-Item "$i\voices" -ItemType Directory -Force | Out-Null; Copy-Item devdata\voices\*.zvoice "$i\voices"; Start-Process "$i\GoogleSapi.exe" '--register' -Wait
Get-CimInstance Win32_OperatingSystem | ForEach-Object { "$($_.Caption) $($_.Version)" }; (Get-Item C:\Windows\System32\Speech\Common\sapi.dll).VersionInfo.FileVersion
$s = @'
param($exe) $any=[Reflection.BindingFlags]'NonPublic,Public,Static,Instance'
$asm=[Reflection.Assembly]::LoadFrom($exe); $core=$asm.GetType('GoogleSapi.Manager.Core'); "program $($asm.GetName().Version)"
$cat=$core.GetMethod('Load',$any).Invoke($null,@("$env:ProgramFiles\GoogleSapi"))
$v=$cat.GetType().GetField('Voices',$any).GetValue($cat) | Where-Object { $_.GetType().GetField('Id').GetValue($_) -eq 'ru-ru-x-multi:dfc' }
try { $core.GetMethod('Sample',$any).Invoke($null,@($v.PSObject.BaseObject,'1',$true)); '  Sample ok' } catch { "  Sample: $($_.Exception.GetBaseException().Message)" }
'@
Set-Content C:\cmp.ps1 $s -Encoding UTF8
foreach ($e in "$i\GoogleSapi.exe", "$PWD\out\app\GoogleSapi.exe") { powershell -NoProfile -ExecutionPolicy Bypass -File C:\cmp.ps1 $e }
# A Microsoft voice through a per-user token: is our engine involved at all?
$src = 'HKLM:\SOFTWARE\Microsoft\Speech\Voices\Tokens'; $ms = Get-ChildItem $src | Where-Object PSChildName -notlike 'GoogleSapi*' | Select-Object -First 1; "Microsoft voice: $($ms.PSChildName)"
Copy-Item $ms.PSPath 'HKCU:\Software\GoogleSapiProbe' -Recurse
foreach ($id in 'HKEY_CURRENT_USER\Software\GoogleSapiProbe', "HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices\Tokens\$($ms.PSChildName)", 'HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Speech\Voices\Tokens\GoogleSapi') {
  try { $t = New-Object -ComObject SAPI.SpObjectToken; $t.SetId($id, '', $false); $v = New-Object -ComObject SAPI.SpVoice; $v.Voice = $t; $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26; $v.AudioOutputStream = $m; [void]$v.Speak('1', 0); "$id : $($m.GetData().Length) bytes" } catch { "$id : $($_.Exception.Message)" } }
