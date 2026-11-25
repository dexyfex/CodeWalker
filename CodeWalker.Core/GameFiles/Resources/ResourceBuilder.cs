using CommunityToolkit.HighPerformance;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.GameFiles;

public sealed class ResourceBuilder
{
    private const int RESOURCE_IDENT = 0x37435352;
    private const int BASE_SIZE = 0x2000;
    private const int SKIP_SIZE = 16;//512;//256;//64;
    private const int ALIGN_SIZE = 16;//512;//64;

    public sealed class ResourceBuilderBlock
    {
        public IResourceBlock Block;
        public long Length;

        public ResourceBuilderBlock(IResourceBlock block)
        {
            Block = block;
            Length = block?.BlockLength ?? 0;
        }
    }
    public sealed class ResourceBuilderBlockSet
    {
        public bool IsSystemSet = false;
        public ResourceBuilderBlock RootBlock = null;
        public LinkedList<ResourceBuilderBlock> BlockList = new LinkedList<ResourceBuilderBlock>();
        public Dictionary<ResourceBuilderBlock, LinkedListNode<ResourceBuilderBlock>> BlockDict = new Dictionary<ResourceBuilderBlock, LinkedListNode<ResourceBuilderBlock>>();

        public int Count => BlockList.Count;

        public ResourceBuilderBlockSet(IList<IResourceBlock> blocks, bool sys)
        {
            IsSystemSet = sys;
            if (sys && (blocks.Count > 0))
            {
                RootBlock = new ResourceBuilderBlock(blocks[0]);
            }
            var list = new List<ResourceBuilderBlock>();
            int start = sys ? 1 : 0;
            for (int i = start; i < blocks.Count; i++)
            {
                var bb = new ResourceBuilderBlock(blocks[i]);
                list.Add(bb);
            }
            list.Sort((a, b) => b.Length.CompareTo(a.Length));
            foreach (var bb in list)
            {
                var ln = BlockList.AddLast(bb);
                BlockDict[bb] = ln;
            }
        }

        public ResourceBuilderBlock FindBestBlock(long maxSize)
        {
            var n = BlockList.First;
            while ((n != null) && (n.Value.Length > maxSize))
            {
                n = n.Next;
            }
            return n?.Value;
        }

        public ResourceBuilderBlock TakeBestBlock(long maxSize)
        {
            var r = FindBestBlock(maxSize);
            if (r != null)
            {
                if (BlockDict.TryGetValue(r, out LinkedListNode<ResourceBuilderBlock> ln))
                {
                    BlockList.Remove(ln);
                    BlockDict.Remove(r);
                }
            }
            return r;
        }

    }

    public static void GetBlocks(IResourceBlock rootBlock, out IList<IResourceBlock> sys, out IList<IResourceBlock> gfx)
    {
        var systemBlocks = new HashSet<IResourceBlock>();
        var graphicBlocks = new HashSet<IResourceBlock>();
        var processed = new HashSet<IResourceBlock>();


        void addBlock(IResourceBlock block)
        {
            if (block is IResourceSystemBlock)
            {
                if (!systemBlocks.Contains(block)) systemBlocks.Add(block);
            }
            else if(block is IResourceGraphicsBlock)
            {
                if (!graphicBlocks.Contains(block)) graphicBlocks.Add(block);
            }
        }
        void addChildren(IResourceBlock block)
        {
            if (block is IResourceSystemBlock sblock)
            {
                var references = sblock.GetReferences();
                foreach (var reference in references)
                {
                    if (!processed.Contains(reference))
                    {
                        processed.Add(reference);
                        addBlock(reference);
                        addChildren(reference);
                    }
                }
                var parts = sblock.GetParts();
                foreach (var part in parts)
                {
                    addChildren(part.Item2);
                }
            }
        }

        addBlock(rootBlock);
        addChildren(rootBlock);


        sys = new List<IResourceBlock>();
        foreach (var s in systemBlocks)
        {
            sys.Add(s);
        }
        gfx = new List<IResourceBlock>();
        foreach (var s in graphicBlocks)
        {
            gfx.Add(s);
        }
    }

    public static void AssignPositions(IList<IResourceBlock> blocks, uint basePosition, out RpfResourcePageFlags pageFlags, uint maxPageCount)
    {
        if ((blocks.Count > 0) && (blocks[0] is Meta))
        {
            //use naive packing strategy for Meta resources, due to crashes caused by the improved packing
            AssignPositionsForMeta(blocks, basePosition, out pageFlags);
            return;
        }

        var sys = (basePosition == 0x50000000);

        long pad(long p)
        {
            return ((ALIGN_SIZE - (p % ALIGN_SIZE)) % ALIGN_SIZE);
        }

        long largestBlockSize = 0; // find largest structure
        long startPageSize = BASE_SIZE;// 0x2000; // find starting page size
        long totalBlockSize = 0;
        foreach (var block in blocks)
        {
            var blockLength = block.BlockLength;
            totalBlockSize += blockLength;
            totalBlockSize += pad(totalBlockSize);
            if (largestBlockSize < blockLength)
            {
                largestBlockSize = blockLength;
            }
        }
        while (startPageSize < largestBlockSize)
        {
            startPageSize *= 2;
        }


        pageFlags = new RpfResourcePageFlags();
        var pageSizeMult = 1;

        while (true)
        {
            if (blocks.Count == 0) break;

            var blockset = new ResourceBuilderBlockSet(blocks, sys);
            var rootblock = blockset.RootBlock;
            var currentPosition = 0L;
            var currentPageSize = startPageSize;
            var currentPageStart = 0L;
            var currentPageSpace = startPageSize;
            var currentRemainder = totalBlockSize;
            var pageCount = 1;
            var pageCounts = new uint[9];
            var pageCountIndex = 0;
            var targetPageSize = Math.Max(65536 * pageSizeMult, startPageSize >> (sys ? 5 : 2));
            var minPageSize = Math.Max(512 * pageSizeMult, Math.Min(targetPageSize, startPageSize) >> 4);
            var baseShift = 0u;
            var baseSize = 512;
            while (baseSize < minPageSize)
            {
                baseShift++;
                baseSize *= 2;
                if (baseShift >= 0xF) break;
            }
            var baseSizeMax = baseSize << 8;
            var baseSizeMaxTest = startPageSize;
            while (baseSizeMaxTest < baseSizeMax)
            {
                pageCountIndex++;
                baseSizeMaxTest *= 2;
            }
            pageCounts[pageCountIndex] = 1;

            while (true)
            {
                var isroot = sys && (currentPosition == 0);
                var block = isroot ? rootblock : blockset.TakeBestBlock(currentPageSpace);
                var blockLength = block?.Length ?? 0;
                if (block != null)
                {
                    //add this block to the current page.
                    block.Block.FilePosition = basePosition + currentPosition;
                    var opos = currentPosition;
                    currentPosition += blockLength;
                    currentPosition += pad(currentPosition);
                    var usedspace = currentPosition - opos;
                    currentPageSpace -= usedspace;
                    currentRemainder -= usedspace;//blockLength;// 

                }
                else if (blockset.Count > 0)
                {
                    //allocate a new page
                    currentPageStart += currentPageSize;
                    currentPosition = currentPageStart;
                    block = blockset.FindBestBlock(long.MaxValue); //just find the biggest block
                    blockLength = block?.Length ?? 0;
                    while (blockLength <= (currentPageSize >> 1))//determine best new page size
                    {
                        if (currentPageSize <= minPageSize) break;
                        if (pageCountIndex >= 8) break;
                        if ((currentPageSize <= targetPageSize) && (currentRemainder >= (currentPageSize - minPageSize))) break;

                        currentPageSize = currentPageSize >> 1;
                        pageCountIndex++;
                    }
                    currentPageSpace = currentPageSize;
                    pageCounts[pageCountIndex]++;
                    pageCount++;
                }
                else
                {
                    break;
                }
            }


            pageFlags = new RpfResourcePageFlags(pageCounts, baseShift);

            if ((pageCount == pageFlags.Count) && (pageFlags.Size >= currentPosition) && (pageCount <= maxPageCount)) //make sure page counts fit in the flags value
            {
                break;
            }

            startPageSize *= 2;
            pageSizeMult *= 2;
        }

    }

    public static void AssignPositionsForMeta(IList<IResourceBlock> blocks, uint basePosition, out RpfResourcePageFlags pageFlags)
    {
        // find largest structure
        long largestBlockSize = 0;
        foreach (var block in blocks)
        {
            if (largestBlockSize < block.BlockLength)
                largestBlockSize = block.BlockLength;
        }

        // find minimum page size
        long currentPageSize = 0x2000;
        while (currentPageSize < largestBlockSize)
            currentPageSize *= 2;

        long currentPageCount;
        long currentPosition;
        while (true)
        {
            currentPageCount = 0;
            currentPosition = 0;

            // reset all positions
            foreach (var block in blocks)
                block.FilePosition = -1;

            foreach (var block in blocks)
            {
                if (block.FilePosition != -1)
                    throw new Exception("Block was already assigned a position!");

                // check if new page is necessary...
                // if yes, add a new page and align to it
                long maxSpace = currentPageCount * currentPageSize - currentPosition;
                if (maxSpace < (block.BlockLength + SKIP_SIZE))
                {
                    currentPageCount++;
                    currentPosition = currentPageSize * (currentPageCount - 1);
                }

                // set position
                block.FilePosition = basePosition + currentPosition;
                currentPosition += block.BlockLength; // + SKIP_SIZE; //is padding everywhere really necessary??

                // align...
                if ((currentPosition % ALIGN_SIZE) != 0)
                    currentPosition += (ALIGN_SIZE - (currentPosition % ALIGN_SIZE));
            }

            // break if everything fits...
            if (currentPageCount < 128)
                break;

            currentPageSize *= 2;
        }

        pageFlags = new RpfResourcePageFlags(RpfResourceFileEntry.GetFlagsFromBlocks((uint)currentPageCount, (uint)currentPageSize, 0));

    }


    public static void AssignPositions2(IList<IResourceBlock> blocks, uint basePosition, out RpfResourcePageFlags pageFlags, uint maxPageCount, bool gen9)
    {
        if ((blocks.Count > 0) && (blocks[0] is Meta))//TODO: try remove this?
        {
            //use naive packing strategy for Meta resources, due to crashes caused by the improved packing
            AssignPositionsForMeta(blocks, basePosition, out pageFlags);
            return;
        }

        //find optimal BaseShift value for the smallest block size
        //for small system blocks should be 0, but for large physical blocks can be much bigger
        //also, the largest block needs to fit into the largest page.
        //BaseSize = 0x2000 << BaseShift   (max BaseShift = 0xF)
        //then allocate page counts for the page sizes:
        //allows for 5 page sizes, each double the size of the previous, with max counts 0x7F, 0x3F, 0xF, 3, 1
        //also allows for 4 tail pages, each half the size of the previous, only one page of each size [TODO?] 

        var sys = (basePosition == 0x50000000);
        var maxPageSizeMult = 16L;//the biggest page is 16x the base page size.
        var maxPageSize = (0x2000 << 0xF) * maxPageSizeMult; //this is the size of the biggest possible page [4GB!]
        var maxBlockSize = 0L;
        var minBlockSize = (blocks.Count == 0) ? 0 : maxPageSize;
        if (gen9)
        {
            foreach (var block in blocks)
            {
                if (block.BlockLength_Gen9 > maxBlockSize) maxBlockSize = block.BlockLength_Gen9;
                if (block.BlockLength_Gen9 < minBlockSize) minBlockSize = block.BlockLength_Gen9;
            }
        }
        else
        {
            foreach (var block in blocks)
            {
                if (block.BlockLength > maxBlockSize) maxBlockSize = block.BlockLength;
                if (block.BlockLength < minBlockSize) minBlockSize = block.BlockLength;
            }
        }

        var baseShift = 0;//want to find the best value for this
        var baseSize = 0x2000L;//corresponding size for the baseShift value
        while (((baseSize < minBlockSize) || ((baseSize * maxPageSizeMult) < maxBlockSize)) && (baseShift < 0xF))
        {
            baseShift++;
            baseSize = 0x2000L << baseShift;
        }
        if ((baseSize * maxPageSizeMult) < maxBlockSize) throw new Exception("Unable to fit largest block!");



        var sortedBlocks = new List<IResourceBlock>();
        var rootBlock = (sys && (blocks.Count > 0)) ? blocks[0] : null;
        foreach (var block in blocks)
        {
            if (block == null) continue;
            if (block != rootBlock) sortedBlocks.Add(block);
        }
        if (gen9)
        {
            sortedBlocks.Sort((a, b) => b.BlockLength_Gen9.CompareTo(a.BlockLength_Gen9));
        }
        else
        {
            sortedBlocks.Sort((a, b) => b.BlockLength.CompareTo(a.BlockLength));
        }
        if (rootBlock != null) sortedBlocks.Insert(0, rootBlock);


        var pageCounts = new uint[5];
        var pageSizes = new List<long>[5];
        var blockPages = new Dictionary<IResourceBlock, (int, int, long)>();//(pageSizeIndex, pageIndex, offset)
        while (true)
        {
            for (int i = 0; i < 5; i++)
            {
                pageCounts[i] = 0;
                pageSizes[i] = null;
            }

            var largestPageSizeI = 0;
            var largestPageSize = baseSize;
            while (largestPageSize < maxBlockSize)
            {
                largestPageSizeI++;
                largestPageSize *= 2;
            }

            for (int i = 0; i < sortedBlocks.Count; i++)
            {
                var block = sortedBlocks[i];
                var size = gen9 ? block.BlockLength_Gen9 : block.BlockLength;
                if (i == 0)//first block should always go in the first page, it's either root block or largest
                {
                    pageSizes[largestPageSizeI] = new List<long>() { size };//allocate the first new page
                    blockPages[block] = (largestPageSizeI, 0, 0);
                }
                else
                {
                    var pageSizeIndex = 0;
                    var pageSize = baseSize;
                    while ((size > pageSize) && (pageSizeIndex < largestPageSizeI))//find the smallest page that will fit this block
                    {
                        pageSizeIndex++;
                        pageSize *= 2;
                    }
                    var found = false;//find an existing page of this size or larger which has space
                    var testPageSizeI = pageSizeIndex;
                    var testPageSize = pageSize;
                    while ((found == false) && (testPageSizeI <= largestPageSizeI))
                    {
                        var list = pageSizes[testPageSizeI];
                        if (list != null)
                        {
                            for (int p = 0; p < list.Count; p++)
                            {
                                var s = list[p];
                                s += ((ALIGN_SIZE - (s % ALIGN_SIZE)) % ALIGN_SIZE);
                                var o = s;
                                s += size;
                                if (s <= testPageSize)
                                {
                                    list[p] = s;
                                    found = true;
                                    blockPages[block] = (testPageSizeI, p, o);
                                    break;
                                }
                            }
                        }
                        testPageSizeI++;
                        testPageSize *= 2;
                    }
                    if (found == false)//couldn't find an existing page for this block, so allocate a new page
                    {
                        var list = pageSizes[pageSizeIndex];
                        if (list == null)
                        {
                            list = new List<long>();
                            pageSizes[pageSizeIndex] = list;
                        }
                        var pageIndex = list.Count;
                        list.Add(size);
                        blockPages[block] = (pageSizeIndex, pageIndex, 0);
                    }
                }
            }

            var testOk = true;
            var totalPageCount = 0u;
            for (int i = 0; i < 5; i++)
            {
                var pc = (uint)(pageSizes[i]?.Count ?? 0);
                pageCounts[i] = pc;
                totalPageCount += pc;
            }
            if (totalPageCount > maxPageCount) testOk = false;
            if (pageCounts[0] > 0x7F) testOk = false;
            if (pageCounts[1] > 0x3F) testOk = false;
            if (pageCounts[2] > 0xF) testOk = false;
            if (pageCounts[3] > 0x3) testOk = false;
            if (pageCounts[4] > 0x1) testOk = false;
            if (testOk) break;//everything fits, so we're done here
            if (baseShift >= 0xF) throw new Exception("Unable to pack blocks with largest possible base!");
            baseShift++;
            baseSize = 0x2000 << baseShift;
        }


            
        var pageOffset = 0L;//pages are allocated, assign actual positions
        var pageOffsets = new long[5];//base offsets for each page size
        for (int i = 4; i >= 0; i--)
        {
            pageOffsets[i] = pageOffset;
            var pageSize = baseSize * (1 << i);
            var pageCount = pageCounts[i];
            pageOffset += (pageSize * pageCount);
        }
        foreach (var kvp in blockPages)
        {
            var block = kvp.Key;
            var pageSizeIndex = kvp.Value.Item1;
            var pageIndex = kvp.Value.Item2;
            var offset = kvp.Value.Item3;
            var pageSize = baseSize * (1 << pageSizeIndex);
            var blockPosition = pageOffsets[pageSizeIndex] + (pageSize * pageIndex) + offset;
            block.FilePosition = basePosition + blockPosition;
        }


        var v = (uint)baseShift & 0xF;
        v += (pageCounts[4] & 0x1) << 4;
        v += (pageCounts[3] & 0x3) << 5;
        v += (pageCounts[2] & 0xF) << 7;
        v += (pageCounts[1] & 0x3F) << 11;
        v += (pageCounts[0] & 0x7F) << 17;
        pageFlags = new RpfResourcePageFlags(v);


    }


    public static byte[] Build(ResourceFileBase fileBase, int version, bool compress = true, bool gen9 = false)
    {

        fileBase.FilePagesInfo = new ResourcePagesInfo();

        IList<IResourceBlock> systemBlocks;
        IList<IResourceBlock> graphicBlocks;
        GetBlocks(fileBase, out systemBlocks, out graphicBlocks);

        //AssignPositions(systemBlocks, 0x50000000, out var systemPageFlags, 128);
        //AssignPositions(graphicBlocks, 0x60000000, out var graphicsPageFlags, 128 - systemPageFlags.Count);

        AssignPositions2(systemBlocks, 0x50000000, out var systemPageFlags, 128, gen9);
        AssignPositions2(graphicBlocks, 0x60000000, out var graphicsPageFlags, 128 - systemPageFlags.Count, gen9);


        fileBase.FilePagesInfo.SystemPagesCount = (byte)systemPageFlags.Count;
        fileBase.FilePagesInfo.GraphicsPagesCount = (byte)graphicsPageFlags.Count;


        var systemStream = new MemoryStream();
        var graphicsStream = new MemoryStream();
        var resourceWriter = new ResourceDataWriter(systemStream, graphicsStream);
        resourceWriter.IsGen9 = gen9;

        resourceWriter.Position = 0x50000000;
        foreach (var block in systemBlocks)
        {
            resourceWriter.Position = block.FilePosition;

            var pos_before = resourceWriter.Position;
            block.Write(resourceWriter);
            var pos_after = resourceWriter.Position;
            var blen = resourceWriter.IsGen9 ? block.BlockLength_Gen9 : block.BlockLength;

            if ((pos_after - pos_before) != blen)
            {
                throw new Exception("error in system length");
            }
        }

        resourceWriter.Position = 0x60000000;
        foreach (var block in graphicBlocks)
        {
            resourceWriter.Position = block.FilePosition;

            var pos_before = resourceWriter.Position;
            block.Write(resourceWriter);
            var pos_after = resourceWriter.Position;
            var blen = resourceWriter.IsGen9 ? block.BlockLength_Gen9 : block.BlockLength;

            if ((pos_after - pos_before) != blen)
            {
                throw new Exception("error in graphics length");
            }
        }




        // both pages go straight into one buffer; past the end of their streams they're zero padded
        var sysDataSize = (int)systemPageFlags.Size;
        var gfxDataSize = (int)graphicsPageFlags.Size;
        var tdata = new byte[sysDataSize + gfxDataSize];
        systemStream.Flush();
        systemStream.Position = 0;
        systemStream.ReadExactly(tdata.AsSpan(0, sysDataSize)[..(int)systemStream.Length]);
        graphicsStream.Flush();
        graphicsStream.Position = 0;
        graphicsStream.ReadExactly(tdata.AsSpan(sysDataSize, gfxDataSize)[..(int)graphicsStream.Length]);



        uint uv = (uint)version;
        uint sv = (uv >> 4) & 0xF;
        uint gv = (uv >> 0) & 0xF;
        uint sf = systemPageFlags.Value + (sv << 28);
        uint gf = graphicsPageFlags.Value + (gv << 28);


        byte[] data;
        if (compress)
        {
            data = Compress(tdata, ResourceHeaderSize);
        }
        else
        {
            data = new byte[ResourceHeaderSize + tdata.Length];
            tdata.CopyTo(data, ResourceHeaderSize);
        }
        WriteResourceHeader(data, version, sf, gf);

        return data;
    }






    private const int ResourceHeaderSize = 16;

    private static void WriteResourceHeader(Span<byte> data, int version, uint systemFlags, uint graphicsFlags)
    {
        BitConverter.TryWriteBytes(data, (uint)RESOURCE_IDENT);
        BitConverter.TryWriteBytes(data[4..], version);
        BitConverter.TryWriteBytes(data[8..], systemFlags);
        BitConverter.TryWriteBytes(data[12..], graphicsFlags);
    }

    public static byte[] AddResourceHeader(RpfResourceFileEntry entry, byte[] data)
    {
        if (data == null) return null;
        var newdata = new byte[ResourceHeaderSize + data.Length];
        WriteResourceHeader(newdata, entry.Version, entry.SystemFlags, entry.GraphicsFlags);
        data.CopyTo(newdata, ResourceHeaderSize);
        return newdata;
    }


    // quality 9 is what CompressionLevel.SmallestSize maps to, which the archives have always been written with
    private const int CompressionQuality = 9;

    /// <summary>
    /// Deflates data as it's stored in RPF archives.
    /// </summary>
    public static byte[] Compress(ReadOnlySpan<byte> data)
    {
        return Compress(data, 0);
    }

    /// <summary>
    /// Deflates data into a new array, leaving headerSize zeroed bytes at the start for a header.
    /// </summary>
    private static byte[] Compress(ReadOnlySpan<byte> data, int headerSize)
    {
        // one shot into a pooled worst case sized buffer, then copy out the used part
        var buffer = ArrayPool<byte>.Shared.Rent(checked((int)DeflateEncoder.GetMaxCompressedLength(data.Length)));
        try
        {
            if (!DeflateEncoder.TryCompress(data, buffer, out var written, CompressionQuality))
                throw new InvalidOperationException("Deflate output exceeded its maximum compressed length.");
            var result = new byte[headerSize + written];
            buffer.AsSpan(0, written).CopyTo(result.AsSpan(headerSize));
            return result;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>
    /// Decompresses data into output, returning the number of bytes written, or -1 when the data is invalid or
    /// doesn't fit.
    /// </summary>
    public static int DecompressInto(ReadOnlySpan<byte> data, Span<byte> output)
    {
        using var decoder = new DeflateDecoder();
        var status = decoder.Decompress(data, output, out _, out var written);
        return status is OperationStatus.Done or OperationStatus.NeedMoreData ? written : -1; // NeedMoreData: truncated, which Decompress also accepts
    }

    /// <summary>
    /// Inflates data from an RPF archive. sizeHint is the uncompressed size when it's known (from the entry):
    /// when it's right, the data is decoded straight into the returned array. A wrong hint only costs a copy.
    /// Truncated data gives what could be decoded, as DeflateStream did; invalid data throws InvalidDataException.
    /// </summary>
    public static byte[] Decompress(ReadOnlySpan<byte> data, int sizeHint = 0)
    {
        // deflate expands data at most about 1032:1, so a bigger hint is wrong and not worth allocating
        var maxSize = (int)Math.Min(data.Length * 1032L + 64, Array.MaxLength);

        // with a hint, decode straight into an array of that size, expecting to return it as is.
        // without one (or once it turns out too small) grow through pooled buffers and copy out the result,
        // so all that's allocated is the result itself.
        var pooled = sizeHint <= 0;
        var output = pooled
            ? ArrayPool<byte>.Shared.Rent((int)Math.Clamp(data.Length * 4L, 256, maxSize))
            : GC.AllocateUninitializedArray<byte>(Math.Min(sizeHint, maxSize));
        var consumed = 0;
        var length = 0;
        try
        {
            using var decoder = new DeflateDecoder();
            while (true)
            {
                var status = decoder.Decompress(data[consumed..], output.AsSpan(length), out var read, out var written);
                consumed += read;
                length += written;
                switch (status)
                {
                    case OperationStatus.DestinationTooSmall:
                        if (output.Length >= Array.MaxLength)
                            throw new InvalidDataException("The decompressed data is too large.");
                        var grown = ArrayPool<byte>.Shared.Rent((int)Math.Min(output.Length * 2L, Array.MaxLength));
                        output.AsSpan(0, length).CopyTo(grown);
                        if (pooled)
                            ArrayPool<byte>.Shared.Return(output);
                        output = grown;
                        pooled = true;
                        break;
                    case OperationStatus.InvalidData:
                        throw new InvalidDataException("The compressed data is invalid.");
                    default: // Done, or NeedMoreData when the data is truncated
                        return !pooled && length == output.Length ? output : output.AsSpan(0, length).ToArray();
                }
            }
        }
        finally
        {
            if (pooled)
                ArrayPool<byte>.Shared.Return(output);
        }
    }

}