using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace BraapSynth.App;

/// <summary>Draws the last tenth of a second of sound.</summary>
public sealed class WaveView : Control
{
    private static readonly Pen Line = new(new SolidColorBrush(Color.Parse("#F1EBDD")), 1.3);
    private static readonly Pen Middle = new(new SolidColorBrush(Color.Parse("#343A3F")), 1);

    /// <summary>A tenth of a second.</summary>
    private const int Samples = Speaker.SampleRate / 10;

    public LiveEngine? Engine { get; set; }

    public override void Render(DrawingContext context)
    {
        double height = Bounds.Height, width = Bounds.Width;
        context.DrawLine(Middle, new Point(0, height / 2), new Point(width, height / 2));
        if (Engine == null || width < 10) return;

        float[] wave = Engine.Wave;
        int first = Engine.WaveEnd + wave.Length - Samples;
        int columns = (int)(width / 1.5);
        var shape = new StreamGeometry();
        using (StreamGeometryContext path = shape.Open())
        {
            for (int c = 0; c < columns; c++)
            {
                // Show the lowest and the highest sample of each column, so that no peak gets lost.
                int from = c * Samples / columns, to = Math.Max(from + 1, (c + 1) * Samples / columns);
                float low = 1, high = -1;
                for (int i = from; i < to; i++)
                {
                    float sample = wave[(first + i) % wave.Length];
                    low = Math.Min(low, sample);
                    high = Math.Max(high, sample);
                }
                double x = c * width / columns;
                var top = new Point(x, height / 2 - high * height * 0.48);
                if (c == 0) path.BeginFigure(top, false);
                else path.LineTo(top);
                path.LineTo(new Point(x, height / 2 - low * height * 0.48));
            }
            path.EndFigure(false);
        }
        context.DrawGeometry(null, Line, shape);
    }
}
