using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.App.Controls;

/// <summary>
/// 生歿年代圖：每個人一列，橫條從出生畫到死亡，長度就是享年。
/// 只畫得出「生年＋卒年」的人物；只有享年、沒有生卒年的（例如王國列王）先不畫。
/// </summary>
public sealed class LifespanChart : FrameworkElement
{
    const double LabelWidth = 138;
    const double AgeWidth = 62;
    const double RightPadding = 4;
    const double TopAxisHeight = 38;
    const double RowHeight = 40;
    const double BottomPadding = 8;
    const double BarHeight = 16;

    public static readonly DependencyProperty ItemsProperty = DependencyProperty.Register(
        nameof(Items),
        typeof(IReadOnlyList<PersonLife>),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(
            null,
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty FontFamilyProperty = DependencyProperty.Register(
        nameof(FontFamily),
        typeof(FontFamily),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(
            new FontFamily("Microsoft JhengHei UI"),
            FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty BarBrushProperty = DependencyProperty.Register(
        nameof(BarBrush),
        typeof(Brush),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(Brushes.IndianRed, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush),
        typeof(Brush),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(Brushes.Gainsboro, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TakenBrushProperty = DependencyProperty.Register(
        nameof(TakenBrush),
        typeof(Brush),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(Brushes.SteelBlue, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AxisBrushProperty = DependencyProperty.Register(
        nameof(AxisBrush),
        typeof(Brush),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextBrushProperty = DependencyProperty.Register(
        nameof(TextBrush),
        typeof(Brush),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MutedBrushProperty = DependencyProperty.Register(
        nameof(MutedBrush),
        typeof(Brush),
        typeof(LifespanChart),
        new FrameworkPropertyMetadata(Brushes.Gray, FrameworkPropertyMetadataOptions.AffectsRender));

    public LifespanChart()
    {
        SnapsToDevicePixels = true;
    }

    public IReadOnlyList<PersonLife>? Items
    {
        get => (IReadOnlyList<PersonLife>?)GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public Brush BarBrush
    {
        get => (Brush)GetValue(BarBrushProperty);
        set => SetValue(BarBrushProperty, value);
    }

    public Brush TrackBrush
    {
        get => (Brush)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public Brush TakenBrush
    {
        get => (Brush)GetValue(TakenBrushProperty);
        set => SetValue(TakenBrushProperty, value);
    }

    public Brush AxisBrush
    {
        get => (Brush)GetValue(AxisBrushProperty);
        set => SetValue(AxisBrushProperty, value);
    }

    public Brush TextBrush
    {
        get => (Brush)GetValue(TextBrushProperty);
        set => SetValue(TextBrushProperty, value);
    }

    public Brush MutedBrush
    {
        get => (Brush)GetValue(MutedBrushProperty);
        set => SetValue(MutedBrushProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var rows = Rows().Count;
        var width = double.IsInfinity(availableSize.Width) ? 560 : Math.Max(240, availableSize.Width);
        var height = rows == 0
            ? TopAxisHeight + 42 + BottomPadding
            : TopAxisHeight + rows * RowHeight + BottomPadding;
        return new Size(width, height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        if (ActualWidth <= 0 || ActualHeight <= 0) return;

        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var rows = Rows();
        var plotLeft = LabelWidth;
        var plotRight = Math.Max(plotLeft + 24, ActualWidth - AgeWidth - RightPadding);
        var plotWidth = plotRight - plotLeft;

        if (rows.Count == 0)
        {
            DrawText(dc, "這個期別沒有可畫的生年與卒年", 0, TopAxisHeight + 8,
                ActualWidth, 13.5, MutedBrush, TextAlignment.Left, dpi);
            return;
        }

        var minYear = rows.Min(item => item.BirthYear!.Value);
        var maxYear = rows.Max(item => item.DeathYear!.Value);
        var span = Math.Max(1, maxYear - minYear);
        var step = NiceStep(span / 6.0);
        var domainStart = Math.Floor((double)minYear / step) * step;
        var domainEnd = Math.Ceiling((double)maxYear / step) * step;
        if (domainEnd <= domainStart) domainEnd = domainStart + step;

        double X(double year) => plotLeft + (year - domainStart) / (domainEnd - domainStart) * plotWidth;

        var axisPen = new Pen(AxisBrush, 0.8)
        {
            DashStyle = new DashStyle([2, 4], 0),
        };
        var trackPen = new Pen(TrackBrush, 5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };

        DrawText(dc, "AM", 0, 6, LabelWidth - 6, 12.5, MutedBrush, TextAlignment.Left, dpi);

        for (var tick = domainStart; tick <= domainEnd + 0.1; tick += step)
        {
            var x = X(tick);
            var label = ((int)tick).ToString(CultureInfo.InvariantCulture);
            DrawText(dc, label, x - 30, 4, 60, 13, MutedBrush, TextAlignment.Center, dpi);
            dc.DrawLine(axisPen, new Point(x, TopAxisHeight - 4), new Point(x, ActualHeight - BottomPadding));
        }

        for (var index = 0; index < rows.Count; index++)
        {
            var item = rows[index];
            var top = TopAxisHeight + index * RowHeight;
            var center = top + RowHeight / 2;

            DrawText(dc, item.PersonDisplay, 0, top + 2, LabelWidth - 8, 14.5,
                TextBrush, TextAlignment.Left, dpi);
            DrawText(dc, item.LifeRangeText, 0, top + 21, LabelWidth - 8, 12.5,
                MutedBrush, TextAlignment.Left, dpi);

            dc.DrawLine(trackPen, new Point(plotLeft, center), new Point(plotRight, center));

            var from = X(item.BirthYear!.Value);
            var to = X(item.DeathYear!.Value);
            var bar = new Rect(from, center - BarHeight / 2, Math.Max(3, to - from), BarHeight);
            var barBrush = item.IsTaken ? TakenBrush : BarBrush;
            dc.DrawRoundedRectangle(barBrush, null, bar, 4, 4);

            DrawText(dc, item.AgeText, plotRight + 5, top + 9, AgeWidth, 14.5,
                barBrush, TextAlignment.Right, dpi);
        }
    }

    List<PersonLife> Rows() =>
        Items?
            .Where(item => item.BirthYear is > 0 && item.DeathYear is { } death && death >= item.BirthYear)
            .ToList()
        ?? [];

    static double NiceStep(double raw)
    {
        foreach (var candidate in new double[] { 1, 2, 5, 10, 20, 25, 50, 100, 200, 250, 500, 1000 })
        {
            if (candidate >= raw) return candidate;
        }

        return 1000;
    }

    void DrawText(
        DrawingContext dc,
        string text,
        double x,
        double y,
        double maxWidth,
        double size,
        Brush brush,
        TextAlignment alignment,
        double dpi)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentUICulture,
            FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal),
            size,
            brush,
            dpi)
        {
            MaxTextWidth = Math.Max(1, maxWidth),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis,
            TextAlignment = alignment,
        };

        dc.DrawText(formatted, new Point(x, y));
    }
}
