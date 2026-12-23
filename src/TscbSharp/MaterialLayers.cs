namespace TscbSharp;

public static class MaterialLayers
{
    /// <summary>
    /// What a texel holds where the archives name no material at all.
    /// </summary>
    public const byte NoMaterial = 255;

    public const byte MaxLayer = 120;

    public static readonly byte[] IndexToLayer =
    [
          0,  1,  2,  3,  4,  5,  6,  7,  8,  9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20,
         21, 22, 23, 24, 25, 26, 27, 28, 17, 18,  0, 29, 30, 31, 32, 33, 34, 35, 36,
         37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55,
         56, 57, 58, 59,  7, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71,  0, 72,
         73, 74, 75, 76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91,
         92, 93, 94, 95, 96, 97, 98, 99,100,101,102,103,104,105,106,107,108,
        109,110,111,112,113,114,115,116,117,118,119,120
    ];

    public static readonly byte[] LayerToIndex = BuildLayerToIndex();

    /// <summary>
    /// Set in a material's id where the index is not the first that names its layer: another
    /// material that draws the same texture, with tiling, detail and relief of its own.
    /// </summary>
    public const byte Other = 0x80;

    /// <summary>
    /// Each index as an id: its layer, with <see cref="Other"/> set where an earlier index names
    /// the layer too. 31 and 76 come out the same, and hold the same values in every scene.
    /// </summary>
    public static readonly byte[] IndexToId =
        [.. IndexToLayer.Select((layer, index) => LayerToIndex[layer] == index ? layer : (byte)(layer | Other))];

    /// <summary>The layer an id draws.</summary>
    public static byte LayerOf(byte id) => id == NoMaterial ? id : (byte)(id & ~Other);

    /// <summary>
    /// The first index an id stands for, or the layer's own where nothing else names the layer.
    /// </summary>
    public static byte IndexOf(byte id)
    {
        int index = Array.IndexOf(IndexToId, id);
        if (index >= 0) return (byte)index;
        return LayerOf(id) is var layer && layer <= MaxLayer ? LayerToIndex[layer] : NoMaterial;
    }

    /// <summary>
    /// The first index naming each layer. Where several do, the later ones are the game's own
    /// spares: its material table calls 31 and 76 unused and 29 and 30 not to be overwritten,
    /// so writing a layer back has to land on the first.
    /// </summary>
    private static byte[] BuildLayerToIndex()
    {
        byte[] map = new byte[MaxLayer + 1];
        for (int i = IndexToLayer.Length - 1; i >= 0; i--) map[IndexToLayer[i]] = (byte)i;
        return map;
    }
}
