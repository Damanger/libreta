using Libreta.Models;
using Brush = System.Windows.Media.Brush;
using Color = System.Windows.Media.Color;
using DependencyProperty = System.Windows.DependencyProperty;
using DrawingContext = System.Windows.Media.DrawingContext;
using FrameworkElement = System.Windows.FrameworkElement;
using FrameworkPropertyMetadata = System.Windows.FrameworkPropertyMetadata;
using FrameworkPropertyMetadataOptions = System.Windows.FrameworkPropertyMetadataOptions;
using GradientStop = System.Windows.Media.GradientStop;
using LinearGradientBrush = System.Windows.Media.LinearGradientBrush;
using Pen = System.Windows.Media.Pen;
using Point = System.Windows.Point;
using Rect = System.Windows.Rect;
using SolidColorBrush = System.Windows.Media.SolidColorBrush;

namespace Libreta.Controls;

public sealed class PageBackground : FrameworkElement
{
    public static readonly DependencyProperty PageStyleProperty =
        DependencyProperty.Register(
            nameof(PageStyle),
            typeof(PageStyle),
            typeof(PageBackground),
            new FrameworkPropertyMetadata(PageStyle.Ruled, FrameworkPropertyMetadataOptions.AffectsRender));

    public PageStyle PageStyle
    {
        get => (PageStyle)GetValue(PageStyleProperty);
        set => SetValue(PageStyleProperty, value);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);

        var bounds = new Rect(RenderSize);
        var borderPen = CreatePen(Color.FromRgb(196, 184, 161), 1.0);
        var guidePen = CreatePen(Color.FromArgb(95, 115, 108, 95), 0.85);
        var gridPen = CreatePen(Color.FromArgb(60, 128, 123, 116), 0.75);
        var marginPen = CreatePen(Color.FromArgb(138, 188, 97, 90), 1.0);

        drawingContext.DrawRectangle(CreatePaperBrush(bounds), borderPen, bounds);
        DrawPaperTexture(drawingContext, bounds);

        var topPadding = 52.0;
        var leftMargin = 92.0;
        var spacing = 36.0;

        if (PageStyle is PageStyle.Ruled or PageStyle.Grid or PageStyle.Dots)
        {
            drawingContext.DrawLine(marginPen, new Point(leftMargin, 0), new Point(leftMargin, bounds.Height));
        }

        if (PageStyle is PageStyle.Ruled or PageStyle.Grid)
        {
            for (var y = topPadding; y < bounds.Height; y += spacing)
            {
                drawingContext.DrawLine(guidePen, new Point(0, y), new Point(bounds.Width, y));
            }
        }

        if (PageStyle == PageStyle.Grid)
        {
            for (var x = leftMargin; x < bounds.Width; x += spacing)
            {
                drawingContext.DrawLine(gridPen, new Point(x, 0), new Point(x, bounds.Height));
            }
        }

        if (PageStyle == PageStyle.Dots)
        {
            var dotBrush = CreateBrush(Color.FromArgb(110, 134, 127, 121));
            for (var y = topPadding; y < bounds.Height; y += spacing)
            {
                for (var x = leftMargin + 14; x < bounds.Width; x += spacing)
                {
                    drawingContext.DrawEllipse(dotBrush, null, new Point(x, y), 1.45, 1.45);
                }
            }
        }
    }

    private static Pen CreatePen(Color color, double thickness)
    {
        var pen = new Pen(new SolidColorBrush(color), thickness);
        pen.Freeze();
        return pen;
    }

    private static Brush CreateBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static Brush CreatePaperBrush(Rect bounds)
    {
        var brush = new LinearGradientBrush
        {
            StartPoint = new Point(0, 0),
            EndPoint = new Point(1, 1)
        };

        brush.GradientStops.Add(new GradientStop(Color.FromRgb(247, 242, 224), 0.0));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(241, 233, 207), 0.52));
        brush.GradientStops.Add(new GradientStop(Color.FromRgb(236, 228, 201), 1.0));
        brush.Freeze();
        return brush;
    }

    private static void DrawPaperTexture(DrawingContext drawingContext, Rect bounds)
    {
        for (var x = -20.0; x < bounds.Width; x += 22.0)
        {
            var intensity = ((int)(x + 20) / 22) % 3;
            var alpha = intensity switch
            {
                0 => (byte)20,
                1 => (byte)12,
                _ => (byte)16
            };

            drawingContext.DrawLine(
                CreatePen(Color.FromArgb(alpha, 199, 186, 160), 0.8),
                new Point(x, 0),
                new Point(x + 18, bounds.Height));
        }

        for (var y = 18.0; y < bounds.Height; y += 64.0)
        {
            drawingContext.DrawRectangle(
                CreateBrush(Color.FromArgb(12, 255, 255, 255)),
                null,
                new Rect(0, y, bounds.Width, 8));
        }
    }
}
