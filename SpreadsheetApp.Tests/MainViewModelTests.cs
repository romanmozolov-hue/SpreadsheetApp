using System.Numerics;
using SpreadsheetApp.ViewModels;

namespace SpreadsheetApp.Tests;

public class MainViewModelTests
{
    [Fact]
    public void SetCellRaw_RecalculatesAndSetsDirty()
    {
        var vm = new MainViewModel();
        Assert.False(vm.IsDirty);

        vm.SetCellRaw("A1", "7");
        vm.SetCellRaw("A2", "=A1 ^ 2");

        Assert.True(vm.IsDirty);
        Assert.Equal(new BigInteger(49), vm.Sheet.Cells["A2"].Value);
    }

    [Fact]
    public void ToJsonAndLoadJson_RestoresGridAndFormulas()
    {
        var vm = new MainViewModel();
        vm.AddRow();
        vm.AddColumn();
        vm.SetCellRaw("A1", "12");
        vm.SetCellRaw("B2", "=A1 * 2");

        string json = vm.ToJson();

        var restored = new MainViewModel();
        restored.LoadJson(json, "saved.json");

        Assert.Equal(7, restored.Sheet.RowCount);
        Assert.Equal(7, restored.Sheet.ColCount);
        Assert.Equal("saved.json", restored.CurrentName);
        Assert.False(restored.IsDirty);
        Assert.Equal("=A1 * 2", restored.Sheet.Cells["B2"].Raw);
        Assert.Equal(new BigInteger(24), restored.Sheet.Cells["B2"].Value);
    }

    [Theory]
    [InlineData("report", "report.json")]
    [InlineData("my_table.JSON", "my_table.JSON")]
    [InlineData("bad<>name|?.txt", "badname.txt.json")]
    [InlineData("   ", "table.json")]
    public void NormalizeName_CleansInvalidCharacters(string input, string expected)
    {
        Assert.Equal(expected, MainViewModel.NormalizeName(input));
    }
}