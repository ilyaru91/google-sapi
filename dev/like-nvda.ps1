# Speaks the way NVDA does: own audio stream, XML text with bookmarks, asynchronous, interrupted.
$ErrorActionPreference = 'Stop'; [Console]::OutputEncoding = [Text.Encoding]::UTF8
Add-Type -TypeDefinition @"
using System; using System.Runtime.InteropServices; using System.Runtime.InteropServices.ComTypes;
[ComVisible(true), ClassInterface(ClassInterfaceType.None)] public class Sink : IStream {
  public long Bytes, Loud;
  public void Write(byte[] b, int n, IntPtr w) { Bytes += n; for (int i = 0; i < n; i++) if (b[i] != 0) Loud++; if (w != IntPtr.Zero) Marshal.WriteInt32(w, n); }
  public void Seek(long m, int o, IntPtr p) { if (p != IntPtr.Zero) Marshal.WriteInt64(p, Bytes); }
  public void Read(byte[] b, int n, IntPtr r) { throw new NotImplementedException(); } public void SetSize(long s) { } public void Commit(int f) { } public void Revert() { }
  public void CopyTo(IStream s, long n, IntPtr r, IntPtr w) { throw new NotImplementedException(); } public void LockRegion(long o, long n, int t) { } public void UnlockRegion(long o, long n, int t) { }
  public void Stat(out System.Runtime.InteropServices.ComTypes.STATSTG s, int f) { s = new System.Runtime.InteropServices.ComTypes.STATSTG(); } public void Clone(out IStream s) { throw new NotImplementedException(); } }
"@
"like NVDA, 64-bit $([Environment]::Is64BitProcess)"
foreach ($id in 'ru-ru-x-multi-seanet_dfc', 'ru-ru-x-multi_dfc', 'he-il-x-multi-seanet_hea') {
    $t = New-Object -ComObject SAPI.SpObjectToken; $t.SetId("HKEY_CURRENT_USER\Software\Microsoft\Speech\Voices\Tokens\GoogleSapi_$id", '', $false)
    $v = New-Object -ComObject SAPI.SpVoice; $v.Voice = $t; $v.EventInterests = 33790
    $sink = New-Object Sink; $c = New-Object -ComObject SAPI.SpCustomStream; $c.BaseStream = $sink; $c.Format.Type = 26; $v.AllowAudioOutputFormatChangesOnNextSet = $false; $v.AudioOutputStream = $c
    $x = '<pitch absmiddle="0"/><volume level="100"/><Bookmark Mark="1"/>OK. <pitch absmiddle="8"/>B<pitch absmiddle="0"/><Bookmark Mark="2"/> 123 &lt;tag&gt;<Bookmark Mark="3"/>'
    [void]$v.Speak($x, 9); $ok = $v.WaitUntilDone(20000); $full = $sink.Bytes
    for ($i = 0; $i -lt 15; $i++) { [void]$v.Speak($x, 9); Start-Sleep -Milliseconds (5 * $i); [void]$v.Speak('', 3) }
    $sink.Bytes = 0; [void]$v.Speak($x, 9); $ok2 = $v.WaitUntilDone(20000)
    "  ${id}: finished $ok/$ok2, $([int]($full / 48)) ms of sound, same after 15 interruptions: $($full -eq $sink.Bytes), non-zero $($sink.Loud -gt 1000), last bookmark $($v.Status.LastBookmark)"
}
