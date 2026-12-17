using System;
using System.IO;
using System.Media;

namespace SanctuaryTimers;

internal sealed class EventSound : IDisposable
{
    private readonly SoundPlayer player = new();

    internal void Play(EventKind kind, int volume)
    {
        if (volume <= 0) return;
        // Synthesize a short two-note chime only when it is requested.
        var (first, second) = kind switch
        {
            EventKind.Helltide => (440, 330),
            EventKind.WorldBoss => (294, 440),
            _ => (659, 784)
        };
        const int rate = 22050;
        const int count = rate * 3 / 5;
        var stream = new MemoryStream();
        using (var wav = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true))
        {
            wav.Write("RIFF"u8);
            wav.Write(36 + count * 2);
            wav.Write("WAVEfmt "u8);
            wav.Write(16);
            wav.Write((short)1);
            wav.Write((short)1);
            wav.Write(rate);
            wav.Write(rate * 2);
            wav.Write((short)2);
            wav.Write((short)16);
            wav.Write("data"u8);
            wav.Write(count * 2);
            for (var i = 0; i < count; i++)
            {
                double time = (double)i / rate;
                double sample = Tone(first, time) + Tone(second, time - .155);
                wav.Write((short)(sample * 135 * volume));
            }
        }
        stream.Position = 0;
        try
        {
            player.Stop();
            player.Stream?.Dispose();
            player.Stream = stream;
            player.Play();
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or TimeoutException) { }
    }

    private static double Tone(int hz, double time) => time < 0 ? 0 :
        Math.Sin(Math.Tau * hz * time) * Math.Min(1, time * 100) * Math.Exp(-12 * time);

    public void Dispose()
    {
        player.Stop();
        player.Stream?.Dispose();
        player.Dispose();
    }
}
