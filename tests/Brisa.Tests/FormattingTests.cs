using System.Globalization;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class FormattingTests
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");

    [Theory]
    [InlineData(0L, "0 B")]
    [InlineData(-5L, "0 B")]
    [InlineData(512L, "512 B")]
    [InlineData(1023L, "1023 B")]
    [InlineData(1024L, "1.0 KB")]
    [InlineData(1536L, "1.5 KB")]
    [InlineData(10_189L, "10 KB")]
    [InlineData(10_240L, "10 KB")]
    [InlineData(1_048_064L, "1.0 MB")]
    [InlineData(1_048_576L, "1.0 MB")]
    [InlineData(734_003_200L, "700 MB")]
    [InlineData(1_073_741_824L, "1.0 GB")]
    [InlineData(5_905_580_032L, "5.5 GB")]
    [InlineData(1_999_307_276_288L, "1.8 TB")]
    public void Sizes_use_the_largest_readable_unit(long bytes, string expected) =>
        Assert.Equal(expected, ByteFormat.Size(bytes));

    [Theory]
    [InlineData(0d, "0 B/s")]
    [InlineData(double.NaN, "0 B/s")]
    [InlineData(-1d, "0 B/s")]
    [InlineData(1023.6d, "1.0 KB/s")]
    [InlineData(87_040d, "85 KB/s")]
    [InlineData(1_258_291.2d, "1.2 MB/s")]
    public void Rates_append_per_second(double bytesPerSecond, string expected) =>
        Assert.Equal(expected, ByteFormat.Rate(bytesPerSecond));

    [Fact]
    public void Sizes_use_the_given_culture_for_the_decimal_separator() =>
        Assert.Equal("1,5 GB", ByteFormat.Size(1_610_612_736L, Spanish));

    [Theory]
    [InlineData(9, 5, 0, false, false, "09:05")]
    [InlineData(21, 45, 30, false, true, "21:45:30")]
    [InlineData(9, 5, 0, true, false, "9:05 AM")]
    [InlineData(0, 30, 0, true, false, "12:30 AM")]
    [InlineData(12, 0, 0, true, false, "12:00 PM")]
    [InlineData(21, 45, 30, true, true, "9:45:30 PM")]
    public void Clock_text_follows_the_hour_and_seconds_choices(
        int hour,
        int minute,
        int second,
        bool twelveHour,
        bool seconds,
        string expected
    )
    {
        var time = new DateTimeOffset(2026, 11, 28, hour, minute, second, TimeSpan.FromHours(1));
        Assert.Equal(expected, ClockFormat.Time(time, twelveHour, seconds));
    }

    [Fact]
    public void Clock_text_does_not_depend_on_the_thread_culture()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = Spanish;
            var time = new DateTimeOffset(2026, 11, 28, 15, 7, 0, TimeSpan.Zero);
            Assert.Equal("3:07 PM", ClockFormat.Time(time, twelveHour: true, seconds: false));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Theory]
    [InlineData("", 18d, 18d)]
    [InlineData("34%", 18d, 18d)]
    [InlineData("45.3%", 18d, 18d)]
    [InlineData("28", 24d, 24d)]
    [InlineData("100.0%", 18d, 16d)]
    [InlineData("12:45:30", 18d, 16d)]
    [InlineData("12:45:30", 13d, 13d)]
    [InlineData("9:45:30 PM", 18d, 13d)]
    [InlineData("1:02:45:30 PM", 18d, 11d)]
    public void Long_tile_values_shrink_their_font(string text, double size, double expected) =>
        Assert.Equal(expected, TileTextFit.FontSize(text, size));
}
