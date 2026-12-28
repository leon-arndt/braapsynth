using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BraapSynth.App;

/// <summary>
/// Looks inside the running engine. All sizes and angles come from the preset, in millimeters and degrees.
/// It turns slower than the real one, because nobody could see anything otherwise.
/// </summary>
public sealed class EngineView : Control
{
    /// <summary>How many times slower the picture turns.</summary>
    public const double SlowDown = 25;

    private static readonly IBrush Metal = Brush("#C9CCC8"), DarkMetal = Brush("#8A9297"), Block = Brush("#4A5258"),
        Crank = Brush("#6A7379"), Hole = Brush("#15181B"), Intake = Brush("#5FA8CF"), Exhaust = Brush("#E0913A"),
        Spark = Brush("#FFF3C4"), Faint = Brush("#7C8388");
    private static readonly Color Air = Color.Parse("#24485C"), Squeezed = Color.Parse("#6DB7DD"), Flame = Color.Parse("#FFE08A"),
        Fire = Color.Parse("#E5452F"), Smoke = Color.Parse("#57423A"), OldSmoke = Color.Parse("#322D2B");

    /// <summary>Angle of the crankshaft in the picture, 0 to 720 degrees.</summary>
    public double Angle { get; private set; }

    public EnginePreset? Preset { get; set; }

    /// <summary>True while the spark plugs work.</summary>
    public bool Firing { get; set; }

    /// <summary>Turns the picture a little further.</summary>
    public void Advance(double rpm, double seconds)
    {
        Angle = (Angle + rpm * 6 / SlowDown * seconds) % 720;
        InvalidateVisual();
    }

    /// <summary>How far a valve is open, 0 to 1, for an angle after ignition.</summary>
    public static double Lift(double angle, double opens, double closes)
    {
        double part = (angle - opens) / (closes - opens);
        return part is > 0 and < 1 ? Math.Pow(Math.Sin(part * Math.PI), 2) : 0;
    }

    public override void Render(DrawingContext context)
    {
        if (Preset is not { } p || Bounds.Width < 40 || Bounds.Height < 40) return;

        // Cylinders in a row are drawn side by side. A V engine shares one crankshaft in the middle.
        bool shared = p.cylinders.Any(c => c.tilt != 0);
        double throwRadius = p.strokeMm / 2;
        double top = throwRadius + p.rodLengthMm + 1.75 * p.boreMm, bottom = 1.42 * throwRadius;
        double half = Math.Max(0.80 * p.boreMm, 1.42 * throwRadius);
        double left = -half, right = half, highest = top;
        if (shared)
        {
            highest = bottom;
            foreach (CylinderPreset c in p.cylinders)
                foreach (double side in new[] { -0.7 * p.boreMm, 0.7 * p.boreMm })
                {
                    double lean = c.tilt * Math.PI / 180;
                    double x = side * Math.Cos(lean) + top * Math.Sin(lean);
                    left = Math.Min(left, x);
                    right = Math.Max(right, x);
                    highest = Math.Max(highest, top * Math.Cos(lean) + Math.Abs(side * Math.Sin(lean)));
                }
        }
        int places = shared ? 1 : p.cylinders.Length;
        double width = (right - left) * places, height = highest + bottom;
        double scale = Math.Min(Bounds.Width / width, (Bounds.Height - 4) / height);
        double startX = (Bounds.Width - width * scale) / 2 - left * scale;
        double crankY = (Bounds.Height - height * scale) / 2 + highest * scale;

        for (int layer = 0; layer < 2; layer++)
            for (int i = 0; i < p.cylinders.Length; i++)
            {
                CylinderPreset c = p.cylinders[i];
                double x = startX + (shared ? 0 : i * (right - left) * scale);
                double angle = (Angle - c.fireAngle + 720) % 720;
                Matrix place = Matrix.CreateRotation(c.tilt * Math.PI / 180) * Matrix.CreateScale(scale, scale)
                             * Matrix.CreateTranslation(x, crankY);
                using (context.PushTransform(place))
                {
                    if (layer == 0) DrawCylinder(context, p, angle);
                    else DrawCrank(context, p, angle);
                }
            }

        var note = new FormattedText($"{SlowDown:0} times slower", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                                     Typeface.Default, 11, Faint);
        context.DrawText(note, new Point(0, Bounds.Height - note.Height));
    }

    // In the drawings below, the crankshaft is at 0,0 and up is negative.

    private void DrawCylinder(DrawingContext context, EnginePreset p, double angle)
    {
        double bore = p.boreMm, crank = p.strokeMm / 2, rod = p.rodLengthMm;
        double turn = angle * Math.PI / 180;
        var pin = new Point(crank * Math.Sin(turn), -crank * Math.Cos(turn));
        double pistonY = pin.Y - Math.Sqrt(rod * rod - pin.X * pin.X);
        double crown = pistonY - 0.36 * bore;
        double roof = -(crank + rod + 0.36 * bore) - 0.09 * bore;
        double headTop = roof - 0.62 * bore;

        double exhaustLift = Lift(angle, 180 - p.exhaustOpensBeforeBottom, 360 + p.exhaustClosesAfterTop);
        double intakeLift = Lift(angle, 360 - p.intakeOpensBeforeTop, 540 + p.intakeClosesAfterBottom);

        // The cylinder head with its two ports
        context.DrawRectangle(Block, null, new Rect(-0.66 * bore, headTop, 1.32 * bore, roof - headTop), 0.06 * bore, 0.06 * bore);
        DrawPort(context, bore, roof, -1, Color.Parse("#2F5C74"), Color.Parse("#5FA8CF"), intakeLift);
        DrawPort(context, bore, roof, 1, Color.Parse("#5B4030"), Color.Parse("#E0913A"), exhaustLift);

        // The gas, the walls, and the piston
        context.DrawRectangle(new SolidColorBrush(Gas(angle, p)), null, new Rect(-0.5 * bore, roof, bore, crown - roof + 1));
        double wallEnd = Math.Min(-(rod - crank) + 0.2 * bore, -1.3 * crank);
        foreach (double x in new[] { -0.58 * bore, 0.5 * bore })
            context.DrawRectangle(Block, null, new Rect(x, roof - 1, 0.08 * bore, wallEnd - roof));

        context.DrawRectangle(Metal, null, new Rect(-0.485 * bore, crown, 0.97 * bore, 0.66 * bore), 0.05 * bore, 0.05 * bore);
        for (int ring = 0; ring < 3; ring++)
            context.DrawRectangle(Block, null, new Rect(-0.485 * bore, crown + (0.07 + 0.065 * ring) * bore, 0.97 * bore, 0.022 * bore));

        // The connecting rod
        var small = new Point(0, pistonY);
        context.DrawLine(new Pen(DarkMetal, 0.17 * bore, lineCap: PenLineCap.Round), small, pin);
        context.DrawEllipse(DarkMetal, null, small, 0.13 * bore, 0.13 * bore);
        context.DrawEllipse(Hole, null, small, 0.06 * bore, 0.06 * bore);

        // The spark plug, and the flash when it fires
        context.DrawRectangle(Metal, null, new Rect(-0.035 * bore, headTop - 0.12 * bore, 0.07 * bore, roof - headTop + 0.13 * bore));
        if (Firing && (angle < 28 || angle > 720 - p.sparkAdvance))
        {
            context.DrawEllipse(new SolidColorBrush(Flame, 0.45), null, new Point(0, roof + 0.03 * bore), 0.24 * bore, 0.12 * bore);
            context.DrawEllipse(Spark, null, new Point(0, roof + 0.02 * bore), 0.09 * bore, 0.06 * bore);
        }

        DrawValve(context, bore, roof, headTop, -1, Intake, intakeLift, (angle - (450 + (p.intakeClosesAfterBottom - p.intakeOpensBeforeTop) / 2)) / 2);
        DrawValve(context, bore, roof, headTop, 1, Exhaust, exhaustLift, (angle - (270 + (p.exhaustClosesAfterTop - p.exhaustOpensBeforeBottom) / 2)) / 2);
    }

    /// <summary>The channel through the head. It lights up while gas flows.</summary>
    private static void DrawPort(DrawingContext context, double bore, double roof, int side, Color closed, Color open, double lift)
    {
        var pen = new Pen(new SolidColorBrush(Mix(closed, open, lift)), 0.19 * bore, lineJoin: PenLineJoin.Round);
        var shape = new StreamGeometry();
        using (StreamGeometryContext path = shape.Open())
        {
            path.BeginFigure(new Point(side * 0.66 * bore, roof - 0.40 * bore), false);
            path.LineTo(new Point(side * 0.44 * bore, roof - 0.37 * bore));
            path.QuadraticBezierTo(new Point(side * 0.27 * bore, roof - 0.33 * bore), new Point(side * 0.26 * bore, roof));
            path.EndFigure(false);
        }
        context.DrawGeometry(null, pen, shape);
    }

    private static void DrawValve(DrawingContext context, double bore, double roof, double headTop, int side, IBrush color, double lift, double camAngle)
    {
        double x = side * 0.26 * bore, down = lift * 0.13 * bore;
        double stemTop = headTop - 0.14 * bore + down;
        context.DrawLine(new Pen(color, 0.045 * bore), new Point(x, stemTop), new Point(x, roof + down));
        context.DrawRectangle(color, null, new Rect(x - 0.135 * bore, roof - 0.01 * bore + down, 0.27 * bore, 0.04 * bore), 0.01 * bore, 0.01 * bore);

        // The cam turns half as fast as the crankshaft. Its nose points down when the valve is wide open.
        var center = new Point(x, headTop - 0.27 * bore);
        double nose = camAngle * Math.PI / 180;
        var tip = new Point(center.X - Math.Sin(nose) * 0.17 * bore, center.Y + Math.Cos(nose) * 0.17 * bore);
        context.DrawLine(new Pen(color, 0.18 * bore, lineCap: PenLineCap.Round), center, tip);
        context.DrawEllipse(color, null, center, 0.13 * bore, 0.13 * bore);
        context.DrawEllipse(Hole, null, center, 0.035 * bore, 0.035 * bore);
    }

    private static void DrawCrank(DrawingContext context, EnginePreset p, double angle)
    {
        double bore = p.boreMm, crank = p.strokeMm / 2;
        using (context.PushTransform(Matrix.CreateRotation(angle * Math.PI / 180)))
        {
            // The counterweight sits opposite the pin.
            double radius = 1.34 * crank, x = radius * Math.Sin(1.2), y = radius * Math.Cos(1.2);
            var weight = new StreamGeometry();
            using (StreamGeometryContext path = weight.Open())
            {
                path.BeginFigure(new Point(-0.24 * crank, -1.16 * crank), true);
                path.LineTo(new Point(0.24 * crank, -1.16 * crank));
                path.LineTo(new Point(x, y));
                path.ArcTo(new Point(-x, y), new Size(radius, radius), 0, false, SweepDirection.Clockwise);
                path.EndFigure(true);
            }
            context.DrawGeometry(Crank, null, weight);
            double pin = Math.Min(0.15 * bore, 0.45 * crank);
            context.DrawEllipse(DarkMetal, null, new Point(0, -crank), pin, pin);
            context.DrawEllipse(Hole, null, new Point(0, -crank), pin * 0.5, pin * 0.5);
        }
        context.DrawEllipse(DarkMetal, null, new Point(0, 0), 0.30 * crank, 0.30 * crank);
        context.DrawEllipse(Hole, null, new Point(0, 0), 0.10 * crank, 0.10 * crank);
    }

    /// <summary>Blue is fresh air and fuel, yellow and red burn, brown is used up.</summary>
    private Color Gas(double angle, EnginePreset p)
    {
        double exhaustOpens = 180 - p.exhaustOpensBeforeBottom, intakeCloses = 540 + p.intakeClosesAfterBottom;
        if (angle < exhaustOpens)
        {
            if (!Firing) return Mix(Squeezed, Air, angle / exhaustOpens);
            double part = angle / exhaustOpens;
            return part < 0.45 ? Mix(Flame, Fire, part / 0.45) : Mix(Fire, Smoke, (part - 0.45) / 0.55);
        }
        if (angle < 360) return Firing ? Mix(Smoke, OldSmoke, (angle - exhaustOpens) / (360 - exhaustOpens)) : Air;
        if (angle < intakeCloses) return Firing ? Mix(OldSmoke, Air, Math.Min(1, (angle - 360) / 70)) : Air;
        return Mix(Air, Squeezed, (angle - intakeCloses) / (720 - intakeCloses));
    }

    private static Color Mix(Color a, Color b, double part)
    {
        part = Math.Clamp(part, 0, 1);
        return Color.FromRgb((byte)(a.R + (b.R - a.R) * part), (byte)(a.G + (b.G - a.G) * part), (byte)(a.B + (b.B - a.B) * part));
    }

    private static IBrush Brush(string color) => new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.Parse(color));
}
