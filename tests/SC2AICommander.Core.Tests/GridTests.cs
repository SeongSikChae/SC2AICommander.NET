namespace SC2AICommander.Core.Tests;

// Development tests, not used to judge an acceptance criterion.
[TestClass]
public sealed class GridTests
{
    [TestMethod]
    public void CellsAreRowMajorFromBottom()
    {
        var grid = new Grid<int>(3, 2, [0, 1, 2, 3, 4, 5]);

        Assert.AreEqual(3, grid.Width);
        Assert.AreEqual(2, grid.Height);
        Assert.AreEqual(2, grid[2, 0]);
        Assert.AreEqual(3, grid[0, 1]);
        Assert.AreEqual(5, grid[2, 1]);
    }

    [TestMethod]
    public void CellsAreCopied()
    {
        int[] cells = [1, 2];
        var grid = new Grid<int>(2, 1, cells);

        cells[0] = 99;

        Assert.AreEqual(1, grid[0, 0]);
    }

    [TestMethod]
    [DataRow(0, 1, 0)]
    [DataRow(1, 0, 0)]
    [DataRow(-1, 1, 0)]
    [DataRow(2, 2, 3)]
    public void InvalidShapeThrows(int width, int height, int length)
    {
        Assert.Throws<ArgumentException>(() => new Grid<int>(width, height, new int[length]));
    }

    [TestMethod]
    [DataRow(-1, 0)]
    [DataRow(0, -1)]
    [DataRow(3, 0)]
    [DataRow(0, 2)]
    public void OutsideAccessThrows(int x, int y)
    {
        var grid = new Grid<int>(3, 2, new int[6]);

        Assert.Throws<ArgumentOutOfRangeException>(() => _ = grid[x, y]);
    }

    [TestMethod]
    public void MapRectConstraintsAndContains()
    {
        var rect = new MapRect(2, 3, 5, 7);

        Assert.IsTrue(rect.Contains(2, 3));
        Assert.IsTrue(rect.Contains(4, 6));
        Assert.IsFalse(rect.Contains(5, 6));
        Assert.IsFalse(rect.Contains(4, 7));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRect(-1, 0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRect(0, 0, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new MapRect(0, 1, 1, 1));
    }
}
