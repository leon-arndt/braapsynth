using System.Text;

namespace BraapSynth.Tools;

/// <summary>Writes and reads WAV files.</summary>
public static class WavFile
{
    /// <summary>Writes one channel with 16 bits.</summary>
    public static void Write(string path, float[] samples, int sampleRate)
    {
        using FileStream file = File.Create(path);
        Write(file, samples, sampleRate);
    }

    /// <summary>The same, into any stream. The stream stays open.</summary>
    public static void Write(Stream stream, float[] samples, int sampleRate)
    {
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: true);
        int bytes = samples.Length * 2;
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + bytes);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);              // plain numbers, not compressed
        writer.Write((short)1);              // one channel
        writer.Write(sampleRate);
        writer.Write(sampleRate * 2);        // bytes per second
        writer.Write((short)2);              // bytes per sample
        writer.Write((short)16);             // bits per sample
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(bytes);
        foreach (float sample in samples)
            writer.Write((short)Math.Round(Math.Clamp(sample, -1f, 1f) * 32767));
    }

    /// <summary>Reads a WAV file with 16, 24, or 32 bits and mixes all channels into one.</summary>
    public static (float[] Samples, int SampleRate) Read(string path)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        if (new string(reader.ReadChars(4)) != "RIFF") throw new InvalidDataException("This is not a WAV file.");
        reader.ReadInt32();
        reader.ReadChars(4);
        int format = 0, channels = 0, rate = 0, bits = 0;
        while (reader.BaseStream.Position + 8 <= reader.BaseStream.Length)
        {
            string chunk = new(reader.ReadChars(4));
            uint size = reader.ReadUInt32();
            long next = reader.BaseStream.Position + size + size % 2;
            if (chunk == "fmt ")
            {
                format = reader.ReadUInt16();
                channels = reader.ReadUInt16();
                rate = reader.ReadInt32();
                reader.ReadInt32();
                reader.ReadUInt16();
                bits = reader.ReadUInt16();
                if (format == 0xFFFE && size >= 26)
                {
                    reader.ReadBytes(8);
                    format = reader.ReadUInt16();
                }
            }
            else if (chunk == "data" && channels > 0)
            {
                long available = Math.Min(size, reader.BaseStream.Length - reader.BaseStream.Position);
                int frames = (int)(available / (bits / 8 * channels));
                var samples = new float[frames];
                for (int i = 0; i < frames; i++)
                {
                    double sum = 0;
                    for (int c = 0; c < channels; c++) sum += ReadSample(reader, format, bits);
                    samples[i] = (float)(sum / channels);
                }
                return (samples, rate);
            }
            reader.BaseStream.Position = next;
        }
        throw new InvalidDataException("This WAV file has no sound in it.");
    }

    private static double ReadSample(BinaryReader reader, int format, int bits) => (format, bits) switch
    {
        (1, 16) => reader.ReadInt16() / 32768.0,
        (1, 24) => (reader.ReadByte() | reader.ReadByte() << 8 | reader.ReadSByte() << 16) / 8388608.0,
        (1, 32) => reader.ReadInt32() / 2147483648.0,
        (3, 32) => reader.ReadSingle(),
        _ => throw new InvalidDataException($"WAV files with {bits} bits in format {format} are not supported."),
    };
}
