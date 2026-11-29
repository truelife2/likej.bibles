using System.Globalization;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class HebrewCalendarMathTests
{
    /// <summary>.NET 的 HebrewCalendar（5343–5999）拿來當對照組，不比對它就不算驗證過。</summary>
    static readonly HebrewCalendar Oracle = new();

    static DateTime At(DateOnly date) => date.ToDateTime(TimeOnly.MinValue);

    [Fact]
    public void Every_year_in_the_framework_range_matches()
    {
        // .NET 的下限是 1583-01-01，希伯來 5343 年還沒過完，所以從 5344 起對照。
        for (var year = 5344; year <= 5999; year++)
        {
            Assert.Equal(DateOnly.FromDateTime(Oracle.ToDateTime(year, 1, 1, 0, 0, 0, 0)),
                HebrewCalendarMath.RoshHashanah(year));
            Assert.Equal(Oracle.GetDaysInYear(year), HebrewCalendarMath.DaysInYear(year));
            Assert.Equal(Oracle.IsLeapYear(year), HebrewCalendarMath.IsLeapYear(year));
            Assert.Equal(Oracle.GetMonthsInYear(year), HebrewCalendarMath.MonthsInYear(year));

            for (var month = 1; month <= HebrewCalendarMath.MonthsInYear(year); month++)
            {
                Assert.Equal(Oracle.GetDaysInMonth(year, month), HebrewCalendarMath.DaysInMonth(year, month));
                Assert.Equal(DateOnly.FromDateTime(Oracle.ToDateTime(year, month, 1, 0, 0, 0, 0)),
                    HebrewCalendarMath.ToDate(year, month, 1));
            }
        }
    }

    [Fact]
    public void Every_day_over_a_century_round_trips_and_matches_the_framework()
    {
        for (var date = new DateOnly(1948, 1, 1); date < new DateOnly(2048, 1, 1); date = date.AddDays(1))
        {
            var hebrew = HebrewCalendarMath.FromDate(date);
            var moment = At(date);

            Assert.Equal(date, hebrew.ToDate());
            Assert.Equal(Oracle.GetYear(moment), hebrew.Year);
            Assert.Equal(Oracle.GetMonth(moment), hebrew.Month);
            Assert.Equal(Oracle.GetDayOfMonth(moment), hebrew.Day);
        }
    }

    [Fact]
    public void Year_lengths_stay_within_the_six_legal_values()
    {
        for (var year = 1; year <= 15000; year++)
        {
            var length = HebrewCalendarMath.DaysInYear(year);

            Assert.Contains(length, new[] { 353, 354, 355, 383, 384, 385 });
            Assert.Equal(HebrewCalendarMath.IsLeapYear(year), length > 360);
        }
    }

    [Fact]
    public void Rosh_hashanah_never_falls_on_sunday_wednesday_or_friday()
    {
        for (var year = 3762; year <= HebrewCalendarMath.LastDateOnlyYear; year++)
        {
            var day = HebrewCalendarMath.RoshHashanah(year).DayOfWeek;

            Assert.False(day is DayOfWeek.Sunday or DayOfWeek.Wednesday or DayOfWeek.Friday, $"{year}: {day}");
        }
    }

    [Fact]
    public void Months_add_up_to_the_year_length()
    {
        for (var year = 3762; year <= 3900; year++)
        {
            var total = 0;
            for (var month = 1; month <= HebrewCalendarMath.MonthsInYear(year); month++)
                total += HebrewCalendarMath.DaysInMonth(year, month);

            Assert.Equal(HebrewCalendarMath.DaysInYear(year), total);
        }
    }

    [Theory]
    [InlineData(5789, 2028, 9, 21)]
    [InlineData(5782, 2021, 9, 7)]
    [InlineData(5775, 2014, 9, 25)]
    [InlineData(5768, 2007, 9, 13)]
    [InlineData(5761, 2000, 9, 30)]
    public void Rosh_hashanah_matches_published_dates(int year, int y, int m, int d)
    {
        Assert.Equal(new DateOnly(y, m, d), HebrewCalendarMath.RoshHashanah(year));
    }

    [Theory]
    [InlineData(5784)]
    [InlineData(5787)]
    [InlineData(5790)]
    [InlineData(5793)]
    [InlineData(5801)]
    public void Leap_years_follow_the_metonic_cycle(int year)
    {
        Assert.True(HebrewCalendarMath.IsLeapYear(year));
        Assert.Equal(13, HebrewCalendarMath.MonthsInYear(year));
    }

    [Fact]
    public void Rejects_impossible_dates()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.ToDate(5789, 13, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.ToDate(5789, 0, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.ToDate(5789, 1, 31));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.ToDate(0, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.ToDate(-1, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.ToDate(HebrewCalendarMath.LastDateOnlyYear + 2, 1, 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.ToDate(HebrewCalendarMath.LastDateOnlyYear + 1, 13, 29));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.RoshHashanah(1));
    }

    [Fact]
    public void Boundary_years_convert_only_the_days_that_fit()
    {
        // 3761 年跨到西元前，13760 年跨過 9999 年；只有落在 DateOnly 範圍內的日期能換算。
        Assert.Equal(DateOnly.MinValue, HebrewCalendarMath.FromDate(DateOnly.MinValue).ToDate());
        Assert.Equal(DateOnly.MaxValue, HebrewCalendarMath.FromDate(DateOnly.MaxValue).ToDate());
        Assert.Equal(3761, HebrewCalendarMath.FromDate(DateOnly.MinValue).Year);
        Assert.Equal(13760, HebrewCalendarMath.FromDate(DateOnly.MaxValue).Year);
    }

    [Fact]
    public void Supports_years_far_beyond_the_framework_calendar()
    {
        // .NET 的 HebrewCalendar 只到 5999；我們自己算的要能接到 DateOnly 的兩端。
        Assert.Equal(3762, HebrewCalendarMath.FirstDateOnlyYear);
        Assert.Equal(13759, HebrewCalendarMath.LastDateOnlyYear);
        Assert.Equal(HebrewCalendarMath.LastDateOnlyYear + 1, HebrewCalendarMath.FromDate(DateOnly.MaxValue).Year);

        var ancient = HebrewCalendarMath.RoshHashanah(4000);
        Assert.Equal(4000, HebrewCalendarMath.YearOf(ancient));
        Assert.Equal(4000, HebrewCalendarMath.FromDate(ancient).Year);
    }

    [Fact]
    public void Year_of_a_gregorian_date_also_works_before_the_common_era()
    {
        // 跳轉「西元2028」用 12 月 31 日定位：一定在當年猶太新年之後。
        Assert.Equal(5789, HebrewCalendarMath.YearOf(new GregorianDate(2028, 12, 31)));
        Assert.Equal(5787, HebrewCalendarMath.YearOf(new GregorianDate(2026, 12, 31)));
        Assert.Equal(1, HebrewCalendarMath.YearOf(new GregorianDate(-3760, 12, 31)));
        Assert.Equal(3762, HebrewCalendarMath.YearOf(new GregorianDate(1, 12, 31)));
    }

    [Fact]
    public void Six_thousand_year_table_covers_the_year_boundaries()
    {
        // 希伯來 1 年 1 月 1 日 = 西元前 3761 年 9 月 7 日（proleptic Gregorian）。
        Assert.Equal(new GregorianDate(-3760, 9, 7), HebrewCalendarMath.StartOfYear(1));        Assert.Equal(new GregorianDate(1, 9, 6), HebrewCalendarMath.StartOfYear(3762));
        Assert.Equal(new GregorianDate(2028, 9, 21), HebrewCalendarMath.StartOfYear(5789));
        Assert.Equal(new GregorianDate(2029, 9, 9), HebrewCalendarMath.EndOfYear(5789));

        // 年界與 DateOnly 版本一致。
        Assert.Equal(HebrewCalendarMath.RoshHashanah(5789), HebrewCalendarMath.StartOfYear(5789).ToDateOnly());

        // 6000 年還在表內，6001 就超出。
        Assert.True(HebrewCalendarMath.StartOfYear(6000).Year > 2000);
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.StartOfYear(6001));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewCalendarMath.StartOfYear(0));
    }
}
