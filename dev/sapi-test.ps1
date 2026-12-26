# Speaks through the real Windows SAPI. The registration is temporary and only for the current user.
param([string]$Part = 'all', [string]$Tag = 't')
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
$root = Split-Path $PSScriptRoot
$bin = "$root\out\app"
$clsid = '{7E0B5C1D-3C5E-4B52-9C59-5B8B0E0C6A11}'
$view = if ([Environment]::Is64BitProcess) { 'Registry64' } else { 'Registry32' }
$hkcu = [Microsoft.Win32.RegistryKey]::OpenBaseKey('CurrentUser', $view)
$cls = "Software\Classes\CLSID\$clsid"; $tokens = 'Software\GoogleSapiTest' + $Tag
function New-Voice($id) {
    $name = $id -replace ':', '_'
    $k = $hkcu.CreateSubKey("$tokens\$name"); $k.SetValue('', $id); $k.SetValue('CLSID', $clsid); $k.SetValue('VoiceId', $id)
    $a = $k.CreateSubKey('Attributes'); $a.SetValue('Name', $id); $a.SetValue('Language', $(if ($id -like 'he*') { '40d' } else { '419' })); $a.SetValue('Gender', 'Female'); $a.SetValue('Age', 'Adult'); $a.SetValue('Vendor', 'Google'); $a.Close(); $k.Close()
    $t = New-Object -ComObject SAPI.SpObjectToken; $t.SetId("HKEY_CURRENT_USER\$tokens\$name", '', $false); $t
}
function Out-Memory($voice) {
    $m = New-Object -ComObject SAPI.SpMemoryStream; $m.Format.Type = 26
    $voice.AllowAudioOutputFormatChangesOnNextSet = $false; $voice.AudioOutputStream = $m; $m
}
$k = $hkcu.CreateSubKey("$cls\InprocServer32")
$k.SetValue('', 'mscoree.dll'); $k.SetValue('ThreadingModel', 'Both'); $k.SetValue('Class', 'GoogleSapi.Engine')
$k.SetValue('Assembly', [Reflection.AssemblyName]::GetAssemblyName("$bin\GoogleSapiEngine.dll").FullName)
$k.SetValue('RuntimeVersion', 'v4.0.30319'); $k.SetValue('CodeBase', ([Uri]"$bin\GoogleSapiEngine.dll").AbsoluteUri); $k.Close()
try {
    "64-bit: $([Environment]::Is64BitProcess)"
    $v = New-Object -ComObject SAPI.SpVoice
    $sw = [Diagnostics.Stopwatch]::StartNew()
    $v.Voice = New-Voice 'ru-ru-x-multi-seanet:dfc'
    $m = Out-Memory $v
    [void]$v.Speak('Привет, это проверка.', 0)
    "first phrase, including start of everything: $($sw.ElapsedMilliseconds) ms, bytes $($m.GetData().Length)"
    $sw.Restart(); $m = Out-Memory $v; [void]$v.Speak('Кнопка', 0); "word, warm: $($sw.ElapsedMilliseconds) ms, bytes $($m.GetData().Length)"
    if ($Part -in 'all', 'forms') {
        foreach ($r in -10, 0, 10) { $v.Rate = $r; $m = Out-Memory $v; [void]$v.Speak('Сегодня хорошая погода.', 0); "rate $r : $([int]($m.GetData().Length / 48)) ms" }
        $v.Rate = 0
        foreach ($vol in 100, 50, 0) {
            $v.Volume = $vol; $m = Out-Memory $v; [void]$v.Speak('Кнопка', 0); $d = $m.GetData(); $peak = 0
            for ($i = 0; $i + 1 -lt $d.Length; $i += 2) { $s = [Math]::Abs([int][BitConverter]::ToInt16($d, $i)); if ($s -gt $peak) { $peak = $s } }; "volume $vol peak $peak"
        }
        $v.Volume = 100
        $v.EventInterests = 33790
        $m = Out-Memory $v
        $x = 'Один <bookmark mark="7"/>два <bookmark mark="конец"/>три<silence msec="500"/><pitch middle="10">четыре</pitch> <spell>НДС</spell> <volume level="30">тихо</volume>'
        [void]$v.Speak($x, 8); "xml: $([int]($m.GetData().Length / 48)) ms, last bookmark '$($v.Status.LastBookmark)' id $($v.Status.LastBookmarkId), last word at $($v.Status.InputWordPosition) len $($v.Status.InputWordLength) -> '$($x.Substring($v.Status.InputWordPosition, $v.Status.InputWordLength))'"
        $v.Voice = New-Voice 'he-il-x-multi-seanet:hea'; $m = Out-Memory $v; [void]$v.Speak('שלום לכולם', 0); "hebrew: $([int]($m.GetData().Length / 48)) ms"
    }
    if ($Part -in 'all', 'cancel', 'david') {
        # Real playback device, silent, interrupted over and over like a screen reader does.
        $v = New-Object -ComObject SAPI.SpVoice; if ($Part -ne 'david') { $v.Voice = New-Voice 'ru-ru-x-multi:dfc' }; $v.Volume = 0
        [void]$v.Speak('one', 0); $stops = @(); $rnd = New-Object Random 5
        for ($i = 0; $i -lt 60; $i++) {
            [void]$v.Speak("Hello there my friend, this is a long sentence. Number $i.", 1); Start-Sleep -Milliseconds $rnd.Next(0, 180)
            $sw.Restart(); [void]$v.Speak('', 3); $stops += $sw.ElapsedMilliseconds
        }
        $sw.Restart(); $done = $v.WaitUntilDone(5000); $stops = $stops | Sort-Object
        "60 interruptions: stop median $($stops[30]) ms, slowest $($stops[59]) ms; settled $done after $($sw.ElapsedMilliseconds) ms"
        $m = Out-Memory $v; [void]$v.Speak('one', 0); "next word $([int]($m.GetData().Length / 48)) ms long"
    }
    if ($Part -eq 'crash') {
        Get-CimInstance Win32_Process -Filter "Name='node.exe'" | Where-Object { $_.CommandLine -like "*$bin*" } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }
        $sw.Restart(); $m = Out-Memory $v; [void]$v.Speak('Кнопка', 0); "after killing the background process: $($m.GetData().Length) bytes in $($sw.ElapsedMilliseconds) ms"
    }
    "node processes: " + @(Get-CimInstance Win32_Process -Filter "Name='node.exe'" | Where-Object { $_.CommandLine -like "*$bin*" }).Count
} finally {
    $hkcu.DeleteSubKeyTree($cls, $false); $hkcu.DeleteSubKeyTree($tokens, $false)
}
