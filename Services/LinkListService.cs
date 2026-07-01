using System.IO;
using System.Text;
using Dowloader.App.Models;

namespace Dowloader.App.Services;

public static class LinkListService
{
    public static string ToText(IEnumerable<DownloadItem> items)
    {
        return string.Join(Environment.NewLine, items.Select(item => item.Url).Where(url => !string.IsNullOrWhiteSpace(url)).Distinct(StringComparer.OrdinalIgnoreCase));
    }

    public static int Export(string path, IEnumerable<DownloadItem> items)
    {
        var text = ToText(items);
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
        File.WriteAllText(path, text, Encoding.UTF8);
        return string.IsNullOrWhiteSpace(text) ? 0 : text.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries).Length;
    }

    public static string ImportText(string path)
    {
        return File.ReadAllText(path, Encoding.UTF8);
    }
}
