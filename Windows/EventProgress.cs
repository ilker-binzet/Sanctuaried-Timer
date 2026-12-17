using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace SanctuaryTimers;

public sealed class EventProgress : Control
{
    private static readonly DependencyProperty FractionProperty = DependencyProperty.Register(
        nameof(Fraction), typeof(double), typeof(EventProgress),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
    private (DateTimeOffset Start, DateTimeOffset End)? interval;
    private double target;
    public double Fraction => (double)GetValue(FractionProperty);

    internal void Update(DateTimeOffset start, DateTimeOffset end, DateTimeOffset now)
    {
        double next = EventClock.ElapsedFraction(start, end, now);
        bool continuous = interval == (start, end) && next >= target;
        // Long cycles move less than one pixel per second. Avoid scheduling imperceptible frames.
        if (continuous && next < 1 && (next - target) * ActualWidth < 0.5 && ActualWidth > 0) return;
        interval = (start, end);
        target = next;
        // A normal update advances by a fraction of a pixel. Draw it together
        // with the seconds instead of scheduling extra frames between ticks.
        SetValue(FractionProperty, next);
    }

    protected override void OnRender(DrawingContext dc)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0) return;
        dc.DrawRoundedRectangle(Background, null, new Rect(0, 0, width, height), 2, 2);
        double filled = width * Fraction;
        if (filled <= 0) return;
        dc.DrawRoundedRectangle(Foreground, null, new Rect(0, 0, filled, height), 2, 2);
        var marker = Math.Min(1.5, filled);
        dc.PushOpacity(0.60);
        dc.DrawRectangle(Brushes.White, null, new Rect(filled - marker, 0, marker, height));
        dc.Pop();
    }
}
