using System.Numerics;
using SpreadsheetApp.Models;

namespace SpreadsheetApp.Tests;

public class SpreadsheetTests
{
    [Theory]
    [InlineData(0, "A")]
    [InlineData(25, "Z")]
    [InlineData(26, "AA")]
    [InlineData(27, "AB")]
    public void GetColumnName_ReturnsExpectedLetters(int index, string expected)
    {
        Assert.Equal(expected, Spreadsheet.GetColumnName(index));
    }

    [Fact]
    public void TryParseId_ValidatesCoordinates()
    {
        Assert.True(Spreadsheet.TryParseId("B12", out int row, out int col));
        Assert.Equal(12, row);
        Assert.Equal(1, col);

        Assert.False(Spreadsheet.TryParseId("12B", out _, out _));
        Assert.False(Spreadsheet.TryParseId("A0", out _, out _));
        Assert.False(Spreadsheet.TryParseId("A", out _, out _));
    }

    [Fact]
    public void Recalculate_ChainWithEqualsSign_ComputesAllCells()
    {
        var sheet = new Spreadsheet(5, 5);
        sheet.Cells["A1"].Raw = "10";
        sheet.Cells["B1"].Raw = "=A1 * 3";
        sheet.Cells["C1"].Raw = "  = B1 + 5";

        sheet.Recalculate();

        Assert.False(sheet.Cells["C1"].HasError);
        Assert.Equal(new BigInteger(35), sheet.Cells["C1"].Value);
        Assert.Equal("35", sheet.Cells["C1"].Display);
    }

    [Fact]
    public void Recalculate_CyclicDependency_MarksCellsWithError()
    {
        var sheet = new Spreadsheet(3, 3);
        sheet.Cells["A1"].Raw = "=B1 + 1";
        sheet.Cells["B1"].Raw = "=A1 + 1";

        sheet.Recalculate();

        Assert.True(sheet.Cells["A1"].HasError);
        Assert.True(sheet.Cells["B1"].HasError);
        Assert.Equal("#\u041f\u041e\u041c\u0418\u041b\u041a\u0410", sheet.Cells["A1"].Display);
    }

    [Fact]
    public void Recalculate_NonExistentCellReference_SetsError()
    {
        var sheet = new Spreadsheet(3, 3);
        sheet.Cells["A1"].Raw = "=Z99 + 1";

        sheet.Recalculate();

        Assert.True(sheet.Cells["A1"].HasError);
    }

    [Fact]
    public void Resize_EnforcesLimitsAndRemovesOutOfBoundsCells()
    {
        var sheet = new Spreadsheet(4, 4);
        sheet.Cells["A1"].Raw = "99";

        sheet.Resize(150, 50);
        Assert.Equal(Spreadsheet.MaxRows, sheet.RowCount);
        Assert.Equal(Spreadsheet.MaxCols, sheet.ColCount);
        Assert.Equal("99", sheet.Cells["A1"].Raw);

        sheet.Resize(2, 2);
        Assert.Equal(2, sheet.RowCount);
        Assert.Equal(2, sheet.ColCount);
        Assert.False(sheet.Cells.ContainsKey("D4"));
    }
}