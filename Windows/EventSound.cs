using System;
using System.Buffers.Binary;
using System.ComponentModel;
using System.IO;
using System.Media;
using System.Threading.Tasks;

namespace SanctuaryTimers;

internal static class EventSound
{
    internal static void Play(Reminder reminder, int volume)
    {
        if (volume <= 0) return;

        // Keep the WAV stream alive until playback finishes, off the WPF dispatcher.
        _ = Task.Run(() =>
        {
            try
            {
                using var stream = Open(reminder, volume);
                using var player = new SoundPlayer(stream);
                player.PlaySync();
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or Win32Exception or TimeoutException)
            {
                System.Diagnostics.Trace.WriteLine(ex.Message);
            }
        });
    }

    internal static MemoryStream Open(Reminder reminder, int volume)
    {
        string clip = reminder.Kind switch
        {
            EventKind.Helltide => reminder.End ? "HelltideEnd" : "HelltideStart",
            EventKind.WorldBoss => "WorldBoss",
            EventKind.Legion => "Legion",
            _ => throw new ArgumentOutOfRangeException(nameof(reminder))
        };
        using var source = typeof(EventSound).Assembly.GetManifestResourceStream($"SanctuaryTimers.Assets.Sounds.{clip}.wav")
            ?? throw new InvalidDataException($"Missing notification sound: {clip}");
        byte[] data = new byte[source.Length];
        source.ReadExactly(data);
        // All four bundled clips are mono PCM16 WAVs with a canonical 44-byte header.
        if (!data.AsSpan(36, 4).SequenceEqual("data"u8) || BinaryPrimitives.ReadInt16LittleEndian(data.AsSpan(34)) != 16)
            throw new InvalidDataException($"Unexpected sound format: {clip}");
        if (volume != 100)
        {
            for (var i = 44; i < data.Length; i += 2)
            {
                var sample = data.AsSpan(i, 2);
                var value = BinaryPrimitives.ReadInt16LittleEndian(sample);
                BinaryPrimitives.WriteInt16LittleEndian(sample, (short)(value * volume / 100));
            }
        }
        return new MemoryStream(data, writable: false);
    }
}
