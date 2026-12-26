using CodeWalker.GameFiles;

namespace CodeWalker.Core.Tests;

public class MrfFileTests
{
    // 'MoVE' version 2 with no header items, triggers or flags: an empty root State whose initial node
    // is a Tail. Offsets are relative to the field they're stored in, as Save() recalculates them, and
    // the State's (empty) transition and parameter arrays start where the State ends.
    private static byte[] MinimalMrf()
    {
        const int headerSize = 40, stateNodeSize = 64, tailNodeSize = 8;
        const int node = headerSize, nodeEnd = node + stateNodeSize, tail = nodeEnd;
        var data = new byte[headerSize + stateNodeSize + tailNodeSize];
        BitConverter.TryWriteBytes(data.AsSpan(0), 0x45566F4Du);              // Magic
        BitConverter.TryWriteBytes(data.AsSpan(4), 2u);                       // Version
        BitConverter.TryWriteBytes(data.AsSpan(20), (uint)(data.Length - 32)); // DataLength

        BitConverter.TryWriteBytes(data.AsSpan(tail), (ushort)MrfNodeType.Tail);
        BitConverter.TryWriteBytes(data.AsSpan(node), (ushort)MrfNodeType.State);
        BitConverter.TryWriteBytes(data.AsSpan(node + 8), tail - (node + 8));         // InitialNodeOffset
        BitConverter.TryWriteBytes(data.AsSpan(node + 28), nodeEnd - (node + 28));    // TransitionsOffset
        BitConverter.TryWriteBytes(data.AsSpan(node + 32), nodeEnd - (node + 32));    // InputParametersOffset
        BitConverter.TryWriteBytes(data.AsSpan(node + 40), nodeEnd - (node + 40));    // EventsOffset
        BitConverter.TryWriteBytes(data.AsSpan(node + 48), nodeEnd - (node + 48));    // OutputParametersOffset
        BitConverter.TryWriteBytes(data.AsSpan(node + 56), nodeEnd - (node + 56));    // OperationsOffset
        return data;
    }

    // The node list ends at EOF. The reader used to probe one more node type past the end, which
    // only worked while short reads were zero-filled, and threw once DataReader used ReadExactly.
    [Fact]
    public void Load_stops_reading_nodes_at_end_of_file()
    {
        var mrf = new MrfFile();
        mrf.Load(MinimalMrf(), null);

        Assert.Equal([MrfNodeType.State, MrfNodeType.Tail], mrf.AllNodes.Select(n => n.NodeType));
    }

    [Fact]
    public void Save_reproduces_loaded_bytes()
    {
        var data = MinimalMrf();
        var mrf = new MrfFile();
        mrf.Load(data, null);

        Assert.Equal(data, mrf.Save());
    }
}
