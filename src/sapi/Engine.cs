using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

[assembly: ComVisible(false)]
[assembly: AssemblyTitle("Google voices for SAPI 5")]

namespace GoogleSapi
{
    /// <summary>The SAPI 5 engine that programs load. All synthesis happens in the shared process.</summary>
    [ComVisible(true), Guid("7E0B5C1D-3C5E-4B52-9C59-5B8B0E0C6A11"), ClassInterface(ClassInterfaceType.None), ProgId("GoogleSapi.Engine")]
    public sealed class Engine : ISpTTSEngine, ISpObjectWithToken
    {
        const int S_OK = 0, E_FAIL = unchecked((int)0x80004005), E_POINTER = unchecked((int)0x80004003),
            E_INVALIDARG = unchecked((int)0x80070057), E_UNEXPECTED = unchecked((int)0x8000FFFF), E_OUTOFMEMORY = unchecked((int)0x8007000E);
        const uint Abort = 1, Skip = 2;
        const int Speaking = 0, Silence = 1, Pronounce = 2, Bookmark = 3, SpellOut = 4;
        const int Block = 4800;       // 100 ms: how often volume and cancellation are looked at
        const int BytesPerMs = 48;
        static readonly Guid WaveFormatId = new Guid("C31ADBAE-527F-4FF5-A230-F62BB61FF70C");
        static readonly string Root = Path.GetDirectoryName(new Uri(typeof(Engine).Assembly.CodeBase).LocalPath);

        readonly object gate = new object();
        IntPtr token, choice;         // choice: the registry key where the manager writes the voice
        Connection connection;

        ~Engine()
        {
            if (connection != null) connection.Dispose();
            foreach (IntPtr p in new[] { token, choice })
                if (p != IntPtr.Zero) try { Marshal.Release(p); } catch (Exception) { }
        }

        [UnmanagedFunctionPointer(CallingConvention.StdCall, CharSet = CharSet.Unicode)]
        delegate int GetString(IntPtr self, string name, out IntPtr value);

        /// <summary>
        /// The voice to speak with right now. Read before every phrase, so a choice made in the manager works at once.
        /// Called through the vtable: Speak runs on another thread than SetObjectToken, and a wrapper object would be tied to its own.
        /// </summary>
        static string ReadVoice(IntPtr key)
        {
            string id = ReadString(key, "VoiceId");
            return string.IsNullOrEmpty(id) || id.Length > 120 || id.IndexOf(':') < 1 ? null : id;
        }

        /// <summary>The voice, followed by those for other alphabets when automatic switching is on. See server\languages.js.</summary>
        static string ReadVoices(IntPtr key)
        {
            string all = ReadVoice(key);
            string rate = ReadString(key, "VoiceRate");
            if (all != null && !string.IsNullOrEmpty(rate) && rate.Length <= 3) all += "*" + rate;
            if (all == null || ReadString(key, "Auto") != "1") return all;
            foreach (string part in (ReadString(key, "AutoVoices") ?? "").Split('|'))
                if (part.Length > 0 && Encoding.UTF8.GetByteCount(all + "|" + part) <= 255) all += "|" + part;    // one byte holds the length
            return all;
        }

        static string ReadString(IntPtr key, string name)
        {
            if (key == IntPtr.Zero) return null;
            IntPtr slot = Marshal.ReadIntPtr(Marshal.ReadIntPtr(key), 6 * IntPtr.Size), text;    // ISpDataKey::GetStringValue
            if (((GetString)Marshal.GetDelegateForFunctionPointer(slot, typeof(GetString)))(key, name, out text) < 0) return null;
            string value = Marshal.PtrToStringUni(text);
            Marshal.FreeCoTaskMem(text);
            return value;
        }

        public int SetObjectToken(IntPtr value)
        {
            if (value == IntPtr.Zero) return E_POINTER;
            try
            {
                IntPtr dataKey, attributes;
                Guid iid = typeof(ISpDataKey).GUID;
                int hr = Marshal.QueryInterface(value, ref iid, out dataKey);
                if (hr < 0) return hr;
                // A token may name its voice itself (the manager's sample does), otherwise the choice is in Attributes.
                if (ReadVoice(dataKey) == null)
                {
                    var key = (ISpDataKey)Marshal.GetObjectForIUnknown(dataKey);
                    hr = key.OpenKey("Attributes", out attributes);
                    Marshal.ReleaseComObject(key);
                    Marshal.Release(dataKey);
                    if (hr < 0) return hr;
                    dataKey = attributes;
                    if (ReadVoice(dataKey) == null) { Marshal.Release(dataKey); return E_INVALIDARG; }
                }
                Marshal.AddRef(value);
                if (token != IntPtr.Zero) Marshal.Release(token);
                if (choice != IntPtr.Zero) Marshal.Release(choice);
                token = value;
                choice = dataKey;
                // Load the voice now, so the first phrase does not have to wait for it.
                ThreadPool.QueueUserWorkItem(delegate { Prepare(); });
                return S_OK;
            }
            catch (Exception) { return E_FAIL; }
        }

        public int GetObjectToken(out IntPtr value)
        {
            value = token;
            if (token == IntPtr.Zero) return E_UNEXPECTED;
            Marshal.AddRef(token);
            return S_OK;
        }

        void Prepare()
        {
            try { lock (gate) if (Connect(delegate { return false; })) connection.Warm(ReadVoices(choice)); }
            catch (Exception) { }
        }

        public int GetOutputFormat(IntPtr targetId, IntPtr target, out Guid formatId, out IntPtr format)
        {
            formatId = WaveFormatId;
            format = Marshal.AllocCoTaskMem(18);
            var f = new WaveFormat();
            f.Tag = 1; f.Channels = 1; f.SamplesPerSec = 24000; f.AvgBytesPerSec = 48000; f.BlockAlign = 2; f.BitsPerSample = 16;
            byte[] raw = new byte[20];
            GCHandle pin = GCHandle.Alloc(raw, GCHandleType.Pinned);
            try { Marshal.StructureToPtr(f, pin.AddrOfPinnedObject(), false); }
            finally { pin.Free(); }
            Marshal.Copy(raw, 0, format, 18);   // WAVEFORMATEX is packed: 18 bytes, not 20
            return S_OK;
        }

        // --- What has to be said, in order ---
        sealed class Mark { public int Position; public string Name; }
        sealed class Part
        {
            public int SilenceMs;                              // > 0: a pause and nothing else
            public VoiceState State;
            public readonly StringBuilder Text = new StringBuilder();
            public readonly List<int> Source = new List<int>(); // position in the caller's text for every char
            public readonly List<Mark> Marks = new List<Mark>();
        }

        static bool SameVoice(VoiceState a, VoiceState b)
        {
            return a.RateAdj == b.RateAdj && a.Volume == b.Volume && a.PitchMiddle == b.PitchMiddle;
        }

        /// <summary>
        /// Neighbouring fragments become one phrase. SAPI cuts text at every bookmark, and speaking
        /// those pieces separately would put a pause and a wrong intonation at each one.
        /// </summary>
        static List<Part> Collect(IntPtr fragment)
        {
            var parts = new List<Part>();
            Part current = null;
            for (; fragment != IntPtr.Zero;)
            {
                var f = (TextFragment)Marshal.PtrToStructure(fragment, typeof(TextFragment));
                fragment = f.Next;
                string text = f.Text != IntPtr.Zero && f.Length > 0 ? Marshal.PtrToStringUni(f.Text, (int)f.Length) : "";
                int action = f.State.Action;
                if (action == Silence)
                {
                    current = new Part();
                    current.SilenceMs = (int)Math.Min(f.State.SilenceMs, 60000);
                    if (current.SilenceMs > 0) parts.Add(current);
                    current = null;
                }
                else if (action == Bookmark)
                {
                    if (current == null) { current = new Part(); current.State.Action = -1; parts.Add(current); }
                    var m = new Mark();
                    m.Position = current.Text.Length;
                    m.Name = text;
                    current.Marks.Add(m);
                }
                else if ((action == Speaking || action == Pronounce || action == SpellOut) && text.Length > 0)
                {
                    if (current != null && current.State.Action == -1) current.State = f.State;
                    if (current == null || !SameVoice(current.State, f.State))
                    {
                        current = new Part();
                        current.State = f.State;
                        parts.Add(current);
                    }
                    if (current.Text.Length > 0 && !char.IsWhiteSpace(current.Text[current.Text.Length - 1]) && !char.IsWhiteSpace(text[0]))
                    { current.Text.Append(' '); current.Source.Add((int)f.SourceOffset); }
                    for (int i = 0; i < text.Length; i++)
                    {
                        current.Text.Append(text[i] == '\0' ? ' ' : text[i]);
                        current.Source.Add((int)f.SourceOffset + i);
                        if (action == SpellOut && !char.IsHighSurrogate(text[i]))
                        { current.Text.Append(' '); current.Source.Add((int)f.SourceOffset + i); }
                    }
                }
            }
            return parts;
        }

        // --- One call to Speak ---
        sealed class Output : IDisposable
        {
            public readonly ISpTTSEngineSite Site;
            public ulong Offset;
            public int Failure;
            readonly IntPtr buffer = Marshal.AllocHGlobal(Block);
            readonly byte[] scratch = new byte[Block];
            readonly ulong interest;

            public Output(ISpTTSEngineSite site) { Site = site; site.GetEventInterest(out interest); }
            public void Dispose() { Marshal.FreeHGlobal(buffer); }

            /// <summary>True when the caller wants silence now.</summary>
            public bool Stopped()
            {
                if (Failure < 0) return true;
                uint actions = Site.GetActions();
                if ((actions & Abort) != 0) return true;
                if ((actions & Skip) != 0)
                {
                    int type, count;
                    Site.GetSkipInfo(out type, out count);
                    Site.CompleteSkip(0);
                }
                return false;
            }

            public bool Play(byte[] pcm, int length, uint partVolume)
            {
                for (int at = 0; at < length;)
                {
                    if (Stopped()) return false;
                    int n = Math.Min(Block, length - at);
                    if (pcm == null) Array.Clear(scratch, 0, n);
                    else
                    {
                        ushort master;
                        if (Site.GetVolume(out master) < 0) master = 100;
                        int gain = (int)(Math.Min((uint)master, 100u) * Math.Min(partVolume, 100u) * 65536 / 10000);
                        if (gain == 65536) Buffer.BlockCopy(pcm, at, scratch, 0, n);
                        else for (int i = 0; i + 1 < n; i += 2)
                        {
                            int s = (short)(pcm[at + i] | pcm[at + i + 1] << 8) * gain >> 16;
                            scratch[i] = (byte)s;
                            scratch[i + 1] = (byte)(s >> 8);
                        }
                    }
                    Marshal.Copy(scratch, 0, buffer, n);
                    for (int done = 0; done < n;)
                    {
                        uint written;
                        int hr = Site.Write(new IntPtr(buffer.ToInt64() + done), (uint)(n - done), out written);
                        if (hr < 0) { Failure = hr; return false; }
                        if (written == 0) { if (Stopped()) return false; Thread.Sleep(1); }
                        done += (int)written;
                    }
                    at += n;
                    Offset += (ulong)n;
                }
                return true;
            }

            public void WordEvent(ulong at, int source, int length)
            {
                if ((interest & 1UL << 5) == 0) return;
                var e = new SpEvent();
                e.EventId = 5;
                e.AudioOffset = at;
                e.WParam = new UIntPtr((uint)length);
                e.LParam = new IntPtr(source);
                Site.AddEvents(ref e, 1);
            }

            public void MarkEvent(ulong at, string name)
            {
                if ((interest & 1UL << 4) == 0) return;
                IntPtr text = Marshal.StringToCoTaskMemUni(name);
                try
                {
                    int number;
                    var e = new SpEvent();
                    e.EventId = 4;
                    e.ParamType = 4;                // LPARAM is a string; SAPI copies it
                    e.AudioOffset = at;
                    e.WParam = int.TryParse(name, out number) && number >= 0 ? new UIntPtr((uint)number) : UIntPtr.Zero;
                    e.LParam = text;
                    Site.AddEvents(ref e, 1);
                }
                finally { Marshal.FreeCoTaskMem(text); }
            }
        }

        public int Speak(uint flags, ref Guid formatId, IntPtr format, IntPtr fragments, ISpTTSEngineSite site)
        {
            if (site == null) return E_POINTER;
            if (ReadVoice(choice) == null) return E_UNEXPECTED;
            try
            {
                using (var output = new Output(site))
                {
                    while (!Monitor.TryEnter(gate, 10)) if (output.Stopped()) return S_OK;
                    try
                    {
                        foreach (var part in Collect(fragments))
                        {
                            if (output.Stopped()) break;
                            if (part.SilenceMs > 0) { if (!output.Play(null, part.SilenceMs * BytesPerMs, 0)) break; }
                            else if (!Say(part, output)) break;
                        }
                    }
                    finally { Monitor.Exit(gate); }
                    return output.Failure;
                }
            }
            catch (OutOfMemoryException) { return E_OUTOFMEMORY; }
            catch (Exception) { return E_FAIL; }
            finally
            {
                // Without this SAPI objects, and the sound device with them, live until the garbage collector runs.
                if (Marshal.IsComObject(site)) Marshal.ReleaseComObject(site);
            }
        }

        bool Connect(Func<bool> stop)
        {
            if (connection != null && !connection.Closed) return true;
            if (connection != null) connection.Dispose();
            connection = Connection.Open(Root, stop);
            return connection != null;
        }

        static bool HasSound(StringBuilder text)
        {
            for (int i = 0; i < text.Length; i++) if (!char.IsWhiteSpace(text[i])) return true;
            return false;
        }

        bool Say(Part part, Output output)
        {
            int mark = 0;
            ulong start = output.Offset;
            if (HasSound(part.Text))
            {
                // If the shared process died before making a sound, start it again and repeat once.
                for (int attempt = 0; ; attempt++)
                {
                    try
                    {
                        if (!Connect(output.Stopped))
                        {
                            if (!output.Stopped()) output.Failure = E_FAIL;
                            return false;
                        }
                        if (!Stream(part, output, start, ref mark)) return false;
                        break;
                    }
                    catch (IOException) { if (attempt > 0 || output.Offset != start) throw; }
                    catch (ObjectDisposedException) { if (attempt > 0 || output.Offset != start) throw; }
                }
            }
            for (; mark < part.Marks.Count; mark++) output.MarkEvent(output.Offset, part.Marks[mark].Name);
            return true;
        }

        bool Stream(Part part, Output output, ulong start, ref int mark)
        {
            int rate;
            if (output.Site.GetRate(out rate) < 0) rate = 0;
            rate = Math.Max(-10, Math.Min(10, rate + part.State.RateAdj));
            string text = part.Text.ToString();
            // SAPI's own scale: +10 is three times faster, 24 pitch steps are one octave.
            uint seq = connection.Speak(ReadVoices(choice), text, (float)Math.Pow(3, rate / 10.0),
                (float)Math.Pow(2, Math.Max(-24, Math.Min(24, part.State.PitchMiddle)) / 24.0));
            int unreported = 0;
            for (;;)
            {
                Frame frame;
                if (output.Stopped()) { connection.Cancel(); return false; }
                if (!connection.TryRead(10, out frame)) continue;
                switch (frame.Op)
                {
                    case Connection.Audio:
                        if (!output.Play(frame.Body, frame.Body.Length & ~1, part.State.Volume)) { connection.Cancel(); return false; }
                        unreported += frame.Body.Length;
                        if (unreported >= 24000) { connection.Consumed(seq, unreported); unreported = 0; }
                        break;
                    case Connection.Word:
                        ulong at = start + BitConverter.ToUInt32(frame.Body, 0) * 2UL;
                        int first = BitConverter.ToInt32(frame.Body, 4), end = Math.Min(text.Length, first + BitConverter.ToInt32(frame.Body, 8));
                        while (mark < part.Marks.Count && part.Marks[mark].Position < end) output.MarkEvent(at, part.Marks[mark++].Name);
                        while (first < end && !char.IsLetterOrDigit(text[first])) first++;
                        while (end > first && !char.IsLetterOrDigit(text[end - 1])) end--;
                        if (end > first) output.WordEvent(at, part.Source[first], part.Source[end - 1] - part.Source[first] + 1);
                        break;
                    case Connection.Done:
                        return true;
                    case Connection.Error:
                        output.Failure = E_FAIL;
                        return false;
                }
            }
        }
    }
}
