using System.Buffers.Binary;
using System.IO;
using System.Runtime.InteropServices;
using DeskMate.Core;

namespace DeskMate.App.Services;

internal sealed partial class SoundPlayer(string folder)
{
    private const uint Async = 1, NoDefault = 2, Memory = 4;
    private readonly Dictionary<Sound, byte[]?> sounds = [];

    public void Play(Sound s)
    {
        if (!sounds.TryGetValue(s, out var data)) sounds[s] = data = Load(Path.Combine(folder, s.ToString().ToLowerInvariant() + ".wav"));
        if (data is not null) PlaySound(in data[0], 0, Async | NoDefault | Memory);
    }

    /// <summary>
    /// Makes the sound quieter by changing the samples, because PlaySound has no volume. The array never moves in memory:
    /// Windows reads it while the sound plays.
    /// </summary>
    internal static byte[]? Load(string file)
    {
        try
        {
            var read = File.ReadAllBytes(file);
            var data = GC.AllocateUninitializedArray<byte>(read.Length, pinned: true);
            read.CopyTo(data, 0);
            for (var at = 12; at + 8 <= data.Length;)
            {
                int size = BinaryPrimitives.ReadInt32LittleEndian(data.AsSpan(at + 4)), end = Math.Min(at + 8 + size, data.Length);
                if (data.AsSpan(at, 4).SequenceEqual("data"u8))
                {
                    foreach (ref var x in MemoryMarshal.Cast<byte, short>(data.AsSpan((at + 8)..end))) x = (short)(x * 0.35);
                    return data;
                }
                if (size < 0) return null;
                at = end + (size & 1);
            }
            return null;
        }
        catch (IOException) { return null; }
    }

    [LibraryImport("winmm", EntryPoint = "PlaySoundW")] [return: MarshalAs(UnmanagedType.Bool)] private static partial bool PlaySound(in byte sound, nint module, uint flags);
}
