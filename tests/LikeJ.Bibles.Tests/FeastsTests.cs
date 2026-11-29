using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class FeastsTests
{
    static FeastOccurrence Get(int year, string name) =>
        Feasts.ForYear(year).Single(feast => feast.Name == name);

    [Fact]
    public void Fall_feasts_of_5787_match_the_published_dates()
    {
        Assert.Equal(new GregorianDate(2026, 9, 12), Get(5787, "吹角節").StartsOn);
        Assert.Equal(new GregorianDate(2026, 9, 21), Get(5787, "贖罪日").StartsOn);

        var sukkot = Get(5787, "住棚節");
        Assert.Equal(new GregorianDate(2026, 9, 26), sukkot.StartsOn);
        Assert.Equal(new GregorianDate(2026, 10, 2), sukkot.EndsOn);
        Assert.Equal(7, sukkot.LengthInDays);

        Assert.Equal(new GregorianDate(2026, 10, 3), Get(5787, "第八日嚴肅會").StartsOn);
        Assert.Equal(new GregorianDate(2026, 10, 4), Get(5787, "歡慶律法").StartsOn);
    }

    [Fact]
    public void Spring_feasts_land_on_the_right_hebrew_days()
    {
        // 5787 是閏年：尼散月是第 8 個月。
        Assert.Equal(HebrewCalendarMath.ToGregorianDate(5787, 8, 14), Get(5787, "逾越節").StartsOn);
        Assert.Equal(HebrewCalendarMath.ToGregorianDate(5787, 8, 15), Get(5787, "無酵節").StartsOn);
        Assert.Equal(HebrewCalendarMath.ToGregorianDate(5787, 10, 6), Get(5787, "五旬節").StartsOn);
    }

    [Fact]
    public void Purim_moves_to_adar_ii_in_a_leap_year()
    {
        Assert.True(HebrewCalendarMath.IsLeapYear(5787));
        Assert.Equal(HebrewCalendarMath.ToGregorianDate(5787, 7, 14), Get(5787, "普珥節").StartsOn);

        Assert.False(HebrewCalendarMath.IsLeapYear(5789));
        Assert.Equal(HebrewCalendarMath.ToGregorianDate(5789, 6, 14), Get(5789, "普珥節").StartsOn);
    }

    [Fact]
    public void Hanukkah_spans_eight_days_and_can_cross_into_tevet()
    {
        var hanukkah = Get(5787, "光明節");

        Assert.Equal(HebrewCalendarMath.ToGregorianDate(5787, 3, 25), hanukkah.StartsOn);
        Assert.Equal(hanukkah.StartsOn.AddDays(7), hanukkah.EndsOn);
        Assert.Equal(8, hanukkah.LengthInDays);
    }

    [Fact]
    public void Year_lists_every_feast_sorted_by_date()
    {
        var feasts = Feasts.ForYear(5789);

        Assert.Equal(11, feasts.Count);
        Assert.Equal(feasts.OrderBy(feast => feast.StartsOn.DayNumber).ToArray(), feasts.ToArray());
        Assert.All(feasts, feast => Assert.True(feast.EndsOn.DayNumber >= feast.StartsOn.DayNumber));
    }

    [Theory]
    [InlineData(HebrewMonth.Tishrei, 1, 1)]
    [InlineData(HebrewMonth.Nisan, 5789, 7)]
    [InlineData(HebrewMonth.Nisan, 5787, 8)]
    [InlineData(HebrewMonth.AdarII, 5789, 6)]
    [InlineData(HebrewMonth.AdarII, 5787, 7)]
    [InlineData(HebrewMonth.Elul, 5789, 12)]
    [InlineData(HebrewMonth.Elul, 5787, 13)]
    public void Month_names_resolve_against_leap_years(HebrewMonth month, int year, int expected)
    {
        Assert.Equal(expected, HebrewMonths.NumberOf(month, year));
    }
}

