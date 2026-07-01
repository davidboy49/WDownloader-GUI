using System.IO;

namespace Dowloader.App.Services;

public sealed class EngineLocator
{
    private readonly string _baseDirectory;

    public EngineLocator() : this(AppContext.BaseDirectory)
    {
    }

    public EngineLocator(string baseDirectory)
    {
        _baseDirectory = baseDirectory;
    }

    public string ResolveYtDlpPath()
    {
        return ResolveExecutable("yt-dlp.exe");
    }

    public string ResolveBundledYtDlpPath()
    {
        return ResolveBundledExecutable("yt-dlp.exe");
    }

    public string ResolveFfmpegPath()
    {
        return ResolveExecutable("ffmpeg.exe");
    }

    public bool IsBundled(string executablePath)
    {
        return Path.IsPathFullyQualified(executablePath) &&
               executablePath.StartsWith(Path.Combine(_baseDirectory, "Tools"), StringComparison.OrdinalIgnoreCase);
    }

    private string ResolveExecutable(string fileName)
    {
        var candidates = new[]
        {
            ResolveBundledExecutable(fileName),
            Path.Combine(_baseDirectory, fileName)
        };

        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        return Path.GetFileNameWithoutExtension(fileName);
    }

    private string ResolveBundledExecutable(string fileName)
    {
        return Path.Combine(_baseDirectory, "Tools", fileName);
    }
}
