using System.Buffers.Binary;
using KenshiPatchesAndFixesMeitou.Model;

namespace DataGen;

/// <summary>
/// The white gorillo's fur (0.3.0), after FieryPhoenix's White Gorillo Fur Fix (Workshop 3348770158): the strands on its back are drawn darker than
/// the fur painted on its skin under them, so it looks patchy. That mod's picture is the game's own <c>frog_gorilla_diffuse.dds</c> with lighter
/// strands; this makes the same kind of picture from the game's file, so nothing of that mod is shipped. Only the colours of the strands' corner
/// change, in every mip level; their shape (alpha) and the rest of the picture stay the game's, byte for byte.
/// </summary>
static class GorilloFur
{
    public const string Key = "gorillofur";
    public const string Title = "White Gorillo Fur Fix";
    const string FileName = "KpafWhiteGorilloFur.dds", Folder = "textures";
    const string Original = @".\data\animal\textures\frog_gorilla_diffuse.dds";

    /// <summary>
    /// The strands' corner of the 2048 x 2048 picture (texels), and how much lighter they get: from a mean of 151 to about 205 of 255.
    /// </summary>
    const int X1 = 248, Y0 = 520, Y1 = 1168;
    const float Gain = 1.38f;

    /// <summary>
    /// Writes the picture under <paramref name="modFolder"/> from <paramref name="game"/>'s.
    /// </summary>
    public static void Write(string game, string modFolder)
    {
        string source = Path.Combine(game, "data", "animal", "textures", "frog_gorilla_diffuse.dds");
        var dds = File.ReadAllBytes(source);
        int height = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(12)), width = BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(16));
        int mips = Math.Max(BinaryPrimitives.ReadInt32LittleEndian(dds.AsSpan(28)), 1);
        if (width != 2048 || height != 2048 || dds.AsSpan(84, 4).SequenceEqual("DXT5"u8) is false)
            throw new InvalidOperationException($"{source} is not the 2048 x 2048 DXT5 picture this was made for");

        int at = 128;
        for (int mip = 0; mip < mips; mip++)
        {
            int side = Math.Max(2048 >> mip, 1), blocks = (side + 3) / 4;
            for (int by = 0; by < blocks; by++)
                for (int bx = 0; bx < blocks; bx++, at += 16)
                {
                    // Whole blocks inside the corner only, so the skin round it never changes.
                    int x = (bx * 4 + 4) << mip, y = (by * 4) << mip, yEnd = (by * 4 + 4) << mip;
                    if (x > X1 || y < Y0 || yEnd > Y1) continue;

                    Lighten(dds.AsSpan(at + 8, 2));
                    Lighten(dds.AsSpan(at + 10, 2));
                }
        }
        if (at > dds.Length) throw new InvalidOperationException($"{source} ends early");

        Directory.CreateDirectory(Path.Combine(modFolder, Folder));
        File.WriteAllBytes(Path.Combine(modFolder, Folder, FileName), dds);
        Console.WriteLine($"{Folder}/{FileName}: {dds.Length} bytes, {mips} mip levels");
    }

    /// <summary>
    /// One end colour (5:6:5) of a block made lighter. DXT5 blocks always blend four colours, so the order of the two ends does not matter.
    /// </summary>
    static void Lighten(Span<byte> end)
    {
        int c = BinaryPrimitives.ReadUInt16LittleEndian(end);
        int Up(int v, int max) => Math.Min((int)MathF.Round(v * Gain), max);
        BinaryPrimitives.WriteUInt16LittleEndian(end, (ushort)(Up(c >> 11, 31) << 11 | Up(c >> 5 & 63, 63) << 5 | Up(c & 31, 31)));
    }

    /// <summary>
    /// The data file: the gorillo's fur pointed at the picture, both fields in one set.
    /// </summary>
    public static DataFile Data() => new()
    {
        Source = Key,
        SourceName = Title,
        SourceFile = "monkefurfix.mod",
        GeneratedFrom = "written by tools/DataGen from the base game's frog_gorilla_diffuse.dds, after the idea of monkefurfix.mod (Workshop 3348770158)",
        ChangeSets =
        [
            new ChangeSet
            {
                Id = $"{Key}/fur", Source = Key, Kind = Kinds.Fix, Category = Title,
                Description = "White gorillos' fur strands are as light as the fur on their skin, from a picture made of the game's own. The idea is "
                    + "FieryPhoenix's White Gorillo Fur Fix; none of its files is used. With monkefurfix.mod still enabled, that mod's picture stays.",
                Edits = [Edit("texture map"), Edit("texture map female")],
            },
        ],
    };

    static Edit Edit(string field)
    {
        var edit = new Edit
        {
            Op = EditOps.Field, Record = "43903-rebirth.mod", RecordName = "animal-gorillo", RecordType = "Attachment", FieldType = "filename", Field = field,
            Expected = RecordValues.Of(Original), New = RecordValues.Of($@".\mods\KenshiPatchesAndFixesMeitou\{Folder}\{FileName}"),
        };
        edit.Id = $"{Key}:{EditKeys.Of(edit)}";
        return edit;
    }
}
