using System.Runtime.InteropServices;

namespace TrayHub.Shell;

/// <summary>
/// What programs use of the graphics chips. Source: d3dkmthk.h, Windows SDK 10.0.26100.0.
/// The sizes and offsets are those the C compiler gives for x64, and hold for arm64 too, as both use 8-byte pointers.
/// </summary>
internal static unsafe partial class GraphicsStatistics
{
    // D3DKMT_QUERYSTATISTICS_TYPE
    public const int Adapter = 0;
    public const int ProcessAdapter = 2;
    public const int ProcessNode = 6;
    public const int ProcessSegmentGroup = 9;

    // D3DKMT_MEMORY_SEGMENT_GROUP
    public const uint Local = 0;

    // LUID holds two 32-bit numbers, so nothing here starts on an 8-byte boundary.
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    public struct D3DKMT_ADAPTERINFO
    {
        public uint hAdapter;
        public long AdapterLuid;
        public uint NumOfSources;
        public int bPrecisePresentRegionsPreferred;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct D3DKMT_ENUMADAPTERS2
    {
        public uint NumAdapters;
        public D3DKMT_ADAPTERINFO* pAdapters;
    }

    /// <summary>D3DKMT_QUERYSTATISTICS. Which result is filled in depends on the type.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 808)]
    public struct Query
    {
        [FieldOffset(0)]
        public int Type;
        [FieldOffset(4)]
        public long AdapterLuid;
        [FieldOffset(16)]
        public nint Process;

        // Adapter
        [FieldOffset(28)]
        public uint NodeCount;
        [FieldOffset(736)]
        public ulong Flags;   // The lowest two bits are NumberOfMemoryGroups.

        // ProcessNode. The header says microseconds, but Windows' own "GPU Engine" counter shows these are units of 100 ns (build 26300).
        [FieldOffset(24)]
        public long RunningTime;

        // ProcessSegmentGroup
        [FieldOffset(40)]
        public long Usage;

        // Which node or segment group to ask about.
        [FieldOffset(800)]
        public uint Which;
    }

    // https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtenumadapters2
    [LibraryImport("gdi32.dll")]
    public static partial int D3DKMTEnumAdapters2(D3DKMT_ENUMADAPTERS2* adapters);

    // https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtcloseadapter
    [LibraryImport("gdi32.dll")]
    public static partial int D3DKMTCloseAdapter(uint* adapter);

    // The process handle needs PROCESS_QUERY_INFORMATION. It answers STATUS_INVALID_PARAMETER for a program that does not use the chip.
    // https://learn.microsoft.com/en-us/windows-hardware/drivers/ddi/d3dkmthk/nf-d3dkmthk-d3dkmtquerystatistics
    [LibraryImport("gdi32.dll")]
    public static partial int D3DKMTQueryStatistics(Query* query);
}
