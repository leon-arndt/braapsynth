using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace BraapSynth.App;

/// <summary>
/// The throttle for a finger or a mouse. The higher you touch, the more it opens.
/// It springs back when you let go, unless Hold is on.
/// </summary>
public sealed class ThrottlePad : Control
{
    private static readonly IBrush Back = new SolidColorBrush(Color.Parse("#0E1012"));
    private static readonly IBrush Fill = new SolidColorBrush(Color.Parse("#D9402F"));
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#F1EBDD"));

    /// <summary>How far the throttle is open, 0 to 1.</summary>
    public float Value { get; private set; }

    /// <summary>True keeps the throttle where it is after letting go.</summary>
    public bool Hold { get; set; }

    public void Set(float value)
    {
        Value = Math.Clamp(value, 0, 1);
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        e.Pointer.Capture(this);
        // Without this, a phone could think that the finger wants to scroll.
        e.PreventGestureRecognition();
        Follow(e);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (ReferenceEquals(e.Pointer.Captured, this)) Follow(e);
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        e.Pointer.Capture(null);
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        base.OnPointerCaptureLost(e);
        if (!Hold) Set(0);
    }

    private void Follow(PointerEventArgs e)
    {
        // The top and bottom edges are generous, so that fully open and closed are easy to reach.
        double height = Bounds.Height;
        Set((float)((height * 0.94 - e.GetPosition(this).Y) / (height * 0.86)));
        e.Handled = true;
    }

    public override void Render(DrawingContext context)
    {
        var all = new Rect(Bounds.Size);
        context.DrawRectangle(Back, null, all, 8, 8);
        double top = all.Height * (1 - Value);
        using (context.PushClip(new RoundedRect(all, 8)))
            context.DrawRectangle(Fill, null, new Rect(0, top, all.Width, all.Height - top));
        var text = new FormattedText($"{Value * 100:0}%", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                     Typeface.Default, 14, Ink);
        context.DrawText(text, new Point((all.Width - text.Width) / 2, all.Height - 26));
    }
}
