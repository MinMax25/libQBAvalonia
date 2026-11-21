using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace libQBAvalonia.ProgressServices;

/// <summary>A font-independent, theme-colored indeterminate progress indicator.</summary>
public sealed class ProgressSpinner : Control
{
    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch clock = new();
    private static readonly StreamGeometry Arc = CreateArc();
    public ProgressSpinner()
    {
        Width = 40;
        Height = 40;
        timer.Tick += (_, _) => InvalidateVisual();
        PropertyChanged += (_, e) => { if (e.Property == IsVisibleProperty) UpdateAnimation(); };
    }
    private static StreamGeometry CreateArc()
    {
        var geometry = new StreamGeometry();
        using var context = geometry.Open();
        context.BeginFigure(new Point(20, 3), false);
        context.ArcTo(new Point(3, 20), new Size(17, 17), 0, true, SweepDirection.Clockwise);
        context.EndFigure(false);
        return geometry;
    }
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var resource = this.FindResource("SystemAccentColor");
        var brush = resource as IBrush ?? (resource is Color color ? new SolidColorBrush(color) : Brushes.Gray);
        var angle = clock.Elapsed.TotalSeconds * Math.PI * 2 / 1.2;
        using (context.PushTransform(Matrix.CreateTranslation(-20, -20) * Matrix.CreateRotation(angle) * Matrix.CreateTranslation(20, 20)))
            context.DrawGeometry(null, new Pen(brush, 3.5, lineCap: PenLineCap.Round), Arc);
    }
    private void UpdateAnimation()
    {
        if (VisualRoot != null && IsEffectivelyVisible) { clock.Start(); timer.Start(); }
        else { timer.Stop(); clock.Stop(); }
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e) { base.OnAttachedToVisualTree(e); UpdateAnimation(); }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e) { timer.Stop(); clock.Stop(); base.OnDetachedFromVisualTree(e); }
}
