using MonoClip.Core;
namespace MonoClip.Windows.Share;

// MP4 of a clip that fits into a Discord upload, for "Copy". A clip that already fits is only rewritten as MP4
// with the chosen audio track (lossless, the playback mix by default); a larger one is compressed like the share's embed copy.
internal static class ClipCopy
{
    public const long MaxBytes = 20_000_000;
    const int Attempts = 4;
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MonoClip", "copy");

    // Returns the file to put on the clipboard. It has to stay until it is pasted, so it is only removed by the next copy.
    public static string Create(string clip, ClipEdit? edit, string? folder = null, long max = MaxBytes)
    {
        folder ??= Root; Directory.CreateDirectory(folder);
        foreach (var old in Directory.EnumerateFiles(folder))
            try { File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        var target = Path.Combine(folder, Path.GetFileNameWithoutExtension(clip) + ".mp4");
        var full = target + ".full.mp4";
        try
        {
            if (edit == null) { var media = ClipTrim.Probe(clip); edit = new(TimeSpan.Zero, media.Duration, ClipAudio.DefaultTrack(media.AudioTracks)); }
            ClipTrim.Create(clip, full, edit);
            long size = new FileInfo(full).Length;
            if (size <= max) { File.Move(full, target, true); return target; }
            var duration = (Mp4Info.Read(full) ?? throw new InvalidDataException("The clip could not be read.")).Duration;
            // The encoder only aims at the budget: when it overshoots, ask for proportionally less.
            long budget = max * 9 / 10;
            for (int i = 0; i < Attempts; i++)
            {
                ClipEmbedCopy.Create(full, target, duration, budget);
                size = new FileInfo(target).Length;
                if (size <= max) return target;
                budget = budget * max / size * 9 / 10;
            }
            File.Delete(target);
            throw new InvalidOperationException("The clip is too long to fit into 20 MB. Trim it in Export clip.");
        }
        finally { File.Delete(full); }
    }
}
