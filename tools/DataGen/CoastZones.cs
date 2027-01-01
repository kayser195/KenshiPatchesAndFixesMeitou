using System.Buffers.Binary;
using Meitou.Data.Textures;

namespace DataGen;

/// <summary>
/// Builds this mod's coastal zone map (<c>zones/KpafZones.tga</c>) from the base game's <c>areasmap.tga</c> and <c>fullmap.tif</c>. Coastal land
/// pixels that the base map leaves black (NONE) take the nearest zone colour within 24 cells when at least a quarter of their 4x4 height samples
/// lie above sea level; inland black areas that do not touch the map's edge stay black.
/// </summary>
static class CoastZones
{
    public const string Folder = "zones";
    public const string FileName = "KpafZones.tga";

    const int Size = 256;
    const int HeightSize = 16385;
    const int CellStep = 64, SubGrid = 4, SubStep = CellStep / SubGrid, SubHalf = SubStep / 2;
    const int Radius = 24;
    const double HeightScale = 9800.0, WaterLevel = 100.0, LandThreshold = 0.25;

    /// <summary>
    /// Writes <c>zones/KpafZones.tga</c> under <paramref name="modFolder"/> from <paramref name="gameRoot"/>'s zone and height maps.
    /// </summary>
    public static void Write(string gameRoot, string modFolder)
    {
        string areasPath = Path.Combine(gameRoot, "data", "newland", "land", "areasmap.tga");
        byte[] sourceTga = File.ReadAllBytes(areasPath);
        if (sourceTga.Length < 18) throw new InvalidOperationException($"{areasPath}: shorter than a TGA header");
        if ((sourceTga[17] & 0x10) != 0) throw new InvalidOperationException($"{areasPath}: right-to-left TGA origin is not supported");
        bool topDown = (sourceTga[17] & 0x20) != 0;

        var image = TgaReader.Read(sourceTga);
        if (image.Width != Size || image.Height != Size)
            throw new InvalidOperationException($"{areasPath}: {image.Width}x{image.Height}, expected {Size}x{Size}");

        var original = new (byte R, byte G, byte B)[Size * Size];
        for (int z = 0; z < Size; z++)
        {
            for (int x = 0; x < Size; x++)
            {
                var (r, g, b, _) = image[x, z];
                original[z * Size + x] = (r, g, b);
            }
        }

        string heightPath = Path.Combine(gameRoot, "data", "newland", "land", "fullmap.tif");
        double[] land = SampleLand(heightPath);
        bool[] edgeBlack = EdgeBlack(original);
        var near = Offsets(Radius);

        var output = ((byte R, byte G, byte B)[])original.Clone();
        int filled = 0;
        for (int i = 0; i < original.Length; i++)
        {
            if (!edgeBlack[i] || land[i] < LandThreshold) continue;

            int x = i % Size, z = i / Size;
            foreach (var (_, dx, dz) in near)
            {
                int u = x + dx, v = z + dz;
                if ((uint)u < Size && (uint)v < Size && !IsBlack(original[v * Size + u]))
                {
                    output[i] = original[v * Size + u];
                    filled++;
                    break;
                }
            }
        }

        byte[] tga = EncodeTga(output, topDown);
        string dir = Path.Combine(modFolder, Folder);
        Directory.CreateDirectory(dir);
        File.WriteAllBytes(Path.Combine(dir, FileName), tga);
        Console.WriteLine($"{Folder}/{FileName}: {Size}x{Size} 24-bit TGA ({tga.Length} bytes), filled {filled} coastal pixels");
    }

    static bool IsBlack((byte R, byte G, byte B) pixel) => pixel.R == 0 && pixel.G == 0 && pixel.B == 0;

    /// <summary>
    /// Black (NONE) pixels connected (4-way) to the outer edge of the map. Inland black pockets stay false and are left black.
    /// </summary>
    static bool[] EdgeBlack((byte R, byte G, byte B)[] pixels)
    {
        var seen = new bool[Size * Size];
        var queue = new Queue<int>();

        void Seed(int x, int z)
        {
            int idx = z * Size + x;
            if (!IsBlack(pixels[idx]) || seen[idx]) return;

            seen[idx] = true;
            queue.Enqueue(idx);
        }

        for (int i = 0; i < Size; i++)
        {
            Seed(i, 0);
            Seed(i, Size - 1);
            Seed(0, i);
            Seed(Size - 1, i);
        }
        while (queue.Count > 0)
        {
            int idx = queue.Dequeue();
            int x = idx % Size, z = idx / Size;
            if (x > 0) Seed(x - 1, z);
            if (x + 1 < Size) Seed(x + 1, z);
            if (z > 0) Seed(x, z - 1);
            if (z + 1 < Size) Seed(x, z + 1);
        }
        return seen;
    }

    /// <summary>
    /// Non-zero offsets within <paramref name="radius"/> cells, sorted by squared distance then <c>dx</c>, <c>dz</c>.
    /// </summary>
    static List<(int DistSq, int Dx, int Dz)> Offsets(int radius)
    {
        var list = new List<(int, int, int)>();
        int limit = radius * radius;
        for (int dx = -radius; dx <= radius; dx++)
        {
            for (int dz = -radius; dz <= radius; dz++)
            {
                int d2 = dx * dx + dz * dz;
                if (d2 > 0 && d2 <= limit) list.Add((d2, dx, dz));
            }
        }
        list.Sort();
        return list;
    }

    /// <summary>
    /// Uncompressed 24-bit BGR TGA of <paramref name="pixels"/>, keeping the input's row order.
    /// </summary>
    static byte[] EncodeTga((byte R, byte G, byte B)[] pixels, bool topDown)
    {
        var tga = new byte[18 + Size * Size * 3];
        tga[2] = 2;
        BinaryPrimitives.WriteUInt16LittleEndian(tga.AsSpan(12), Size);
        BinaryPrimitives.WriteUInt16LittleEndian(tga.AsSpan(14), Size);
        tga[16] = 24;
        tga[17] = topDown ? (byte)0x20 : (byte)0x00;

        int at = 18;
        for (int row = 0; row < Size; row++)
        {
            int z = topDown ? row : Size - 1 - row;
            for (int x = 0; x < Size; x++)
            {
                var (r, g, b) = pixels[z * Size + x];
                tga[at++] = b;
                tga[at++] = g;
                tga[at++] = r;
            }
        }
        return tga;
    }

    /// <summary>
    /// The share of each zone cell's 4x4 height samples in <paramref name="path"/> (16385x16385 uncompressed uint16 TIFF strips) that lie above
    /// sea level.
    /// </summary>
    static double[] SampleLand(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        Span<byte> header = stackalloc byte[8];
        if (fs.Length < 8) throw new InvalidOperationException($"{path}: shorter than a TIFF header");
        fs.ReadExactly(header);

        bool le = (header[0], header[1]) switch
        {
            ((byte)'I', (byte)'I') => true,
            ((byte)'M', (byte)'M') => false,
            _ => throw new InvalidOperationException($"{path}: not a TIFF file"),
        };
        if (U16(header[2..4], le) != 42) throw new InvalidOperationException($"{path}: unsupported TIFF version (expected 42)");

        uint ifdOffset = U32(header[4..8], le);
        if ((long)ifdOffset + 2 > fs.Length) throw new InvalidOperationException($"{path}: TIFF IFD offset runs past end of file");
        fs.Position = ifdOffset;
        Span<byte> countBytes = stackalloc byte[2];
        fs.ReadExactly(countBytes);
        int entryCount = U16(countBytes, le);
        if ((long)ifdOffset + 2 + entryCount * 12L > fs.Length) throw new InvalidOperationException($"{path}: TIFF IFD runs past end of file");

        var ifd = new byte[entryCount * 12];
        fs.ReadExactly(ifd);

        uint width = 0, height = 0, compression = 1, samplesPerPixel = 1, orientation = 1, sampleFormat = 1;
        uint rowsPerStrip = HeightSize;
        uint[]? bitsPerSample = null, stripOffsets = null, stripByteCounts = null;
        for (int i = 0; i < entryCount; i++)
        {
            var entry = ifd.AsSpan(i * 12, 12);
            ushort tag = U16(entry[..2], le);
            switch (tag)
            {
                case 256: width = ReadSingleUint(fs, entry, le, path); break;
                case 257: height = ReadSingleUint(fs, entry, le, path); break;
                case 258: bitsPerSample = ReadUints(fs, entry, le, path); break;
                case 259: compression = ReadSingleUint(fs, entry, le, path); break;
                case 273: stripOffsets = ReadUints(fs, entry, le, path); break;
                case 274: orientation = ReadSingleUint(fs, entry, le, path); break;
                case 277: samplesPerPixel = ReadSingleUint(fs, entry, le, path); break;
                case 278: rowsPerStrip = ReadSingleUint(fs, entry, le, path); break;
                case 279: stripByteCounts = ReadUints(fs, entry, le, path); break;
                case 322:
                case 323: throw new InvalidOperationException($"{path}: tiled TIFF is not supported (expected uncompressed strips)");
                case 339: sampleFormat = ReadSingleUint(fs, entry, le, path); break;
            }
        }

        if (width != HeightSize || height != HeightSize)
            throw new InvalidOperationException($"{path}: {width}x{height}, expected {HeightSize}x{HeightSize}");
        if (compression != 1) throw new InvalidOperationException($"{path}: compression {compression} is not supported (expected uncompressed strips)");
        if (samplesPerPixel != 1 || bitsPerSample is not [16] || sampleFormat != 1)
            throw new InvalidOperationException($"{path}: expected 1-channel unsigned 16-bit samples");
        if (orientation != 1) throw new InvalidOperationException($"{path}: TIFF orientation {orientation} is not supported");
        if (rowsPerStrip == 0) throw new InvalidOperationException($"{path}: RowsPerStrip is 0");
        rowsPerStrip = Math.Min(rowsPerStrip, height);

        int expectedStrips = (int)(((long)height + rowsPerStrip - 1) / rowsPerStrip);
        if (stripOffsets is null || stripOffsets.Length < expectedStrips)
            throw new InvalidOperationException($"{path}: expected at least {expectedStrips} uncompressed strips");
        if (stripByteCounts is not null && stripByteCounts.Length < expectedStrips)
            throw new InvalidOperationException($"{path}: expected at least {expectedStrips} strip byte counts");

        var land = new double[Size * Size];
        var rowBuffer = new byte[HeightSize * 2];
        for (int z = 0; z < Size; z++)
        {
            for (int jz = 0; jz < SubGrid; jz++)
            {
                int sy = z * CellStep + jz * SubStep + SubHalf;
                ReadStripRow(fs, sy, rowsPerStrip, stripOffsets, stripByteCounts, rowBuffer, path);
                for (int x = 0; x < Size; x++)
                {
                    int above = 0;
                    for (int jx = 0; jx < SubGrid; jx++)
                    {
                        int sx = x * CellStep + jx * SubStep + SubHalf;
                        ushort raw = U16(rowBuffer.AsSpan(sx * 2, 2), le);
                        if (raw * HeightScale / 65535.0 > WaterLevel) above++;
                    }
                    land[z * Size + x] += above;
                }
            }
            for (int x = 0; x < Size; x++) land[z * Size + x] /= SubGrid * SubGrid;
        }
        return land;
    }

    static void ReadStripRow(FileStream fs, int y, uint rowsPerStrip, uint[] stripOffsets, uint[]? stripByteCounts, byte[] rowBuffer, string path)
    {
        int strip = (int)((uint)y / rowsPerStrip);
        int rowInStrip = (int)((uint)y % rowsPerStrip);
        long rowOffset = (long)rowInStrip * rowBuffer.Length;
        if (stripByteCounts is not null && rowOffset + rowBuffer.Length > stripByteCounts[strip])
            throw new InvalidOperationException($"{path}: strip {strip} is too short for row {y}");

        long fileOffset = (long)stripOffsets[strip] + rowOffset;
        if (fileOffset + rowBuffer.Length > fs.Length)
            throw new InvalidOperationException($"{path}: row {y} runs past end of file");

        fs.Position = fileOffset;
        fs.ReadExactly(rowBuffer);
    }

    static uint ReadSingleUint(FileStream fs, ReadOnlySpan<byte> entry, bool le, string path)
    {
        uint[] values = ReadUints(fs, entry, le, path);
        if (values.Length != 1) throw new InvalidOperationException($"{path}: expected 1 value for TIFF tag {U16(entry[..2], le)}, got {values.Length}");
        return values[0];
    }

    static uint[] ReadUints(FileStream fs, ReadOnlySpan<byte> entry, bool le, string path)
    {
        ushort type = U16(entry[2..4], le);
        uint count = U32(entry[4..8], le);
        int elemSize = type switch
        {
            1 => 1,
            3 => 2,
            4 => 4,
            _ => throw new InvalidOperationException($"{path}: unsupported TIFF tag type {type} on tag {U16(entry[..2], le)}"),
        };

        long totalBytes = (long)count * elemSize;
        byte[] raw;
        if (totalBytes <= 4)
        {
            raw = entry[8..12].ToArray();
        }
        else
        {
            uint offset = U32(entry[8..12], le);
            if ((long)offset + totalBytes > fs.Length)
                throw new InvalidOperationException($"{path}: TIFF tag {U16(entry[..2], le)} runs past end of file");

            fs.Position = offset;
            raw = new byte[totalBytes];
            fs.ReadExactly(raw);
        }

        var result = new uint[count];
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = elemSize switch
            {
                1 => raw[i],
                2 => U16(raw.AsSpan(i * 2, 2), le),
                _ => U32(raw.AsSpan(i * 4, 4), le),
            };
        }
        return result;
    }

    static ushort U16(ReadOnlySpan<byte> span, bool le) =>
        le ? BinaryPrimitives.ReadUInt16LittleEndian(span) : BinaryPrimitives.ReadUInt16BigEndian(span);

    static uint U32(ReadOnlySpan<byte> span, bool le) =>
        le ? BinaryPrimitives.ReadUInt32LittleEndian(span) : BinaryPrimitives.ReadUInt32BigEndian(span);
}
