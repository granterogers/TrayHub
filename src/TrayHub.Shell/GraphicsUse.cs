using TrayHub.Core;
using static TrayHub.Shell.GraphicsStatistics;

namespace TrayHub.Shell;

/// <summary>Reads what programs use of the graphics chips. Use it from one thread.</summary>
internal sealed unsafe class GraphicsUse
{
    private const int MostAdapters = 16;   // MAX_ENUM_ADAPTERS in d3dkmthk.h

    /// <param name="Nodes">Parts that work side by side, such as for drawing and for video.</param>
    /// <param name="IsSeparate">It has memory of its own, unlike a chip inside the processor.</param>
    private readonly record struct Chip(long Luid, uint Nodes, bool IsSeparate);

    private Chip[] _chips = [];
    private bool _failed;

    /// <summary>Call this before each round of <see cref="Read"/>. Listing the chips opens them, so that is done again only when one is gone.</summary>
    public void Refresh()
    {
        if (!_failed && (_chips.Length == 0 || _chips.Any(c => Describe(c.Luid) is null)))
        {
            _chips = Find();
            _failed = _chips.Length == 0;   // Asking again each time would not help.
        }
    }

    /// <summary>The time a program has kept the chips busy so far, and the bytes it holds in a separate one.</summary>
    public (TimeSpan Busy, long Memory) Read(nint process)
    {
        long busy = 0, memory = 0;
        foreach (Chip chip in _chips)
        {
            Query query = new() { Type = ProcessAdapter, AdapterLuid = chip.Luid, Process = process };
            if (D3DKMTQueryStatistics(&query) != 0)
            {
                continue;   // It does not use this one.
            }

            for (uint node = 0; node < chip.Nodes; node++)
            {
                query = new() { Type = ProcessNode, AdapterLuid = chip.Luid, Process = process, Which = node };
                busy += D3DKMTQueryStatistics(&query) == 0 ? query.RunningTime : 0;
            }

            if (chip.IsSeparate)
            {
                query = new() { Type = ProcessSegmentGroup, AdapterLuid = chip.Luid, Process = process, Which = Local };
                memory += D3DKMTQueryStatistics(&query) == 0 ? query.Usage : 0;
            }
        }

        return (TimeSpan.FromTicks(busy), memory);
    }

    private static Chip[] Find()
    {
        D3DKMT_ADAPTERINFO* found = stackalloc D3DKMT_ADAPTERINFO[MostAdapters];
        D3DKMT_ENUMADAPTERS2 all = new() { NumAdapters = MostAdapters, pAdapters = found };
        int error = D3DKMTEnumAdapters2(&all);
        if (error != 0)
        {
            Log.Error("Apps", "Could not list the graphics chips", (uint)error);
            return [];
        }

        List<Chip> chips = [];
        for (int i = 0; i < all.NumAdapters; i++)
        {
            D3DKMTCloseAdapter(&found[i].hAdapter);
            if (Describe(found[i].AdapterLuid) is Chip chip)
            {
                chips.Add(chip);
            }
        }

        return [.. chips];
    }

    private static Chip? Describe(long luid)
    {
        Query query = new() { Type = Adapter, AdapterLuid = luid };
        return D3DKMTQueryStatistics(&query) == 0 ? new Chip(luid, query.NodeCount, (query.Flags & 3) > 1) : null;
    }
}
