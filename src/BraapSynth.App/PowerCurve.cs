using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using BraapSynth.Tools;

namespace BraapSynth.App;

/// <summary>Torque and power at each speed, as from a test bench.</summary>
public sealed class PowerCurve : Control
{
    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#C9CCC8")), Blue = new SolidColorBrush(Color.Parse("#5FA8CF")),
        Red = new SolidColorBrush(Color.Parse("#E5452F"));
    private static readonly IPen Grid = new Pen(new SolidColorBrush(Color.Parse("#343A3F")), 1);

    public Dyno.Point[] Points { get; set; } = [];

    public override void Render(DrawingContext context)
    {
        if (Points.Length < 2) return;
        var area = new Rect(44, 26, Bounds.Width - 88, Bounds.Height - 56);
        float slowest = Points[0].Rpm, fastest = Points[^1].Rpm;
        double topTorque = Step(Points.Max(p => p.TorqueNm)) * 4, topPower = Step(Points.Max(p => p.PowerPs)) * 4;

        for (int line = 0; line <= 4; line++)
        {
            double y = area.Bottom - area.Height * line / 4;
            context.DrawLine(Grid, new Point(area.Left, y), new Point(area.Right, y));
            Write(context, $"{topTorque * line / 4:0.#}", area.Left - 8, y, Blue, 1);
            Write(context, $"{topPower * line / 4:0.#}", area.Right + 8, y, Red, 0);
            double rpm = slowest + (fastest - slowest) * line / 4;
            Write(context, $"{Math.Round(rpm / 100) * 100:0}", area.Left + area.Width * line / 4, area.Bottom + 14, Ink, 0.5);
        }
        Write(context, "Torque (Nm)", area.Left, 8, Blue, 0);
        Write(context, "rpm", area.Center.X, 8, Ink, 0.5);
        Write(context, "Power (PS)", area.Right, 8, Red, 1);

        Draw(p => p.TorqueNm / topTorque, Blue);
        Draw(p => p.PowerPs / topPower, Red);

        void Draw(Func<Dyno.Point, double> height, IBrush color)
        {
            var shape = new StreamGeometry();
            using (StreamGeometryContext path = shape.Open())
                for (int i = 0; i < Points.Length; i++)
                {
                    var place = new Point(area.Left + area.Width * (Points[i].Rpm - slowest) / (fastest - slowest),
                                          area.Bottom - area.Height * Math.Max(0, height(Points[i])));
                    if (i == 0) path.BeginFigure(place, false);
                    else path.LineTo(place);
                }
            context.DrawGeometry(null, new Pen(color, 3, lineJoin: PenLineJoin.Round), shape);
        }
    }

    /// <summary>A round number, so that four steps are a little more than the highest value.</summary>
    private static double Step(double highest)
    {
        double rough = Math.Max(0.1, highest / 4), power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        foreach (double nice in new[] { 1, 1.5, 2, 2.5, 3, 4, 5, 7.5 })
            if (nice * power >= rough) return nice * power;
        return 10 * power;
    }

    /// <param name="align">0 starts at x, 0.5 centers on it, 1 ends there.</param>
    private static void Write(DrawingContext context, string text, double x, double y, IBrush color, double align)
    {
        var shape = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 12, color);
        context.DrawText(shape, new Point(x - shape.Width * align, y - shape.Height / 2));
    }
}
