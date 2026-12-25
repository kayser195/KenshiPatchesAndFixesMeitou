using System.Buffers.Binary;
using System.IO.Compression;

namespace DataGen;

/// <summary>
/// Decision D4(a): the Foodcube's 2x2 picture, made at generation time from the game's own <c>data/items/icons/Foodcube.png</c> (75x50) by
/// cutting out the 50x50 square at x 12-61, where the cube sits. Cubic Cubes' own <c>Foodcube3.png</c> is the same crop of the same base picture
/// (all its visible pixels match, design report "Change 2"), so the result looks the same while nothing of that mod's folder is shipped. The file
/// goes to the mod folder's <c>icons/</c>, the one file this code mod ships besides its data: MeitouClient looks item icons up by bare file name
/// in every enabled mod's <c>icons/</c> folder, so the name must be unique (Cubic Cubes' is Foodcube3.png).
/// </summary>
static class FoodcubeIcon
{
    /// <summary>
    /// The picture's file name, folder and the value the Foodcube's <c>icon</c> field gets.
    /// </summary>
    public const string FileName = "Foodcube_2x2.png";

    public const string Folder = "icons";

    public const string FieldValue = @".\mods\KenshiPatchesAndFixesMeitou\icons\" + FileName;

    /// <summary>
    /// The crop: x 12-61, all 50 rows.
    /// </summary>
    const int X0 = 12, Width = 50;

    /// <summary>
    /// Writes <c>icons/Foodcube_2x2.png</c> under <paramref name="modFolder"/> from <paramref name="game"/>'s picture; returns its path.
    /// </summary>
    public static string Write(string game, string modFolder)
    {
        string source = Path.Combine(game, "data", "items", "icons", "Foodcube.png");
        var (w, h, rgba) = Decode(File.ReadAllBytes(source));
        if (w != 75 || h != 50) throw new InvalidOperationException($"{source} is {w}x{h}, expected 75x50: review decision D4");

        var crop = new byte[Width * h * 4];
        for (int y = 0; y < h; y++) Array.Copy(rgba, (y * w + X0) * 4, crop, y * Width * 4, Width * 4);
        string dir = Path.Combine(modFolder, Folder);
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, FileName);
        File.WriteAllBytes(path, Encode(Width, h, crop));
        Console.WriteLine($"{Folder}/{FileName}: {Width}x{h} cut from {source} at x {X0}-{X0 + Width - 1} ({new FileInfo(path).Length} bytes)");
        return path;
    }

    /// <summary>
    /// An 8-bit RGBA, non-interlaced PNG's size and pixels (the only kind the game's icons are; anything else throws).
    /// </summary>
    static (int W, int H, byte[] Rgba) Decode(byte[] png)
    {
        int p = 8, w = 0, h = 0;
        var idat = new MemoryStream();
        while (p < png.Length)
        {
            int len = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(p));
            string type = System.Text.Encoding.ASCII.GetString(png, p + 4, 4);
            var data = png.AsSpan(p + 8, len);
            if (type == "IHDR")
            {
                w = BinaryPrimitives.ReadInt32BigEndian(data);
                h = BinaryPrimitives.ReadInt32BigEndian(data[4..]);
                if (data[8] != 8 || data[9] != 6 || data[12] != 0) throw new InvalidOperationException("Foodcube.png is not 8-bit RGBA non-interlaced");
            }
            else if (type == "IDAT") idat.Write(data);
            else if (type == "IEND") break;
            p += 12 + len;
        }

        idat.Position = 0;
        var raw = new MemoryStream();
        using (var z = new ZLibStream(idat, CompressionMode.Decompress)) z.CopyTo(raw);
        byte[] f = raw.ToArray();
        int stride = w * 4;
        var outp = new byte[h * stride];
        for (int y = 0; y < h; y++)
        {
            int filter = f[y * (stride + 1)];
            for (int x = 0; x < stride; x++)
            {
                int a = x >= 4 ? outp[y * stride + x - 4] : 0;
                int b = y > 0 ? outp[(y - 1) * stride + x] : 0;
                int c = x >= 4 && y > 0 ? outp[(y - 1) * stride + x - 4] : 0;
                int v = f[y * (stride + 1) + 1 + x];
                outp[y * stride + x] = (byte)(filter switch
                {
                    0 => v,
                    1 => v + a,
                    2 => v + b,
                    3 => v + ((a + b) >> 1),
                    4 => v + Paeth(a, b, c),
                    _ => throw new InvalidOperationException($"Foodcube.png: unknown filter {filter}"),
                });
            }
        }
        return (w, h, outp);
    }

    /// <summary>
    /// The Paeth predictor.
    /// </summary>
    static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    /// <summary>
    /// An 8-bit RGBA PNG of the pixels (filter 0 rows, one IDAT), with a text chunk naming where it was cut from.
    /// </summary>
    static byte[] Encode(int w, int h, byte[] rgba)
    {
        var ms = new MemoryStream();
        ms.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10]);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, w);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), h);
        ihdr[8] = 8; ihdr[9] = 6;
        Chunk(ms, "IHDR", ihdr);
        Chunk(ms, "tEXt", System.Text.Encoding.Latin1.GetBytes("Comment\0Cut from Kenshi's data/items/icons/Foodcube.png (x 12-61) by "
            + "KenshiPatchesAndFixesMeitou's DataGen"));
        var raw = new MemoryStream();
        for (int y = 0; y < h; y++)
        {
            raw.WriteByte(0);
            raw.Write(rgba, y * w * 4, w * 4);
        }
        var z = new MemoryStream();
        using (var zs = new ZLibStream(z, CompressionLevel.SmallestSize, leaveOpen: true)) zs.Write(raw.ToArray());
        Chunk(ms, "IDAT", z.ToArray());
        Chunk(ms, "IEND", []);
        return ms.ToArray();
    }

    /// <summary>
    /// One chunk with its CRC.
    /// </summary>
    static void Chunk(Stream s, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        byte[] t = System.Text.Encoding.ASCII.GetBytes(type);
        s.Write(t);
        s.Write(data);
        Span<byte> c = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(c, Crc(Crc(0xFFFFFFFFu, t), data) ^ 0xFFFFFFFFu);
        s.Write(c);
    }

    /// <summary>
    /// The PNG CRC-32 (polynomial 0xEDB88320) carried over <paramref name="bytes"/>.
    /// </summary>
    static uint Crc(uint crc, byte[] bytes)
    {
        foreach (byte b in bytes)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
        }
        return crc;
    }
}
