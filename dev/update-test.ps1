# Checks the updater against the real releases page: finds the latest release, downloads and verifies it. Installs nothing.
param([Parameter(Mandatory)] [string]$Temp, [string]$Pretend = '0.9.0.0', [string]$App = "$PSScriptRoot\..\out\app\GoogleSapi.exe")
$ErrorActionPreference = 'Stop'
$asm = [Reflection.Assembly]::LoadFile((Resolve-Path $App).Path)
$any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$u = $asm.GetType('GoogleSapi.Manager.Updater')
"this program: $($u.GetProperty('Mine', $any).GetValue($null, $null))"
$r = $u.GetMethod('Check', $any).Invoke($null, @())
"newer than this program: $(if ($r) { $r.Version } else { 'nothing' })"
$u.GetField('mine', $any).SetValue($null, [Version]$Pretend)
$u.GetField('Folder', $any).SetValue($null, "$Temp\update")
$r = $u.GetMethod('Check', $any).Invoke($null, @())
"newer than ${Pretend}: $($r.Version), $($r.Size) bytes"
$script:last = 0
$progress = [Action[int]] { param($p) $script:last = $p }
$t = [Diagnostics.Stopwatch]::StartNew()
$exe = $u.GetMethod('Fetch', $any).Invoke($null, @($r, $progress))
"downloaded to $script:last% in $([int]$t.Elapsed.TotalSeconds) s: $exe, version $((Get-Item $exe).VersionInfo.FileVersion), $((Get-Item $exe).Length) bytes"
$good = $r.Sha256; $r.Sha256 = '0' * 64
try { [void]$u.GetMethod('Fetch', $any).Invoke($null, @($r, $progress)); 'WRONG: a damaged file was accepted' } catch { "damaged file refused: $($_.Exception.GetBaseException().Message)" }
$r.Sha256 = $good; $r.Url = 'https://example.com/x.zip'
try { [void]$u.GetMethod('Fetch', $any).Invoke($null, @($r, $progress)); 'WRONG: a foreign address was accepted' } catch { "foreign address refused: $($_.Exception.GetBaseException().Message)" }
$u.GetMethod('Clean', $any).Invoke($null, @()); "cleaned: $(-not (Test-Path "$Temp\update"))"
