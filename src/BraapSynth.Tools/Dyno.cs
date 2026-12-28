namespace BraapSynth.Tools;

/// <summary>A test bench: how strong is this engine at each speed?</summary>
public static class Dyno
{
    public readonly record struct Point(float Rpm, float TorqueNm, float PowerPs);

    public static Point[] Run(EnginePreset preset, int points = 10)
    {
        float lowest = MathF.Ceiling(preset.idleRpm * 1.6f / 500) * 500;
        float highest = preset.redlineRpm;
        var result = new Point[points];
        Parallel.For(0, points, i =>
        {
            float rpm = lowest + (highest - lowest) * i / (points - 1);
            var engine = new EngineSound(preset, Rides.SampleRate);
            engine.Follow(rpm, 1);
            var buffer = new float[Rides.SampleRate / 10];
            for (int k = 0; k < 15; k++) engine.Render(buffer, 0, buffer.Length);
            // Average over one more second.
            double torque = 0;
            for (int k = 0; k < 10; k++)
            {
                engine.Render(buffer, 0, buffer.Length);
                torque += engine.Torque / 10;
            }
            result[i] = new Point(rpm, (float)torque, (float)(torque * rpm * Math.PI / 30 / 735.5));
        });
        return result;
    }
}
