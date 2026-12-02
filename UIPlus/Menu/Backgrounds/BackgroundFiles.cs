using System.IO;
using System.Threading;
using BepInEx;

namespace UIPlus.Menu;

internal static class BackgroundFiles
{
    internal const string RelativeDirectory = BackgroundPlayback.PlayerRelativeDirectory;

    private static string PlayerDirectory => BackgroundPlayback.PlayerDirectory(Paths.ConfigPath);
    private static string PluginDirectory => BackgroundPlayback.BundledDirectory(Paths.PluginPath);

    internal static string EnsureDirectory()
    {
        string directory = PlayerDirectory;
        Directory.CreateDirectory(directory);
        string readme = Path.Combine(directory, "README.txt");
        try
        {
            using var output = new StreamWriter(new FileStream(readme, FileMode.CreateNew, FileAccess.Write));
            output.WriteLine("Drop PNG, JPG, JPEG, MP4 or WebM files here for UI Plus menu backgrounds.");
            output.WriteLine("This config folder survives mod manager updates, which replace the plugin folder.");
            output.WriteLine("Your media replaces the bundled playlist. With no media here, UI Plus uses the plugin Backgrounds folder; with neither, it uses stock art.");
            output.WriteLine("For best video compatibility use H.264/AAC MP4.");
        }
        catch (IOException) when (File.Exists(readme)) { } // A user file always wins.
        return directory;
    }

    internal static string[] Scan(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        EnsureDirectory();
        token.ThrowIfCancellationRequested();
        return FindFiles();
    }

    internal static string[] FindFiles() =>
        BackgroundPlayback.SelectFiles(ReadDirectory(PlayerDirectory), ReadDirectory(PluginDirectory));

    private static string[] ReadDirectory(string directory)
    {
        try { return Directory.GetFiles(directory); }
        catch (DirectoryNotFoundException) { return System.Array.Empty<string>(); }
    }

    internal static byte[] ReadImage(string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        long length = stream.Length;
        if (!BackgroundPlayback.ImageFileAllowed(length))
            throw new InvalidDataException("Image must be nonempty and at most 64 MB on disk.");
        var bytes = new byte[(int)length];
        int offset = 0;
        while (offset < bytes.Length)
        {
            token.ThrowIfCancellationRequested();
            int count = stream.Read(bytes, offset, System.Math.Min(256 * 1024, bytes.Length - offset));
            if (count == 0) throw new EndOfStreamException("The image file ended while it was being read.");
            offset += count;
        }
        var (width, height) = BackgroundPlayback.ImageDimensions(bytes);
        if (!BackgroundPlayback.ImageDimensionsAllowed(width, height))
            throw new InvalidDataException("Image has an invalid PNG/JPEG header or exceeds 8192 pixels on one side.");
        return bytes;
    }
}
