using System.IO.Compression;
using SC2AICommander.Core;

namespace SC2AICommander.Replay.Tests.TestData;

/// <summary>Writes a PNG of the grids with start locations and resources drawn over them (D01_05).</summary>
internal static class MapImage
{
    public const int CellPixels = 4;

    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly uint[] CrcTable = BuildCrcTable();

    public static void Write(string path, MapData map)
    {
        var width = map.Width * CellPixels;
        var height = map.Height * CellPixels;
        var rgb = new byte[width * height * 3];

        for (var y = 0; y < map.Height; y++)
        {
            for (var x = 0; x < map.Width; x++)
            {
                FillRect(rgb, width, height, x * CellPixels, (map.Height - 1 - y) * CellPixels, CellPixels, CellColor(map, x, y));
            }
        }

        foreach (var obj in map.Objects.Where(o => o.Kind != MapObjectKind.Other))
        {
            var color = obj.Kind == MapObjectKind.Mineral ? (R: 40, G: 90, B: 255) : (R: 255, G: 230, B: 0);
            var size = obj.Kind == MapObjectKind.Mineral ? CellPixels : CellPixels * 3;
            Marker(rgb, width, height, map, obj.Position, size, color);
        }

        foreach (var start in map.StartLocations)
        {
            Marker(rgb, width, height, map, start, CellPixels * 3, (R: 255, G: 0, B: 0));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllBytes(path, EncodePng(rgb, width, height));
    }

    private static (int R, int G, int B) CellColor(MapData map, int x, int y)
    {
        if (!map.Pathing[x, y])
        {
            return (0, 0, 0);
        }

        var gray = (int)Math.Clamp(60 + (map.TerrainHeight[x, y] + 16) / 32 * 180, 0, 255);
        return map.Placement[x, y] ? (gray / 2, Math.Min(255, gray / 2 + 90), gray / 2) : (gray, gray, gray);
    }

    private static void Marker(byte[] rgb, int width, int height, MapData map, MapPoint point, int size, (int R, int G, int B) color)
    {
        var cx = (int)Math.Round(point.X * CellPixels);
        var cy = (int)Math.Round((map.Height - point.Y) * CellPixels);
        FillRect(rgb, width, height, cx - size / 2, cy - size / 2, size, color);
    }

    private static void FillRect(byte[] rgb, int width, int height, int left, int top, int size, (int R, int G, int B) color)
    {
        for (var y = Math.Max(top, 0); y < Math.Min(top + size, height); y++)
        {
            for (var x = Math.Max(left, 0); x < Math.Min(left + size, width); x++)
            {
                var i = (y * width + x) * 3;
                rgb[i] = (byte)color.R;
                rgb[i + 1] = (byte)color.G;
                rgb[i + 2] = (byte)color.B;
            }
        }
    }

    private static byte[] EncodePng(byte[] rgb, int width, int height)
    {
        using var output = new MemoryStream();
        output.Write(Signature);

        var header = new byte[13];
        WriteBigEndian(header, 0, (uint)width);
        WriteBigEndian(header, 4, (uint)height);
        header[8] = 8; // bit depth
        header[9] = 2; // RGB
        WriteChunk(output, "IHDR", header);

        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
        {
            var row = new byte[1 + width * 3]; // filter type 0
            for (var y = 0; y < height; y++)
            {
                Buffer.BlockCopy(rgb, y * width * 3, row, 1, width * 3);
                zlib.Write(row);
            }
        }

        WriteChunk(output, "IDAT", raw.ToArray());
        WriteChunk(output, "IEND", []);
        return output.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        var length = new byte[4];
        WriteBigEndian(length, 0, (uint)data.Length);
        output.Write(length);

        var body = new byte[4 + data.Length];
        System.Text.Encoding.ASCII.GetBytes(type, body);
        data.CopyTo(body, 4);
        output.Write(body);

        var crc = new byte[4];
        WriteBigEndian(crc, 0, Crc32(body));
        output.Write(crc);
    }

    private static void WriteBigEndian(byte[] buffer, int offset, uint value)
    {
        buffer[offset] = (byte)(value >> 24);
        buffer[offset + 1] = (byte)(value >> 16);
        buffer[offset + 2] = (byte)(value >> 8);
        buffer[offset + 3] = (byte)value;
    }

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++)
            {
                c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            }

            table[n] = c;
        }

        return table;
    }

    private static uint Crc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc = CrcTable[(crc ^ b) & 0xFF] ^ (crc >> 8);
        }

        return crc ^ 0xFFFFFFFFu;
    }
}
