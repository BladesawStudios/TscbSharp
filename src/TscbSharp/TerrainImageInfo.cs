namespace TscbSharp;

/// <summary>One layer a scene's tiles carry, from the table at <c>+0x70</c> of the <c>.tscb</c>.</summary>
public sealed class TerrainImageInfo
{
    public required byte TypeId { get; init; }
    public required int Width { get; init; }
    public required int Margin { get; init; }
    public required uint Flags { get; init; }
    public required string TypeName { get; init; }
    public required string FileExtension { get; init; }
    public required string ResourceClass { get; init; }

    // Only Ocarina of Time keeps these at these offsets; Tears of the Kingdom's table differs here.
    public int ArrayCount { get; init; }
    public int MipCount { get; init; }
    public ushort FormatCode { get; init; }

    public int GridSize => Width + Margin * 2;

    public bool IsRearranged => (Flags & 0x02) != 0;

    public bool IsNormalMap => ResourceClass == "NormalMapResource";

    public int Channels => FormatCode switch
    {
        0x10 or 0x11 or 0x20 or 0x21 or 0x22 or 0x40 => 1,
        0x23 or 0x24 or 0x41 or 0x42 or 0x43 or 0x80 => 2,
        0x25 or 0x26 or 0x27 or 0x28 or 0x44 => 3,
        0x45 or 0x46 or 0x47 or 0x48 or 0x81 or 0x82 or 0x83 or 0xA0 => 4,
        _ => 0,
    };

    public int BytesPerTexel => FormatCode switch
    {
        0x10 or 0x11 => 1,
        0x20 or 0x21 or 0x22 or 0x23 or 0x24 or 0x25 or 0x26 or 0x27 or 0x28 => 2,
        0x40 or 0x41 or 0x42 or 0x43 or 0x44 or 0x45 or 0x46 or 0x47 or 0x48 => 4,
        0x80 or 0x81 or 0x82 or 0x83 => 8,
        0xA0 => 16,
        _ => 0,
    };
}
