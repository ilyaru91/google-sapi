# Runs a test script without administrator rights, as on a normal computer, and shows its output.
param($Script, $Name)
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$t = "C:\t\$Name"; New-Item "$t\w" -ItemType Directory -Force | Out-Null
foreach ($d in 'C:\t', (Get-Location).Path) { icacls $d /grant '*S-1-5-32-545:(OI)(CI)F' /T /Q /C | Out-Null }
Set-Content "$t\run.cmd" "@cd /d $((Get-Location).Path)`r`n@set TEMP=C:\t`r`n@set TMP=C:\t`r`n@powershell -NoProfile -ExecutionPolicy Bypass -File $Script -Temp $t\w > $t\out.txt 2>&1`r`n@echo %errorlevel% > $t\code.txt"
runas /trustlevel:0x20000 "cmd /c $t\run.cmd"
$end = (Get-Date).AddMinutes(4); while (-not (Test-Path "$t\code.txt") -and (Get-Date) -lt $end) { Start-Sleep 1 }; Start-Sleep 1
Get-Content "$t\out.txt" -Encoding UTF8; $c = "$(Get-Content "$t\code.txt")".Trim(); "exit $c"
if ($c -ne '0' -or (Select-String "$t\out.txt" -Pattern 'ERROR|NO ANSWER|denied' -Quiet)) { exit 1 }
