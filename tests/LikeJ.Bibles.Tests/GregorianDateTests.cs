using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class GregorianDateTests
{
    [Fact]
    public void Day_numbers_agree_with_date_only_for_every_year()
    {
        for (var year = 1; year <= 9999; year++)
        {
            var date = new GregorianDate(year, 1, 1);
            var framework = new DateOnly(year, 1, 1);

            Assert.Equal(framework.DayNumber + 1, date.DayNumber);
            Assert.Equal(date, GregorianDate.FromDateOnly(framework));
            Assert.Equal(framework, date.ToDateOnly());
        }
    }

    [Fact]
    public void Handles_years_before_the_common_era()
    {
        var creation = new GregorianDate(-3760, 9, 7);

        Assert.Equal("西元前 3761", creation.YearDisplay);
        Assert.Equal("西元前 3761 年 9 月 7 日", creation.Display);
        Assert.Equal(new GregorianDate(-3760, 9, 8), creation.AddDays(1));

        // 西元前 1 年 12 月 31 日的隔天就是西元 1 年 1 月 1 日（天文年號 0 → 1）。
        Assert.Equal(new GregorianDate(1, 1, 1), new GregorianDate(0, 12, 31).AddDays(1));
        Assert.Equal(new GregorianDate(1, 1, 1), GregorianDate.FromDayNumber(1));
    }

    [Theory]
    [InlineData(2000, true)]
    [InlineData(1900, false)]
    [InlineData(2024, true)]
    [InlineData(2023, false)]
    [InlineData(0, true)]
    [InlineData(-100, false)]
    [InlineData(-400, true)]
    public void Applies_the_gregorian_leap_rule_to_negative_years(int year, bool leap)
    {
        Assert.Equal(leap, GregorianDate.IsLeapYear(year));
        Assert.Equal(leap ? 29 : 28, GregorianDate.DaysInMonth(year, 2));
    }

    [Fact]
    public void Formats_year_ranges_for_the_table()
    {
        Assert.Equal("2028–2029",
            GregorianDate.FormatYearRange(new GregorianDate(2028, 9, 21), new GregorianDate(2029, 9, 9)));
        Assert.Equal("西元 2028",
            GregorianDate.FormatYearRange(new GregorianDate(2028, 9, 21), new GregorianDate(2028, 10, 1)));
        Assert.Equal("西元前 3761–3760",
            GregorianDate.FormatYearRange(new GregorianDate(-3760, 9, 7), new GregorianDate(-3759, 8, 25)));
        Assert.Equal("西元前 1－西元 1",
            GregorianDate.FormatYearRange(new GregorianDate(0, 9, 1), new GregorianDate(1, 9, 1)));
    }

    [Fact]
    public void Formats_month_and_date_ranges_for_the_cells()
    {
        Assert.Equal("2022/9–2023/9",
            GregorianDate.FormatMonthRange(new GregorianDate(2022, 9, 26), new GregorianDate(2023, 9, 15)));
        Assert.Equal("西元前 3761/9–3760/8",
            GregorianDate.FormatMonthRange(new GregorianDate(-3760, 9, 7), new GregorianDate(-3759, 8, 25)));
        Assert.Equal("西元 2022 年 9 月 26 日 – 西元 2023 年 9 月 15 日",
            GregorianDate.FormatDateRange(new GregorianDate(2022, 9, 26), new GregorianDate(2023, 9, 15)));
    }

    [Fact]
    public void Rejects_values_it_cannot_represent()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new GregorianDate(2024, 2, 30));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GregorianDate(2023, 13, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GregorianDate(GregorianDate.MaxYear + 1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GregorianDate(-1, 1, 1).ToDateOnly());
    }
}
