// Copyright (c) 2019-2026 Chris Pulman and contributors. All rights reserved.
// Chris Pulman and contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using MQTTnet.Rx.Toolkit.Statistics;

namespace MQTTnet.Rx.Toolkit.Controls;

/// <summary>Draws one value per second as a line and shows the value below the pointer.</summary>
internal sealed class RateChart : Control
{
    /// <summary>Defines the <see cref="IsBytes"/> property.</summary>
    public static readonly StyledProperty<bool> IsBytesProperty = AvaloniaProperty.Register<RateChart, bool>(nameof(IsBytes));

    /// <summary>Defines the <see cref="Values"/> property.</summary>
    public static readonly StyledProperty<IReadOnlyList<double>?> ValuesProperty =
        AvaloniaProperty.Register<RateChart, IReadOnlyList<double>?>(nameof(Values));

    /// <summary>The height of a text line.</summary>
    private const double TextHeight = 16;

    /// <summary>The size of the axis labels.</summary>
    private const double TextSize = 11;

    /// <summary>The width of the line.</summary>
    private const double LineWidth = 2;

    /// <summary>The radius of the marked point.</summary>
    private const double PointRadius = 4;

    /// <summary>The number of text lines above and below the plot.</summary>
    private const int TextLines = 2;

    /// <summary>The number of horizontal grid lines above the zero line.</summary>
    private const int GridLines = 2;

    /// <summary>The colour of the grid.</summary>
    private static readonly ImmutablePen GridPen = new(Brush.Parse("#343B46").ToImmutable());

    /// <summary>The colour of the pointer line.</summary>
    private static readonly ImmutablePen PointerPen = new(Brush.Parse("#AAB3BF").ToImmutable());

    /// <summary>The colour of the values.</summary>
    private static readonly IImmutableBrush LineBrush = Brush.Parse("#338CED").ToImmutable();

    /// <summary>The line of the values.</summary>
    private static readonly ImmutablePen LinePen = new(LineBrush, LineWidth, lineJoin: PenLineJoin.Round);

    /// <summary>The area below the line.</summary>
    private static readonly IBrush AreaBrush = Brush.Parse("#1A338CED");

    /// <summary>The colour of the axis labels.</summary>
    private static readonly IBrush CaptionBrush = Brush.Parse("#AAB3BF");

    /// <summary>The colour of the value below the pointer.</summary>
    private static readonly IBrush ValueBrush = Brushes.White;

    /// <summary>The background of the panel, drawn around the marked point.</summary>
    private static readonly IBrush PanelBrush = Brush.Parse("#20242B");

    /// <summary>Stores the horizontal pointer position, or null while the pointer is elsewhere.</summary>
    private double? _pointer;

    /// <summary>Initializes static members of the <see cref="RateChart"/> class.</summary>
    static RateChart() => AffectsRender<RateChart>(ValuesProperty, IsBytesProperty);

    /// <summary>Gets or sets a value indicating whether the values are numbers of bytes instead of messages.</summary>
    public bool IsBytes
    {
        get => GetValue(IsBytesProperty);
        set => SetValue(IsBytesProperty, value);
    }

    /// <summary>Gets or sets the values of the seconds, starting with the oldest.</summary>
    public IReadOnlyList<double>? Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        // A control receives pointer events only where it has drawn something.
        context.FillRectangle(Brushes.Transparent, new(Bounds.Size));
        var plot = new Rect(0, TextHeight, Bounds.Width, Math.Max(0, Bounds.Height - (TextHeight * TextLines)));
        var values = Values ?? [];
        double largest = 0;
        foreach (var value in values)
        {
            largest = Math.Max(largest, value);
        }

        var maximum = RateScale.GetMaximum(largest, IsBytes);
        for (var line = 0; line <= GridLines; line++)
        {
            var y = plot.Top + (plot.Height * line / GridLines);
            context.DrawLine(GridPen, new(0, y), new(plot.Width, y));
        }

        context.DrawText(CreateText(Format(maximum), CaptionBrush), new(0, 0));
        if (values.Count <= 1)
        {
            return;
        }

        context.DrawText(CreateText(FormatAge(values.Count), CaptionBrush), new(0, plot.Bottom));
        var now = CreateText("now", CaptionBrush);
        context.DrawText(now, new(plot.Width - now.Width, plot.Bottom));
        var points = new Point[values.Count];
        for (var index = 0; index < points.Length; index++)
        {
            points[index] = new(plot.Width * index / (points.Length - 1), plot.Bottom - (plot.Height * values[index] / maximum));
        }

        DrawValues(context, plot, points);
        if (_pointer is { } pointer)
        {
            DrawPointer(context, plot, points, values, pointer);
        }
    }

    /// <inheritdoc/>
    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        _pointer = null;
        InvalidateVisual();
    }

    /// <inheritdoc/>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _pointer = e.GetPosition(this).X;
        InvalidateVisual();
    }

    /// <summary>Draws the line and the area below it.</summary>
    /// <param name="context">The drawing target.</param>
    /// <param name="plot">The plot area.</param>
    /// <param name="points">The points of the line.</param>
    private static void DrawValues(DrawingContext context, in Rect plot, Point[] points)
    {
        context.DrawGeometry(AreaBrush, null, new PolylineGeometry([plot.BottomLeft, .. points, plot.BottomRight], true));
        context.DrawGeometry(null, LinePen, new PolylineGeometry(points, false));
    }

    /// <summary>Formats the age of a value.</summary>
    /// <param name="seconds">The age in seconds.</param>
    /// <returns>The text.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static string FormatAge(int seconds) => $"{RateText.FormatTime(TimeSpan.FromSeconds(seconds))} ago";

    /// <summary>Creates a text for drawing.</summary>
    /// <param name="text">The text.</param>
    /// <param name="brush">The text colour.</param>
    /// <returns>The formatted text.</returns>
    private FormattedText CreateText(string text, IBrush brush) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new(GetValue(TextBlock.FontFamilyProperty)), TextSize, brush);

    /// <summary>Marks the second below the pointer and shows its value.</summary>
    /// <param name="context">The drawing target.</param>
    /// <param name="plot">The plot area.</param>
    /// <param name="points">The points of the line.</param>
    /// <param name="values">The values.</param>
    /// <param name="pointer">The horizontal pointer position.</param>
    private void DrawPointer(DrawingContext context, in Rect plot, Point[] points, IReadOnlyList<double> values, double pointer)
    {
        var index = (int)Math.Round(Math.Clamp(pointer / plot.Width, 0, 1) * (points.Length - 1));
        var point = points[index];
        context.DrawLine(PointerPen, new(point.X, plot.Top), new(point.X, plot.Bottom));
        context.DrawEllipse(PanelBrush, null, point, PointRadius + LineWidth, PointRadius + LineWidth);
        context.DrawEllipse(LineBrush, null, point, PointRadius, PointRadius);
        var text = CreateText($"{Format(values[index])}, {FormatAge(points.Length - index)}", ValueBrush);
        context.DrawText(text, new(plot.Width - text.Width, 0));
    }

    /// <summary>Formats a value of the chart.</summary>
    /// <param name="value">The value.</param>
    /// <returns>The text with its unit.</returns>
    private string Format(double value) => IsBytes ? $"{RateText.FormatBytes(value)}/s" : $"{RateText.FormatCount(value)} messages/s";
}
