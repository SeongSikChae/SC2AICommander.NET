using SC2AICommander.Core;
using SC2APIProtocol;

namespace SC2AICommander.Observations;

/// <summary>
/// Unpacks SC2 grid images. Row 0 is y = 0 and x grows first. The image has been checked to hold all its cells.
/// </summary>
internal static class GridReader
{
    // A 1 bit image has the highest bit of each byte first.
    public static Grid<bool> ReadBits(ImageData image)
    {
        var data = image.Data.Span;
        var cells = new bool[image.Size.X * image.Size.Y];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = ((data[i >> 3] >> (7 - (i & 7))) & 1) == 1;
        }

        return new Grid<bool>(image.Size.X, image.Size.Y, cells);
    }

    public static Grid<T> ReadBytes<T>(ImageData image, Func<byte, T> convert)
    {
        var data = image.Data.Span;
        var cells = new T[image.Size.X * image.Size.Y];
        for (var i = 0; i < cells.Length; i++)
        {
            cells[i] = convert(data[i]);
        }

        return new Grid<T>(image.Size.X, image.Size.Y, cells);
    }
}
