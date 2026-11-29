using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Controls;

/// <summary>人物生年、卒年各自是連結；點下去跳到曆法的那一年。</summary>
public sealed class PersonLifeYearEventArgs(PersonLife life, int year) : EventArgs
{
    public PersonLife Life { get; } = life;

    public int Year { get; } = year;
}

/// <summary>
/// 把「AM 130–1042」畫成兩個可點的年份；只有一個年份時仍可點。
/// 文字、顏色都沿用 Design.xaml 的 YearLink 樣式。
/// </summary>
public sealed class LifeSpanLinks : TextBlock
{
    public static readonly DependencyProperty LifeProperty = DependencyProperty.Register(
        nameof(Life),
        typeof(PersonLife),
        typeof(LifeSpanLinks),
        new PropertyMetadata(null, OnLifeChanged));

    public PersonLife? Life
    {
        get => (PersonLife?)GetValue(LifeProperty);
        set => SetValue(LifeProperty, value);
    }

    public event EventHandler<PersonLifeYearEventArgs>? YearClick;

    static readonly Style? LinkStyle = Application.Current?.TryFindResource("YearLink") as Style;

    static void OnLifeChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) =>
        ((LifeSpanLinks)d).Rebuild();

    void Rebuild()
    {
        Inlines.Clear();
        if (Life is not { } life) return;

        var birth = life.BirthYear;
        var death = life.DeathYear;

        if (birth is { } birthYear && death is { } deathYear)
        {
            AddLink(life, birthYear);
            Inlines.Add(new Run("–"));
            AddLink(life, deathYear);
            return;
        }

        if (birth is { } onlyBirth)
        {
            AddLink(life, onlyBirth);
            Inlines.Add(new Run(" 生"));
            return;
        }

        if (death is { } onlyDeath)
        {
            AddLink(life, onlyDeath);
            Inlines.Add(new Run(" 卒"));
            return;
        }

        Inlines.Add(new Run("生歿未記載"));
    }

    void AddLink(PersonLife life, int year)
    {
        var link = new Hyperlink(new Run($"AM {year}")) { Tag = year };
        if (LinkStyle is not null) link.Style = LinkStyle;
        link.Click += (_, _) => YearClick?.Invoke(this, new PersonLifeYearEventArgs(life, year));
        Inlines.Add(link);
    }
}
