using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.ViewModels;

/// <summary>
/// 人物清單的一列：生歿資料加上這個人的歷史事件。
/// 事件不是每個人的出生、去世，而是洪水、出方舟、蒙召這類大事。
/// </summary>
public sealed record PersonLifeRow(PersonLife Life, IReadOnlyList<PersonEvent> Events)
{
    public string PersonDisplay => Life.PersonDisplay;

    public string Period => Life.Period;

    public string AgeText => Life.AgeText;

    public string LifeRangeText => Life.LifeRangeText;

    public string BasisText => Life.BasisText;

    public string Reference => Life.Reference;

    public string Note => Life.Note;

    public bool IsTaken => Life.IsTaken;

    public bool HasEvents => Events.Count > 0;

    public string EventCountText => Events.Count == 0 ? string.Empty : $"{Events.Count} 筆事件";

    /// <summary>同一年的事件只留一個年份，經文並列在該年下面。</summary>
    public IReadOnlyList<PersonEventYearGroup> EventGroups =>
    [
        .. Events
            .GroupBy(item => item.HebrewYear)
            .OrderBy(group => group.Key)
            .Select(group => new PersonEventYearGroup(
                group.Key,
                [
                    .. group
                        .OrderBy(item => item.ReferenceOrder)
                        .ThenBy(item => item.Event, StringComparer.Ordinal),
                ])),
    ];
}
