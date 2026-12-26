using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace GoogleSapi
{
    internal struct Frame
    {
        public byte Op;
        public byte[] Body;   // without the sequence number
    }

    /// <summary>One pipe to the shared background process. Starts that process when needed.</summary>
    internal sealed class Connection : IDisposable
    {
        public const byte Audio = 1, Word = 2, Done = 3, Error = 4;

        readonly NamedPipeClientStream pipe;
        readonly Queue<Frame> frames = new Queue<Frame>();
        readonly object sending = new object();
        uint sequence;
        bool closed;

        Connection(SafePipeHandle handle)
        {
            pipe = new NamedPipeClientStream(PipeDirection.InOut, true, true, handle);
            var reader = new Thread(ReadLoop);
            reader.IsBackground = true;
            reader.Name = "GoogleSapi reader";
            reader.Start();
        }

        public bool Closed { get { lock (frames) return closed; } }

        /// <summary>Returns null when stop() asks to give up or the process cannot be started.</summary>
        public static Connection Open(string root, Func<bool> stop)
        {
            // Each version and each copy of the program has a process of its own. After an update a program that still
            // holds the old engine may start the old process again, and the new engine must not end up talking to it.
            uint copy = 2166136261;
            foreach (char c in root.ToLowerInvariant()) copy = unchecked((copy ^ c) * 16777619);
            string name = "GoogleSapi-" + typeof(Connection).Assembly.GetName().Version + "-" + copy.ToString("x8") + "-" + Process.GetCurrentProcess().SessionId;
            bool elevated = IsElevated();
            var clock = Stopwatch.StartNew();
            long nextStart = 0;
            while (clock.ElapsedMilliseconds < 15000)
            {
                var handle = Connect(name);
                // An administrator's process must not own the pipe ordinary programs look for.
                if (handle == null && elevated) handle = Connect(name + "-a");
                if (handle != null) return new Connection(handle);
                if (stop()) return null;
                if (clock.ElapsedMilliseconds >= nextStart)
                {
                    if (!Launch(root, elevated ? name + "-a" : name)) return null;
                    nextStart = clock.ElapsedMilliseconds + 5000;
                }
                Thread.Sleep(10);
            }
            return null;
        }

        public uint Speak(string voice, string text, float rate, float pitch)
        {
            byte[] v = Encoding.UTF8.GetBytes(voice), t = Encoding.UTF8.GetBytes(text);
            uint seq;
            lock (frames) { seq = ++sequence; frames.Clear(); }
            var body = new byte[13 + v.Length + t.Length];
            BitConverter.GetBytes(seq).CopyTo(body, 0);
            BitConverter.GetBytes(rate).CopyTo(body, 4);
            BitConverter.GetBytes(pitch).CopyTo(body, 8);
            body[12] = (byte)v.Length;
            v.CopyTo(body, 13);
            t.CopyTo(body, 13 + v.Length);
            Send(2, body);
            return seq;
        }

        public void Warm(string voice) { Send(1, Encoding.UTF8.GetBytes(voice)); }

        public void Cancel()
        {
            // Anything still on its way belongs to an old number and is thrown away by the reader.
            lock (frames) { sequence++; frames.Clear(); }
            Send(3, new byte[0]);
        }

        public void Consumed(uint seq, int bytes)
        {
            var body = new byte[8];
            BitConverter.GetBytes(seq).CopyTo(body, 0);
            BitConverter.GetBytes(bytes).CopyTo(body, 4);
            Send(4, body);
        }

        /// <summary>False means nothing arrived in time. A closed pipe throws.</summary>
        public bool TryRead(int milliseconds, out Frame frame)
        {
            lock (frames)
            {
                if (frames.Count == 0 && !closed) Monitor.Wait(frames, milliseconds);
                if (frames.Count > 0) { frame = frames.Dequeue(); return true; }
                if (closed) throw new IOException("speech process closed the connection");
                frame = new Frame();
                return false;
            }
        }

        void Send(byte op, byte[] body)
        {
            var data = new byte[5 + body.Length];
            BitConverter.GetBytes(body.Length + 1).CopyTo(data, 0);
            data[4] = op;
            body.CopyTo(data, 5);
            lock (sending) pipe.Write(data, 0, data.Length);
        }

        void ReadLoop()
        {
            try
            {
                var head = new byte[9];
                for (;;)
                {
                    Fill(head, 9);
                    int length = BitConverter.ToInt32(head, 0) - 5;
                    if (length < 0 || length > 8 * 1024 * 1024) throw new IOException("bad frame");
                    var frame = new Frame();
                    frame.Op = head[4];
                    frame.Body = new byte[length];
                    Fill(frame.Body, length);
                    lock (frames)
                        if (BitConverter.ToUInt32(head, 5) == sequence) { frames.Enqueue(frame); Monitor.Pulse(frames); }
                }
            }
            catch (Exception)
            {
                lock (frames) { closed = true; Monitor.PulseAll(frames); }
            }
        }

        void Fill(byte[] target, int count)
        {
            for (int have = 0; have < count;)
            {
                int n = pipe.Read(target, have, count - have);
                if (n <= 0) throw new EndOfStreamException();
                have += n;
            }
        }

        public void Dispose()
        {
            lock (frames) { closed = true; Monitor.PulseAll(frames); }
            try { pipe.Dispose(); } catch (Exception) { }
        }

        static bool IsElevated()
        {
            using (var id = WindowsIdentity.GetCurrent())
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator) || id.IsSystem;
        }

        static SafePipeHandle Connect(string name)
        {
            const uint readWrite = 0xC0000000, openExisting = 3, overlapped = 0x40000000, identifyOnly = 0x00110000;
            var h = CreateFile(@"\\.\pipe\" + name, readWrite, 0, IntPtr.Zero, openExisting, overlapped | identifyOnly, IntPtr.Zero);
            if (!h.IsInvalid) return h;
            h.Dispose();
            return null;
        }

        static bool Launch(string root, string pipeName)
        {
            string node = Path.Combine(root, "node.exe");
            var command = new StringBuilder();
            command.Append('"').Append(node).Append("\" \"").Append(Path.Combine(root, "server", "server.js")).Append("\" ")
                .Append(pipeName).Append(" \"").Append(Path.Combine(root, "engine")).Append("\" \"")
                .Append(Path.Combine(root, "voices")).Append('"');
            // NODE_* variables could make the process run someone else's code.
            var names = new List<string>();
            var all = Environment.GetEnvironmentVariables();
            foreach (DictionaryEntry e in all)
                if (!((string)e.Key).StartsWith("NODE_", StringComparison.OrdinalIgnoreCase)) names.Add((string)e.Key);
            names.Sort(StringComparer.OrdinalIgnoreCase);
            var block = new StringBuilder();
            foreach (string n in names) block.Append(n).Append('=').Append(all[n]).Append('\0');
            block.Append('\0');
            IntPtr env = Marshal.StringToHGlobalUni(block.ToString());
            try
            {
                const uint noWindow = 0x08000000, unicode = 0x400, aboveNormal = 0x8000, breakaway = 0x01000000;
                var si = new StartupInfo();
                si.Size = Marshal.SizeOf(typeof(StartupInfo));
                ProcessInfo pi;
                uint flags = noWindow | unicode | aboveNormal;
                // Leaving the caller's job keeps other programs talking when the caller closes.
                if (!CreateProcess(node, new StringBuilder(command.ToString()), IntPtr.Zero, IntPtr.Zero, false, flags | breakaway, env, root, ref si, out pi)
                    && !CreateProcess(node, new StringBuilder(command.ToString()), IntPtr.Zero, IntPtr.Zero, false, flags, env, root, ref si, out pi))
                    return false;
                CloseHandle(pi.Process);
                CloseHandle(pi.Thread);
                return true;
            }
            finally { Marshal.FreeHGlobal(env); }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct StartupInfo
        {
            public int Size;
            public IntPtr Reserved, Desktop, Title;
            public int X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
            public short Show, Reserved2Size;
            public IntPtr Reserved2, In, Out, Err;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct ProcessInfo { public IntPtr Process, Thread; public int ProcessId, ThreadId; }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern SafePipeHandle CreateFile(string name, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool CreateProcess(string app, StringBuilder command, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref StartupInfo si, out ProcessInfo pi);
        [DllImport("kernel32.dll")]
        static extern bool CloseHandle(IntPtr h);
    }
}
