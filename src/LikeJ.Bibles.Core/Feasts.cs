namespace LikeJ.Bibles.Core;

/// <summary>
/// 希伯來曆的月名。實際月號要看那一年是不是閏年（見 <see cref="HebrewMonths.NumberOf"/>）：
/// 平年 6 = 亞達月、7 = 尼散月；閏年 6 = 亞達月一、7 = 亞達月二，之後每個月順延一號。
/// </summary>
public enum HebrewMonth
{
    Tishrei = 1,
    Cheshvan,
    Kislev,
    Tevet,
    Shevat,
    Adar,
    AdarII,
    Nisan,
    Iyar,
    Sivan,
    Tammuz,
    Av,
    Elul,
}

public static class HebrewMonths
{
    /// <summary>月名換成該年的月號；平年沒有亞達月二，遇到就當成亞達月。</summary>
    public static int NumberOf(HebrewMonth month, int year)
    {
        var leap = HebrewCalendarMath.IsLeapYear(year);

        return month switch
        {
            HebrewMonth.Tishrei => 1,
            HebrewMonth.Cheshvan => 2,
            HebrewMonth.Kislev => 3,
            HebrewMonth.Tevet => 4,
            HebrewMonth.Shevat => 5,
            HebrewMonth.Adar => 6,
            HebrewMonth.AdarII => leap ? 7 : 6,
            HebrewMonth.Nisan => leap ? 8 : 7,
            HebrewMonth.Iyar => leap ? 9 : 8,
            HebrewMonth.Sivan => leap ? 10 : 9,
            HebrewMonth.Tammuz => leap ? 11 : 10,
            HebrewMonth.Av => leap ? 12 : 11,
            _ => leap ? 13 : 12, // 以祿月
        };
    }
}

/// <summary>節期的來源：聖經節期，或後來形成的猶太傳統節日。</summary>
public enum FeastCategory
{
    Biblical,
    Rabbinic,
}

/// <summary>一個節期的固定規則（希伯來月日＋天數），每年套用一次。</summary>
public sealed record FeastDefinition(
    string Name,
    HebrewMonth Month,
    int Day,
    int LengthInDays,
    FeastCategory Category,
    string Reference);

/// <summary>某一年某個節期的實際西元起訖日；LengthInDays 可能跨月（例如光明節從基斯流月跨到提別月）。</summary>
public sealed record FeastOccurrence(
    string Name,
    GregorianDate StartsOn,
    GregorianDate EndsOn,
    FeastCategory Category,
    string Reference)
{
    public int LengthInDays => (int)(EndsOn.DayNumber - StartsOn.DayNumber) + 1;

    /// <summary>例如「逾越節 2027/4/21」。</summary>
    public string Display => LengthInDays == 1
        ? $"{Name} {StartsOn.Year}/{StartsOn.Month}/{StartsOn.Day}"
        : $"{Name} {StartsOn.Year}/{StartsOn.Month}/{StartsOn.Day}–{EndsOn.Year}/{EndsOn.Month}/{EndsOn.Day}";
}

/// <summary>
/// 聖經節期（利 23 章）與常見的猶太傳統節日，換算成某一希伯來年的西元日期。
/// 初熟節用拉比傳統的尼散月 16 日（利 23:9–14 的「安息日的次日」另有撒都該／卡拉派的算法，不在此列）。
/// 歡慶律法採地散（Diaspora）的提斯利月 23 日；以色列地與第八日嚴肅會同日。
/// </summary>
public static class Feasts
{
    /// <summary>所有節期規則，依希伯來曆的先後排列。</summary>
    public static IReadOnlyList<FeastDefinition> Definitions { get; } =
    [
        new("逾越節", HebrewMonth.Nisan, 14, 1, FeastCategory.Biblical, "利 23:5"),
        new("無酵節", HebrewMonth.Nisan, 15, 7, FeastCategory.Biblical, "利 23:6–8"),
        new("初熟節", HebrewMonth.Nisan, 16, 1, FeastCategory.Biblical, "利 23:9–14"),
        new("五旬節", HebrewMonth.Sivan, 6, 1, FeastCategory.Biblical, "利 23:15–21"),
        new("吹角節", HebrewMonth.Tishrei, 1, 1, FeastCategory.Biblical, "利 23:23–25"),
        new("贖罪日", HebrewMonth.Tishrei, 10, 1, FeastCategory.Biblical, "利 23:26–32"),
        new("住棚節", HebrewMonth.Tishrei, 15, 7, FeastCategory.Biblical, "利 23:33–43"),
        new("第八日嚴肅會", HebrewMonth.Tishrei, 22, 1, FeastCategory.Biblical, "利 23:36"),
        new("光明節", HebrewMonth.Kislev, 25, 8, FeastCategory.Rabbinic, "約 10:22；次經"),
        new("普珥節", HebrewMonth.AdarII, 14, 1, FeastCategory.Rabbinic, "斯 9:17–19"),
        new("歡慶律法", HebrewMonth.Tishrei, 23, 1, FeastCategory.Rabbinic, "猶太傳統（地散）"),
    ];

    /// <summary>某一希伯來年的節期，依西元日期排序；閏年的普珥節自動落在亞達月二。</summary>
    public static IReadOnlyList<FeastOccurrence> ForYear(int hebrewYear) =>
    [
        .. Definitions
            .Select(definition => OccurrenceOf(definition, hebrewYear))
            .OrderBy(feast => feast.StartsOn.DayNumber),
    ];

    /// <summary>針對某個希伯來年號，列出西元日期落在指定範圍內的節期起日。</summary>
    public static IReadOnlyList<FeastOccurrence> InYear(int hebrewYear) => ForYear(hebrewYear);

    static FeastOccurrence OccurrenceOf(FeastDefinition definition, int hebrewYear)
    {
        var month = HebrewMonths.NumberOf(definition.Month, hebrewYear);
        var startsOn = HebrewCalendarMath.ToGregorianDate(hebrewYear, month, definition.Day);

        return new FeastOccurrence(
            definition.Name,
            startsOn,
            startsOn.AddDays(definition.LengthInDays - 1),
            definition.Category,
            definition.Reference);
    }
}
