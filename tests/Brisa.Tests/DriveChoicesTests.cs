using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class DriveChoicesTests
{
    static readonly DriveSummary System = new(@"C:\", "Sistema", 700, 2000);
    static readonly DriveSummary Data = new(@"D:\", " Datos ", 50, 1000);

    [Fact]
    public void MergeKeepsTheReadyDrivesInOrder() =>
        Assert.Equal(
            [@"C:\", @"D:\"],
            DriveChoices.Merge([System, Data], @"C:\").Select(c => c.Root)
        );

    [Fact]
    public void MergeTrimsVolumeLabels() =>
        Assert.Equal("Datos", DriveChoices.Merge([System, Data], @"C:\")[1].Label);

    [Fact]
    public void MergeAppendsAMissingSavedDriveAsUnavailable() =>
        Assert.Equal(
            new DriveChoice(@"Q:\", "", 0, 0, false),
            DriveChoices.Merge([System, Data], @"Q:\")[2]
        );

    [Fact]
    public void MergeMatchesTheSavedDriveIgnoringCase() =>
        Assert.Equal(2, DriveChoices.Merge([System, Data], @"d:\").Count);

    [Fact]
    public void MergeDropsDuplicateRoots() =>
        Assert.Single(DriveChoices.Merge([System, System with { Label = "Otro" }], @"C:\"));

    [Fact]
    public void MergeWithoutReadyDrivesKeepsTheSavedOne() =>
        Assert.False(Assert.Single(DriveChoices.Merge([], @"C:\")).Available);

    [Theory]
    [InlineData(@"C:\", 0)]
    [InlineData(@"d:\", 1)]
    [InlineData(@"E:\", -1)]
    public void IndexOfFindsTheSavedDrive(string saved, int expected) =>
        Assert.Equal(
            expected,
            DriveChoices.IndexOf(DriveChoices.Merge([System, Data], "C:\\"), saved)
        );

    [Fact]
    public void LetterDropsTheTrailingSeparator() =>
        Assert.Equal("C:", DriveChoices.Merge([System], @"C:\")[0].Letter);

    [Theory]
    [InlineData(0, 3, ChoiceMove.Next, 1)]
    [InlineData(2, 3, ChoiceMove.Next, 0)]
    [InlineData(0, 3, ChoiceMove.Previous, 2)]
    [InlineData(2, 3, ChoiceMove.Previous, 1)]
    [InlineData(1, 3, ChoiceMove.First, 0)]
    [InlineData(1, 3, ChoiceMove.Last, 2)]
    [InlineData(-1, 3, ChoiceMove.Next, 1)]
    [InlineData(0, 1, ChoiceMove.Next, 0)]
    [InlineData(0, 0, ChoiceMove.Next, -1)]
    public void ChoiceNavigationWraps(int current, int count, ChoiceMove move, int expected) =>
        Assert.Equal(expected, ChoiceNavigation.Move(current, count, move));
}
