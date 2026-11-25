using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using Biz.Bizadm.MPQ.NET;
using SC2AICommander.Core;

namespace SC2AICommander.Replay;

/// <summary>Reads a map file (<c>.SC2Map</c> or Battle.net <c>.s2ma</c>) into build independent map data.</summary>
public static class MapReader
{
    private const int SupportedVersion = 39;
    private const int HeightHeaderSize = 64;
    private const int PathingHeaderSize = 4;
    private const int PlayableAreaGap = 9;

    /// <summary>Reads the map at <paramref name="path"/>. I/O errors are not wrapped.</summary>
    public static MapData Read(string path)
    {
        var stream = File.OpenRead(path);
        return Read(stream, leaveOpen: false);
    }

    /// <summary>Reads a map from <paramref name="stream"/>, which is closed afterwards unless <paramref name="leaveOpen"/>.</summary>
    public static MapData Read(Stream stream, bool leaveOpen = false)
    {
        MpqArchive archive;
        try
        {
            archive = MpqArchive.Open(stream, MpqOpenMode.Read, leaveOpen, new MpqOpenOptions());
        }
        catch (InvalidDataException ex)
        {
            CloseUnlessLeftOpen(stream, leaveOpen);
            throw new MapLoadException(MapLoadFailure.Corrupted, null, "The map file is not a valid MPQ archive.", ex);
        }
        catch
        {
            CloseUnlessLeftOpen(stream, leaveOpen);
            throw;
        }

        using (archive)
        {
            return ReadArchive(archive);
        }
    }

    private static void CloseUnlessLeftOpen(Stream stream, bool leaveOpen)
    {
        if (!leaveOpen)
        {
            stream.Dispose();
        }
    }

    private static MapData ReadArchive(MpqArchive archive)
    {
        var mapInfo = ReadFile(archive, "MapInfo");
        if (mapInfo.Length < 8)
        {
            throw Corrupted("MapInfo is shorter than 8 bytes.");
        }

        var version = BitConverter.ToInt32(mapInfo, 4);
        if (version != SupportedVersion)
        {
            throw new MapLoadException(
                MapLoadFailure.UnsupportedFormat,
                version,
                $"MapInfo version {version} is not supported.",
                null);
        }

        try
        {
            return ReadVersion39(archive, mapInfo);
        }
        catch (Exception ex) when (ex is ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            throw new MapLoadException(MapLoadFailure.Corrupted, null, "A map file part is shorter than expected.", ex);
        }
    }

    private static MapData ReadVersion39(MpqArchive archive, byte[] mapInfo)
    {
        if (mapInfo.Length < 32)
        {
            throw Corrupted("MapInfo is shorter than 32 bytes.");
        }

        var width = BitConverter.ToInt32(mapInfo, 16);
        var height = BitConverter.ToInt32(mapInfo, 20);
        if (width <= 0 || height <= 0)
        {
            throw Corrupted("The map size is not positive.");
        }

        var playable = ReadPlayableArea(mapInfo, width, height);

        var objects = ReadFile(archive, "Objects");
        var pnp = ReadFile(archive, "CellAttribute_Pnp");
        var sync = ReadFile(archive, "t3SyncHeightMap");

        var cellCount = (long)width * height;
        var vertexWidth = width + 1;
        var vertexCount = (long)vertexWidth * (height + 1);
        if (pnp.Length != PathingHeaderSize + cellCount)
        {
            throw Corrupted("CellAttribute_Pnp length does not match the map size.");
        }

        if (sync.Length < HeightHeaderSize + 4 * vertexCount)
        {
            throw Corrupted("t3SyncHeightMap is shorter than the map size needs.");
        }

        if (BitConverter.ToInt32(sync, 8) != vertexWidth)
        {
            throw Corrupted("t3SyncHeightMap vertex width does not match the map size.");
        }

        uint Sync(int x, int y) => BitConverter.ToUInt32(sync, HeightHeaderSize + (y * vertexWidth + x) * 4);

        var pathing = new bool[width * height];
        var placement = new bool[width * height];
        var terrain = new float[width * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var index = y * width + x;
                var s = Sync(x, y);
                terrain[index] = (float)(s / 33024.0 + 5.944);

                var walkable = playable.Contains(x, y) && pnp[PathingHeaderSize + index] == 0;
                pathing[index] = walkable;
                if (walkable)
                {
                    placement[index] =
                        Math.Abs((long)Sync(x + 1, y) - s) <= 64 &&
                        Math.Abs((long)Sync(x, y + 1) - s) <= 64 &&
                        Math.Abs((long)Sync(x + 1, y + 1) - s) <= 64;
                }
            }
        }

        var (starts, placed) = ReadObjects(objects);
        return new MapData(
            width,
            height,
            playable,
            starts,
            placed,
            new Grid<bool>(width, height, pathing),
            new Grid<bool>(width, height, placement),
            new Grid<float>(width, height, terrain));
    }

    private static MapRect ReadPlayableArea(byte[] mapInfo, int width, int height)
    {
        var count = BitConverter.ToInt32(mapInfo, 28);
        if (count < 0)
        {
            throw Corrupted("MapInfo string count is negative.");
        }

        var offset = 32;
        for (var i = 0; i < count; i++)
        {
            offset = SkipString(mapInfo, offset);
        }

        offset += PlayableAreaGap;
        offset = SkipString(mapInfo, offset);
        offset = SkipString(mapInfo, offset);
        if (offset + 16 > mapInfo.Length)
        {
            throw Corrupted("MapInfo does not hold the playable area.");
        }

        var minX = BitConverter.ToInt32(mapInfo, offset);
        var minY = BitConverter.ToInt32(mapInfo, offset + 4);
        var maxX = BitConverter.ToInt32(mapInfo, offset + 8);
        var maxY = BitConverter.ToInt32(mapInfo, offset + 12);
        if (minX < 0 || minY < 0 || maxX < 0 || maxY < 0)
        {
            throw Corrupted("The playable area has a negative value.");
        }

        // The game rounds the lower left corner up and the upper right corner down to even values (D01_08).
        minX += minX & 1;
        minY += minY & 1;
        maxX -= maxX & 1;
        maxY -= maxY & 1;
        if (minX >= maxX || minY >= maxY || maxX > width || maxY > height)
        {
            throw Corrupted("The playable area is empty or outside the map.");
        }

        return new MapRect(minX, minY, maxX, maxY);
    }

    // Returns the offset after the zero terminated string starting at offset.
    private static int SkipString(byte[] bytes, int offset)
    {
        if (offset < 0 || offset >= bytes.Length)
        {
            throw Corrupted("A MapInfo string is not terminated.");
        }

        var end = Array.IndexOf(bytes, (byte)0, offset);
        if (end < 0)
        {
            throw Corrupted("A MapInfo string is not terminated.");
        }

        return end + 1;
    }

    private static (List<MapPoint> Starts, List<MapObject> Objects) ReadObjects(byte[] objects)
    {
        XDocument document;
        try
        {
            using var stream = new MemoryStream(objects);
            document = XDocument.Load(stream);
        }
        catch (XmlException ex)
        {
            throw new MapLoadException(MapLoadFailure.Corrupted, null, "Objects is not valid XML.", ex);
        }

        var starts = new List<MapPoint>();
        var placed = new List<MapObject>();
        try
        {
            foreach (var element in document.Descendants())
            {
                var name = element.Name.LocalName;
                if (name == "ObjectPoint")
                {
                    if ((string?)element.Attribute("Type") == "StartLoc")
                    {
                        starts.Add(ParsePosition(element));
                    }
                }
                else if (name == "ObjectUnit")
                {
                    var unitType = (string?)element.Attribute("UnitType")
                        ?? throw Corrupted("An ObjectUnit has no UnitType.");
                    var kind = unitType.Contains("MineralField", StringComparison.Ordinal) ? MapObjectKind.Mineral
                        : unitType.Contains("Geyser", StringComparison.Ordinal) ? MapObjectKind.Gas
                        : MapObjectKind.Other;
                    placed.Add(new MapObject(kind, unitType, ParsePosition(element)));
                }
            }
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            throw new MapLoadException(MapLoadFailure.Corrupted, null, "An object position is not a number.", ex);
        }

        return (starts, placed);
    }

    private static MapPoint ParsePosition(XElement element)
    {
        var text = (string?)element.Attribute("Position") ?? throw Corrupted("An object has no Position.");
        var parts = text.Split(',');
        if (parts.Length < 2)
        {
            throw Corrupted("An object Position has fewer than two values.");
        }

        return new MapPoint(
            double.Parse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture),
            double.Parse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture));
    }

    private static byte[] ReadFile(MpqArchive archive, string name)
    {
        try
        {
            using var stream = archive.OpenFile(name);
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return buffer.ToArray();
        }
        catch (FileNotFoundException ex)
        {
            throw new MapLoadException(MapLoadFailure.Corrupted, null, $"The map has no {name} file.", ex);
        }
        catch (InvalidDataException ex)
        {
            // The archive opened, but the stored data of this file could not be decompressed.
            throw new MapLoadException(MapLoadFailure.Corrupted, null, $"The {name} file data is corrupted.", ex);
        }
    }

    private static MapLoadException Corrupted(string message)
        => new(MapLoadFailure.Corrupted, null, message, null);
}
