using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.ViewModels;

/// <summary>
/// 同一年的事件合成一組：年份只寫一次，底下列出事件與經文。
/// 年份本身由畫面做成可點的連結，不再另外放「看那年」按鈕。
/// </summary>
public sealed record PersonEventYearGroup(int HebrewYear, IReadOnlyList<PersonEvent> Events)
{
    public string HebrewYearText => $"AM {HebrewYear}";
}

/// <summary>
/// 曆法人物卡用：同一個人的多筆事件放在一起，卡片上只寫一次名字。
/// </summary>
public sealed record CalendarPersonGroup(
    string PersonDisplay,
    string Period,
    string BasisText,
    IReadOnlyList<PersonEvent> Events)
{
    public string EventCountText => $"{Events.Count} 筆";
}
