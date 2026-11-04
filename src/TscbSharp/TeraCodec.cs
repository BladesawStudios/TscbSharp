namespace TscbSharp;

/// <summary>
/// The rearranged forms tile pixels are stored in, as Ocarina of Time reads and writes them.
/// </summary>
public static class TeraCodec
{
    /// <returns>False where the format has no rearranged form and the bytes are stored as they are.</returns>
    public static bool DecodeBasis(
        ReadOnlySpan<byte> src, Span<byte> dst, int grid, int channels, int bytesPerTexel, int slices = 1)
    {
        if (!Check(src.Length, dst.Length, grid, channels, bytesPerTexel, slices, out int bytesPerChannel)) return false;

        int plane = grid * grid, half = plane / 2, bias = Bias(bytesPerChannel);

        for (int s = 0; s < slices; s++)
        {
            int slice = s * plane * bytesPerTexel;
            for (int c = 0; c < channels; c++)
            {
                ReadOnlySpan<byte> planes = src[(slice + c * plane * bytesPerChannel)..];
                for (int y = 0; y < grid; y++)
                {
                    uint acc = 0;
                    for (int x = 0; x < grid; x += 2)
                    {
                        int i = y * grid + x;
                        byte lo = planes[i >> 1], hi = planes[half + (i >> 1)];

                        uint even = (uint)((hi & 0xF0) | (lo >> 4));
                        uint odd = (uint)(((hi & 0x0F) << 4) | (lo & 0x0F));
                        for (int k = 1; k < bytesPerChannel; k++)
                        {
                            even |= (uint)planes[k * plane + i] << (k * 8);
                            odd |= (uint)planes[k * plane + i + 1] << (k * 8);
                        }

                        acc += even - (uint)bias;
                        Put(dst, slice + (i * channels + c) * bytesPerChannel, bytesPerChannel, acc);
                        acc += odd - (uint)bias;
                        Put(dst, slice + ((i + 1) * channels + c) * bytesPerChannel, bytesPerChannel, acc);
                    }
                }
            }
        }
        return true;
    }

    /// <returns>False where the format has no rearranged form and the bytes are stored as they are.</returns>
    public static bool EncodeBasis(
        ReadOnlySpan<byte> src, Span<byte> dst, int grid, int channels, int bytesPerTexel, int slices = 1)
    {
        if (!Check(dst.Length, src.Length, grid, channels, bytesPerTexel, slices, out int bytesPerChannel)) return false;

        int plane = grid * grid, half = plane / 2, bias = Bias(bytesPerChannel);

        for (int s = 0; s < slices; s++)
        {
            int slice = s * plane * bytesPerTexel;
            for (int c = 0; c < channels; c++)
            {
                Span<byte> planes = dst[(slice + c * plane * bytesPerChannel)..];
                for (int y = 0; y < grid; y++)
                {
                    uint prev = 0;
                    for (int x = 0; x < grid; x += 2)
                    {
                        int i = y * grid + x;
                        uint v0 = Get(src, slice + (i * channels + c) * bytesPerChannel, bytesPerChannel);
                        uint v1 = Get(src, slice + ((i + 1) * channels + c) * bytesPerChannel, bytesPerChannel);

                        uint even = v0 - prev + (uint)bias;
                        uint odd = v1 - v0 + (uint)bias;
                        prev = v1;

                        planes[i >> 1] = (byte)(((even & 0x0F) << 4) | (odd & 0x0F));
                        planes[half + (i >> 1)] = (byte)((even & 0xF0) | ((odd & 0xF0) >> 4));
                        for (int k = 1; k < bytesPerChannel; k++)
                        {
                            planes[k * plane + i] = (byte)(even >> (k * 8));
                            planes[k * plane + i + 1] = (byte)(odd >> (k * 8));
                        }
                    }
                }
            }
        }
        return true;
    }

    /// <summary>
    /// Two-channel normals, four quarter planes of nibbles: X low, Y low, X high, Y high. Unlike
    /// the basis form the running value carries across the whole tile, not reset by row.
    /// </summary>
    public static void DecodeNormals(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        if (dst.Length < src.Length) throw new ArgumentException("Destination too small.", nameof(dst));

        int q = src.Length >> 2;
        byte nx = 0, ny = 0;

        for (int i = 0; i < q; i++)
        {
            byte xLo = src[i], yLo = src[q + i], xHi = src[q * 2 + i], yHi = src[q * 3 + i];

            nx = (byte)(nx + (xHi & 0xF0) + (xLo >> 4) - 8);
            ny = (byte)(ny + (yHi & 0xF0) + (yLo >> 4) - 8);
            dst[i * 4] = nx;
            dst[i * 4 + 1] = ny;

            nx = (byte)(nx + ((xHi & 0x0F) << 4) + (xLo & 0x0F) - 8);
            ny = (byte)(ny + ((yHi & 0x0F) << 4) + (yLo & 0x0F) - 8);
            dst[i * 4 + 2] = nx;
            dst[i * 4 + 3] = ny;
        }
    }

    public static void EncodeNormals(ReadOnlySpan<byte> src, Span<byte> dst)
    {
        if (dst.Length < src.Length) throw new ArgumentException("Destination too small.", nameof(dst));

        int q = src.Length >> 2;
        byte px = 0, py = 0;

        for (int i = 0; i < q; i++)
        {
            byte x0 = src[i * 4], y0 = src[i * 4 + 1], x1 = src[i * 4 + 2], y1 = src[i * 4 + 3];

            byte dx0 = (byte)(x0 - px + 8), dy0 = (byte)(y0 - py + 8);
            byte dx1 = (byte)(x1 - x0 + 8), dy1 = (byte)(y1 - y0 + 8);
            px = x1;
            py = y1;

            dst[i] = (byte)((dx0 << 4) | (dx1 & 0x0F));
            dst[q + i] = (byte)((dy0 << 4) | (dy1 & 0x0F));
            dst[q * 2 + i] = (byte)((dx0 & 0xF0) | (dx1 >> 4));
            dst[q * 3 + i] = (byte)((dy0 & 0xF0) | (dy1 >> 4));
        }
    }

    // A single byte only ever has its two nibbles to bias; anything wider has 7 on the high one too.
    private static int Bias(int bytesPerChannel) => bytesPerChannel == 1 ? 8 : 0x78;

    private static bool Check(
        int packed, int pixels, int grid, int channels, int bytesPerTexel, int slices, out int bytesPerChannel)
    {
        bytesPerChannel = channels > 0 ? bytesPerTexel / channels : 0;
        if (bytesPerChannel is not (1 or 2 or 4)) return false;

        if (grid <= 0 || (grid & 1) != 0) throw new ArgumentException($"Grid side {grid} is not even.", nameof(grid));

        int bytes = grid * grid * bytesPerTexel * slices;
        if (packed < bytes || pixels < bytes)
            throw new ArgumentException($"Buffers of {packed} and {pixels} bytes, for {bytes}.");
        return true;
    }

    private static void Put(Span<byte> into, int at, int size, uint value)
    {
        for (int i = 0; i < size; i++) into[at + i] = (byte)(value >> (i * 8));
    }

    private static uint Get(ReadOnlySpan<byte> from, int at, int size)
    {
        uint value = 0;
        for (int i = 0; i < size; i++) value |= (uint)from[at + i] << (i * 8);
        return value;
    }
}
