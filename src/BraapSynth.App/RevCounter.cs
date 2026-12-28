using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BraapSynth.App;

/// <summary>The round instrument that shows the engine speed.</summary>
public sealed class RevCounter : Control
{
    private const double StartAngle = 135, SweepAngle = 270;

    private static readonly IBrush Face = new SolidColorBrush(Color.Parse("#0E1012"));
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#F1EBDD"));
    private static readonly IBrush Faint = new SolidColorBrush(Color.Parse("#7C8388"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#E5452F"));

    public float Rpm { get; set; }
    public float Redline { get; set; } = 9500;
    public float Limiter { get; set; } = 10500;

    public override void Render(DrawingContext context)
    {
        double size = Math.Min(Bounds.Width, Bounds.Height);
        double radius = size / 2 - 4;
        var center = new Point(Bounds.Width / 2, Bounds.Height / 2);
        context.DrawEllipse(Face, new Pen(Faint, 1.5), center, radius, radius);

        int thousands = (int)Math.Ceiling(Limiter / 1000 + 0.5);
        double scale = thousands * 1000;

        // The red zone
        for (double rpm = Redline; rpm < scale; rpm += 50)
            Tick(context, center, radius * 0.97, radius * 0.92, rpm / scale, new Pen(Red, 4));

        for (int step = 0; step <= thousands * 2; step++)
        {
            bool whole = step % 2 == 0;
            Tick(context, center, radius * 0.92, radius * (whole ? 0.80 : 0.86), step / 2.0 * 1000 / scale,
                 new Pen(Ink, whole ? 2.5 : 1.2));
            if (!whole) continue;
            var text = new FormattedText((step / 2).ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                         Typeface.Default, size * 0.062, Ink);
            Point place = At(center, radius * 0.68, step / 2.0 * 1000 / scale);
            context.DrawText(text, new Point(place.X - text.Width / 2, place.Y - text.Height / 2));
        }

        var number = new FormattedText($"{Math.Round(Rpm / 10) * 10:0}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                       new Typeface(FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold), size * 0.11, Ink);
        context.DrawText(number, new Point(center.X - number.Width / 2, center.Y + radius * 0.42));
        var unit = new FormattedText("rpm x 1000", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                     Typeface.Default, size * 0.042, Faint);
        context.DrawText(unit, new Point(center.X - unit.Width / 2, center.Y - radius * 0.42));

        double part = Math.Clamp(Rpm / scale, 0, 1);
        context.DrawLine(new Pen(Red, 4, lineCap: PenLineCap.Round), At(center, -radius * 0.14, part), At(center, radius * 0.84, part));
        context.DrawEllipse(Faint, null, center, radius * 0.07, radius * 0.07);
    }

    private static void Tick(DrawingContext context, Point center, double outer, double inner, double part, Pen pen) =>
        context.DrawLine(pen, At(center, outer, part), At(center, inner, part));

    private static Point At(Point center, double distance, double part)
    {
        double angle = (StartAngle + SweepAngle * part) * Math.PI / 180;
        return new Point(center.X + Math.Cos(angle) * distance, center.Y + Math.Sin(angle) * distance);
    }
}
