$ErrorActionPreference = 'Stop'; $ProgressPreference = 'SilentlyContinue'; [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
New-Item C:\mt -ItemType Directory -Force | Out-Null; $e = "$env:RUNNER_TEMP\s15.exe"; Invoke-WebRequest 'https://github.com/ilyaru91/google-sapi/releases/download/v1.13/GoogleSapi-Setup-1.13.exe' -OutFile $e -UseBasicParsing
$p = Start-Process $e '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/LANG=en' -PassThru -Wait; "1.13 installed: $($p.ExitCode)"
$i = "$env:ProgramFiles\GoogleSapi"; Get-ChildItem $i -Recurse -File | ForEach-Object { "$($_.Length) $($_.FullName)" }
New-Item vendor\node, devdata\voices -ItemType Directory -Force | Out-Null
Copy-Item "$i\node.exe" vendor\node; Copy-Item "$i\licenses\node.txt" vendor\node\LICENSE; Copy-Item "$i\engine" devdata\engine -Recurse
$all = Get-Content devdata\engine\voices.json -Raw -Encoding UTF8 | ConvertFrom-Json
foreach ($id in 'ru-ru-x-multi', 'ru-ru-x-multi-seanet', 'he-il-x-multi', 'he-il-x-multi-seanet', 'en-au-x-multi', 'en-au-x-multi-seanet') {
  $v = $all | Where-Object id -eq $id; if (-not $v) { "no $id"; continue }
  Invoke-WebRequest $v.url -OutFile "devdata\voices\$id.zvoice" -UseBasicParsing
  "$id $((Get-FileHash "devdata\voices\$id.zvoice").Hash -eq $v.sha256Checksum)" }
if (-not (Test-Path 'C:\Program Files (x86)\Inno Setup 6\ISCC.exe')) { choco install innosetup -y --no-progress }
Get-ChildItem 'C:\Program Files (x86)\Inno Setup 6\Languages' | Where-Object Name -match 'Heb|Rus' | ForEach-Object Name
