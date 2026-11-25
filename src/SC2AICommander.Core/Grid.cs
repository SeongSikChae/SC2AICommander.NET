namespace SC2AICommander.Core;

/// <summary>
/// An immutable rectangular grid of cells. Cell (x, y) is counted from the left and from the bottom,
/// the same direction as SC2 world coordinates.
/// </summary>
public sealed class Grid<T>
{
    private readonly T[] _cells;

    /// <summary>Creates a grid from row major cells (<c>cells[y * width + x]</c>, y = 0 is the bottom row).</summary>
    public Grid(int width, int height, T[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        if (width <= 0)
        {
            throw new ArgumentException("Width must be greater than zero.", nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentException("Height must be greater than zero.", nameof(height));
        }

        if ((long)width * height != cells.Length)
        {
            throw new ArgumentException("Cell count must equal width times height.", nameof(cells));
        }

        Width = width;
        Height = height;
        _cells = (T[])cells.Clone();
    }

    public int Width { get; }

    public int Height { get; }

    public T this[int x, int y]
    {
        get
        {
            if ((uint)x >= (uint)Width)
            {
                throw new ArgumentOutOfRangeException(nameof(x), x, "x is outside the grid.");
            }

            if ((uint)y >= (uint)Height)
            {
                throw new ArgumentOutOfRangeException(nameof(y), y, "y is outside the grid.");
            }

            return _cells[y * Width + x];
        }
    }
}
