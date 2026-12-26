using System;
using System.Runtime.InteropServices;

namespace GoogleSapi
{
    // Layouts and vtable order follow sapi.h / sapiddk.h.
    [StructLayout(LayoutKind.Sequential)]
    public struct WaveFormat
    {
        public ushort Tag, Channels;
        public uint SamplesPerSec, AvgBytesPerSec;
        public ushort BlockAlign, BitsPerSample, Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct VoiceState
    {
        public int Action;
        public ushort LangId;
        public int Emphasis, RateAdj;
        public uint Volume;
        public int PitchMiddle, PitchRange;
        public uint SilenceMs;
        public IntPtr PhoneIds;
        public int PartOfSpeech;
        public IntPtr Category, Before, After;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct TextFragment
    {
        public IntPtr Next;
        public VoiceState State;
        public IntPtr Text;
        public uint Length, SourceOffset;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct SpEvent
    {
        public ushort EventId, ParamType;
        public uint StreamNumber;
        public ulong AudioOffset;
        public UIntPtr WParam;
        public IntPtr LParam;
    }

    [ComImport, Guid("9880499B-CCE9-11D2-B503-00C04F797396"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ISpTTSEngineSite
    {
        [PreserveSig] int AddEvents(ref SpEvent events, uint count);
        [PreserveSig] int GetEventInterest(out ulong mask);
        [PreserveSig] uint GetActions();
        [PreserveSig] int Write(IntPtr buffer, uint count, out uint written);
        [PreserveSig] int GetRate(out int rate);
        [PreserveSig] int GetVolume(out ushort volume);
        [PreserveSig] int GetSkipInfo(out int type, out int count);
        [PreserveSig] int CompleteSkip(int skipped);
    }

    [ComImport, Guid("A74D7C8E-4CC5-4F2F-A6EB-804DEE18500E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ISpTTSEngine
    {
        [PreserveSig] int Speak(uint flags, ref Guid formatId, IntPtr format, IntPtr fragments, ISpTTSEngineSite site);
        [PreserveSig] int GetOutputFormat(IntPtr targetId, IntPtr target, out Guid formatId, out IntPtr format);
    }

    [ComImport, Guid("5B559F40-E952-11D2-BB91-00C04F8EE6C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ISpObjectWithToken
    {
        [PreserveSig] int SetObjectToken(IntPtr token);
        [PreserveSig] int GetObjectToken(out IntPtr token);
    }

    [ComImport, Guid("14056581-E16C-11D2-BB90-00C04F8EE6C0"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ISpDataKey
    {
        [PreserveSig] int SetData([MarshalAs(UnmanagedType.LPWStr)] string name, uint size, IntPtr data);
        [PreserveSig] int GetData([MarshalAs(UnmanagedType.LPWStr)] string name, ref uint size, IntPtr data);
        [PreserveSig] int SetStringValue([MarshalAs(UnmanagedType.LPWStr)] string name, [MarshalAs(UnmanagedType.LPWStr)] string value);
        [PreserveSig] int GetStringValue([MarshalAs(UnmanagedType.LPWStr)] string name, out IntPtr value);
        [PreserveSig] int SetDWORD([MarshalAs(UnmanagedType.LPWStr)] string name, uint value);
        [PreserveSig] int GetDWORD([MarshalAs(UnmanagedType.LPWStr)] string name, out uint value);
        [PreserveSig] int OpenKey([MarshalAs(UnmanagedType.LPWStr)] string name, out IntPtr key);
    }
}
