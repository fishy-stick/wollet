using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Wollet.Client;

internal static class DesktopSession
{
    // WTSINFOEXW starts with a DWORD level and an 8-byte aligned union
    // (WTSINFOEX_LEVEL1_W contains LARGE_INTEGER fields). Only read its prefix.
    [StructLayout(LayoutKind.Explicit)]
    internal struct Info
    {
        [FieldOffset(0)] public uint Level;
        [FieldOffset(8)] public uint SessionId;
        [FieldOffset(12)] public int State;
        [FieldOffset(16)] public int Flags;

        public readonly bool Allows(uint id) =>
            id is not (0 or uint.MaxValue) && Level == 1 && SessionId == id &&
            State == 0 && Flags == 1; // WTSActive, WTS_SESSIONSTATE_UNLOCK
    }

    [SupportedOSPlatform("windows")]
    public static bool IsInteractive(uint id) => Query(id).Allows(id);

    [SupportedOSPlatform("windows")]
    internal static Info Query(uint id)
    {
        const int sessionInfoEx = 25;
        if (!WTSQuerySessionInformationW(0, id, sessionInfoEx, out var buffer, out var size))
            return default;
        try
        {
            return buffer != 0 && size >= Marshal.SizeOf<Info>()
                ? Marshal.PtrToStructure<Info>(buffer) : default;
        }
        finally { WTSFreeMemory(buffer); }
    }

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    private static extern bool WTSQuerySessionInformationW(nint server, uint sessionId, int infoClass,
        out nint buffer, out uint size);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(nint buffer);
}
