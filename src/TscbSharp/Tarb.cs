using System.Buffers.Binary;
using ZstdSharp;

namespace TscbSharp;

/// <summary>
/// The container around a tile's pixels in Ocarina of Time: a small file header, then a payload
/// that may be zstd-compressed holding the tile's description and up to three blocks of data.
/// </summary>
public sealed class Tarb
{
    private const int InfoSize = 0x34;
    private const int RearrangedBit = 0x80;

    private readonly byte[] _header;
    private readonly byte[] _info;

    private Tarb(byte[] header, byte[] info)
    {
        _header = header;
        _info = info;
    }

    public int Grid => _info[0] << 8 | _info[1];
    public int Margin => _info[2];
    public int ArrayCount => _info[3];

    public bool Compressed { get; private set; }

    /// <summary>Whether <see cref="Data"/> is in the layer's rearranged form rather than plain pixels.</summary>
    public bool Rearranged { get; private set; }

    public byte[] Data { get; private set; } = [];

    /// <summary>What the layer derives from its pixels, such as height bounds. The game rebuilds it when absent.</summary>
    public byte[] Aux { get; private set; } = [];

    /// <summary>The pixels already swizzled for the GPU. The game uploads from <see cref="Data"/> when absent.</summary>
    public byte[] Tiled { get; private set; } = [];

    public static bool Is(ReadOnlySpan<byte> file) =>
        file.Length >= 4 && file[0] == 'T' && file[1] == 'A' && file[2] == 'R' && file[3] == 'B';

    public static Tarb Read(byte[] file)
    {
        if (!Is(file) || file.Length < 0x14) throw new InvalidDataException("Not a TARB file.");

        int headerSize = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(0x0A));
        int compressedSize = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(0x10));
        if (headerSize < 0x14 || headerSize > file.Length) throw new InvalidDataException("Bad TARB header size.");

        byte[] payload;
        if (compressedSize != 0)
        {
            using Decompressor dec = new();
            payload = dec.Unwrap(file.AsSpan(headerSize, compressedSize)).ToArray();
        }
        else
        {
            payload = file[headerSize..];
        }
        if (payload.Length < InfoSize) throw new InvalidDataException("TARB payload too small.");

        return new Tarb(file[..headerSize], payload[..InfoSize])
        {
            Compressed = compressedSize != 0,
            Rearranged = (payload[8] & RearrangedBit) != 0,
            Data = Block(payload, 0x1C),
            Aux = Block(payload, 0x24),
            Tiled = Block(payload, 0x2C),
        };
    }

    /// <summary>
    /// This tile's pixels, decoded as the game does: the normal map's codec or the basis one
    /// where <see cref="Rearranged"/> is set and the format has such a form, the bytes as they
    /// are otherwise.
    /// </summary>
    public byte[] Pixels(TerrainImageInfo layer) => Pixels(layer.Channels, layer.BytesPerTexel, layer.IsNormalMap);

    public byte[] Pixels(int channels, int bytesPerTexel, bool normalMap = false)
    {
        if (!Rearranged) return (byte[])Data.Clone();

        byte[] pixels = new byte[Data.Length];
        if (normalMap)
        {
            TeraCodec.DecodeNormals(Data, pixels);
            return pixels;
        }

        return TeraCodec.DecodeBasis(Data, pixels, Grid, channels, bytesPerTexel, ArrayCount)
            ? pixels
            : (byte[])Data.Clone();
    }

    public void SetPixels(TerrainImageInfo layer, ReadOnlySpan<byte> pixels) =>
        SetPixels(pixels, layer.Channels, layer.BytesPerTexel, layer.IsNormalMap);

    /// <summary>
    /// Replaces the pixels, stored in the form the tile already uses. The aux and tiled blocks
    /// describe the old pixels, so they go; the game rebuilds both from the new ones.
    /// </summary>
    public void SetPixels(ReadOnlySpan<byte> pixels, int channels, int bytesPerTexel, bool normalMap = false)
    {
        byte[] data = new byte[pixels.Length];
        if (!Rearranged)
            pixels.CopyTo(data);
        else if (normalMap)
            TeraCodec.EncodeNormals(pixels, data);
        else if (!TeraCodec.EncodeBasis(pixels, data, Grid, channels, bytesPerTexel, ArrayCount))
            pixels.CopyTo(data);

        Data = data;
        Aux = [];
        Tiled = [];
    }

    public byte[] Write(int level = 6)
    {
        byte[] payload = new byte[InfoSize + Data.Length + Aux.Length + Tiled.Length];
        _info.CopyTo(payload, 0);
        payload[8] = (byte)(Rearranged ? payload[8] | RearrangedBit : payload[8] & ~RearrangedBit);

        int at = InfoSize;
        at = PutBlock(payload, 0x1C, at, Data);
        at = PutBlock(payload, 0x24, at, Aux);
        PutBlock(payload, 0x2C, at, Tiled);

        byte[] stored = payload;
        if (Compressed)
        {
            using Compressor c = new(level);
            stored = c.Wrap(payload).ToArray();
        }

        byte[] file = new byte[_header.Length + stored.Length];
        _header.CopyTo(file, 0);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x0C), payload.Length);
        BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(0x10), Compressed ? stored.Length : 0);
        stored.CopyTo(file, _header.Length);
        return file;
    }

    // A block is a pair of fields: where it starts, relative to that field, and how long it is.
    private static byte[] Block(byte[] payload, int field)
    {
        int offset = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(field));
        int size = BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(field + 4));
        if (offset == 0 || size == 0) return [];

        int start = field + offset;
        if (start < 0 || size < 0 || start + size > payload.Length) throw new InvalidDataException("Bad TARB block.");
        return payload[start..(start + size)];
    }

    private static int PutBlock(byte[] payload, int field, int at, byte[] block)
    {
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(field), block.Length == 0 ? 0 : at - field);
        BinaryPrimitives.WriteInt32LittleEndian(payload.AsSpan(field + 4), block.Length);
        block.CopyTo(payload, at);
        return at + block.Length;
    }
}
