using System.Globalization;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using BraapSynth.Tools;

namespace BraapSynth.App;

/// <summary>
/// Shows which tones the sound contains, and how they change. Time runs to the right,
/// low tones are at the bottom, and bright means loud.
/// </summary>
public sealed class SpectrogramView : Control
{
    private const int Columns = 420, Rows = 150, Size = 4096;
    private const double LowestHz = 40, HighestHz = 14000;
    private const double QuietDb = -88, LoudDb = -16;

    private static readonly IBrush Ink = new SolidColorBrush(Color.Parse("#C9CCC8"));
    private static readonly IPen Mark = new Pen(new SolidColorBrush(Color.Parse("#F1EBDD"), 0.16), 1);
    private static readonly int[] Colors = MakeColors();

    private readonly WriteableBitmap picture = new(new PixelSize(Columns, Rows), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
    private readonly double[] real = new double[Size], imaginary = new double[Size], window = new double[Size];
    private int column;

    public LiveEngine? Engine { get; set; }

    /// <summary>The tone that was loudest in the newest column, in hertz.</summary>
    public double LoudestHz { get; private set; }

    public SpectrogramView()
    {
        for (int i = 0; i < Size; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / Size);
        using ILockedFramebuffer pixels = picture.Lock();
        for (int y = 0; y < Rows; y++)
            for (int x = 0; x < Columns; x++)
                Marshal.WriteInt32(pixels.Address, y * pixels.RowBytes + x * 4, Colors[0]);
    }

    /// <summary>Measures the newest sound and adds one column.</summary>
    public void Advance()
    {
        if (Engine == null) return;
        float[] wave = Engine.Wave;
        int first = Engine.WaveEnd + wave.Length - Size;
        for (int i = 0; i < Size; i++)
        {
            real[i] = wave[(first + i) % wave.Length] * window[i];
            imaginary[i] = 0;
        }
        Fourier.Transform(real, imaginary);

        double loudest = 0;
        using (ILockedFramebuffer pixels = picture.Lock())
            for (int y = 0; y < Rows; y++)
            {
                // Take the loudest of all steps that share this row.
                double from = StepOf(HertzAt(y + 1)), to = StepOf(HertzAt(y));
                double power = 0;
                for (int k = Math.Max(1, (int)Math.Round(from)); k <= Math.Max(1, (int)Math.Round(to)); k++)
                    power = Math.Max(power, real[k] * real[k] + imaginary[k] * imaginary[k]);
                if (power > loudest)
                {
                    loudest = power;
                    LoudestHz = HertzAt(y + 0.5);
                }
                double decibels = 10 * Math.Log10(power * 16 / ((double)Size * Size) + 1e-14);
                int color = (int)(Math.Clamp((decibels - QuietDb) / (LoudDb - QuietDb), 0, 1) * 255);
                Marshal.WriteInt32(pixels.Address, y * pixels.RowBytes + column * 4, Colors[color]);
            }
        column = (column + 1) % Columns;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        double width = Bounds.Width, height = Bounds.Height;
        if (width < 10 || height < 10) return;

        // The oldest column comes first, so the picture has two parts.
        double split = width * (Columns - column) / Columns;
        context.DrawImage(picture, new Rect(column, 0, Columns - column, Rows), new Rect(0, 0, split, height));
        if (column > 0) context.DrawImage(picture, new Rect(0, 0, column, Rows), new Rect(split, 0, width - split, height));

        foreach (var (hertz, title) in new[] { (100, "100 Hz"), (1000, "1 kHz"), (5000, "5 kHz") })
        {
            double y = height * Math.Log(HighestHz / hertz) / Math.Log(HighestHz / LowestHz);
            context.DrawLine(Mark, new Point(0, y), new Point(width, y));
            var text = new FormattedText(title, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Typeface.Default, 10, Ink);
            context.DrawText(text, new Point(4, y - text.Height));
        }
    }

    /// <summary>Every row is the same musical distance from the next one.</summary>
    private static double HertzAt(double row) => HighestHz * Math.Pow(LowestHz / HighestHz, row / Rows);

    private static double StepOf(double hertz) => hertz * Size / Speaker.SampleRate;

    /// <summary>From the background color through red and orange to cream.</summary>
    private static int[] MakeColors()
    {
        var stops = new[] { "#15181B", "#3A1F28", "#A32F2B", "#E5672F", "#F3B95A", "#FFF6DC" }.Select(Color.Parse).ToArray();
        var colors = new int[256];
        for (int i = 0; i < 256; i++)
        {
            double place = i / 255.0 * (stops.Length - 1);
            int k = Math.Min((int)place, stops.Length - 2);
            Color a = stops[k], b = stops[k + 1];
            int Mix(byte from, byte to) => (int)(from + (to - from) * (place - k));
            colors[i] = unchecked((int)0xFF000000) | Mix(a.R, b.R) << 16 | Mix(a.G, b.G) << 8 | Mix(a.B, b.B);
        }
        return colors;
    }
}
