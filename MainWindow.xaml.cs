using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using Dowloader.App.Models;
using Dowloader.App.Services;
using Microsoft.Win32;

namespace Dowloader.App;

public partial class MainWindow : Window
{
    private readonly DownloadManager _downloadManager = new();
    private readonly SettingsService _settingsService = new();
    private readonly YtDlpService _ytDlpService = new();
    private readonly DiagnosticsExporter _diagnosticsExporter = new();
    private readonly PreflightService _preflightService = new();
    private readonly UiOperationGate _operationGate = new();
    private ICollectionView _downloadsView = null!;
    private AppSettings _settings;

    public MainWindow()
    {
        InitializeComponent();
        _settings = _settingsService.Load();
        _downloadsView = CollectionViewSource.GetDefaultView(_downloadManager.Items);
        _downloadsView.Filter = FilterDownloadItem;
        DownloadsGrid.ItemsSource = _downloadsView;
        LoadSettingsIntoUi();
        StatusTextBlock.Text = _downloadManager.Items.Count == 0
            ? "Ready"
            : $"Restored {_downloadManager.Items.Count} item(s) from the previous session.";
        RefreshQueueSummary();
    }

    private async void CheckTools_Click(object sender, RoutedEventArgs e)
    {
        await RunExclusiveUiOperationAsync(async () =>
        {
            StatusTextBlock.Text = "Checking downloader tools...";
            var health = await _ytDlpService.GetEngineHealthAsync(CancellationToken.None);
            ToolHealthTextBlock.Text =
                $"yt-dlp: {health.YtDlp.Version} ({DescribeToolSource(health.YtDlp)})\n" +
                $"ffmpeg: {health.Ffmpeg.Version} ({DescribeToolSource(health.Ffmpeg)})\n" +
                health.Message;
            StatusTextBlock.Text = "Tool check finished.";
        });
    }

    private async void UpdateYtDlp_Click(object sender, RoutedEventArgs e)
    {
        await RunExclusiveUiOperationAsync(async () =>
        {
            StatusTextBlock.Text = "Updating yt-dlp...";
            try
            {
                var output = await _ytDlpService.UpdateYtDlpAsync(CancellationToken.None);
                ToolHealthTextBlock.Text = string.IsNullOrWhiteSpace(output) ? "yt-dlp update finished." : output.Trim();
                StatusTextBlock.Text = "yt-dlp update finished.";
            }
            catch (Exception ex)
            {
                ToolHealthTextBlock.Text = ex.Message;
                StatusTextBlock.Text = "yt-dlp update failed.";
            }
        });
    }

    private void AddLinks_Click(object sender, RoutedEventArgs e)
    {
        SaveSettingsFromUi();
        var added = _downloadManager.AddUrls(LinksTextBox.Text);
        RefreshFilters();
        StatusTextBlock.Text = added == 0
            ? "No new valid links found."
            : $"Added {added} item(s). {_downloadManager.Items.Count} total in queue.";
        RefreshQueueSummary();
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        SaveSettingsFromUi();
        _downloadManager.ShutdownActiveWork();
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.Text)
            ? DragDropEffects.Copy
            : DragDropEffects.None;
        e.Handled = true;
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        AddDroppedContent(e);
    }

    private void LinksTextBox_Drop(object sender, DragEventArgs e)
    {
        AddDroppedContent(e);
    }

    private async void FetchInfo_Click(object sender, RoutedEventArgs e)
    {
        await RunExclusiveUiOperationAsync(async () =>
        {
            SaveSettingsFromUi();
            StatusTextBlock.Text = "Fetching metadata...";
            await _downloadManager.FetchMetadataForQueuedAsync(_settings);
            RefreshFilters();
            StatusTextBlock.Text = "Metadata refresh finished.";
            RefreshQueueSummary();
        });
    }

    private async void Start_Click(object sender, RoutedEventArgs e)
    {
        await RunExclusiveUiOperationAsync(async () =>
        {
            SaveSettingsFromUi();
            StatusTextBlock.Text = "Running preflight checks...";
            var preflight = await _preflightService.CheckAsync(_settings, CancellationToken.None);
            if (!preflight.IsSuccess)
            {
                StatusTextBlock.Text = preflight.ToStatusMessage();
                return;
            }

            var selected = DownloadsGrid.SelectedItems.Cast<DownloadItem>().ToList();
            var shouldFetchMetadata = selected.Count > 0
                ? selected.Any(item => item.Status is DownloadStatus.Queued or DownloadStatus.Failed)
                : _downloadManager.Items.Any(item => item.Status is DownloadStatus.Queued or DownloadStatus.Failed);

            if (shouldFetchMetadata)
            {
                StatusTextBlock.Text = "Preparing metadata before download...";
                if (selected.Count > 0)
                {
                    await _downloadManager.FetchMetadataForItemsAsync(selected, _settings);
                }
                else
                {
                    await _downloadManager.FetchMetadataForQueuedAsync(_settings);
                }
            }

            StatusTextBlock.Text = "Downloads running...";
            await _downloadManager.StartSelectedOrReadyAsync(selected, _settings);
            RefreshFilters();
            StatusTextBlock.Text = "Download run finished.";
            RefreshQueueSummary();
        });
    }

    private void Pause_Click(object sender, RoutedEventArgs e)
    {
        _downloadManager.Pause(GetSelectedOrAllActive());
        RefreshFilters();
        StatusTextBlock.Text = "Selected downloads paused.";
        RefreshQueueSummary();
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        _downloadManager.Stop(GetSelectedOrAllActive());
        RefreshFilters();
        StatusTextBlock.Text = "Selected downloads stopped.";
        RefreshQueueSummary();
    }

    private void ClearFinished_Click(object sender, RoutedEventArgs e)
    {
        _downloadManager.RemoveCompletedOrSkipped();
        RefreshFilters();
        StatusTextBlock.Text = "Finished items cleared.";
        RefreshQueueSummary();
    }

    private void Retry_Click(object sender, RoutedEventArgs e)
    {
        _downloadManager.Retry(GetSelectedOrAllRetryable());
        RefreshFilters();
        StatusTextBlock.Text = "Selected items queued for retry.";
        RefreshQueueSummary();
    }

    private void RemoveSelected_Click(object sender, RoutedEventArgs e)
    {
        var removed = _downloadManager.Remove(GetSelectedItems());
        RefreshFilters();
        StatusTextBlock.Text = removed == 0
            ? "No removable selected items."
            : $"Removed {removed} selected item(s).";
        RefreshQueueSummary();
    }

    private void ClearQueue_Click(object sender, RoutedEventArgs e)
    {
        var removed = _downloadManager.ClearAllStopped();
        RefreshFilters();
        StatusTextBlock.Text = removed == 0
            ? "No stopped queue items to clear."
            : $"Cleared {removed} queue item(s). Active downloads were kept; metadata fetches were stopped.";
        RefreshQueueSummary();
    }

    private void CopyUrl_Click(object sender, RoutedEventArgs e)
    {
        var urls = GetSelectedItems().Select(item => item.Url).ToList();
        if (urls.Count == 0)
        {
            StatusTextBlock.Text = "Select one or more items to copy URLs.";
            return;
        }

        Clipboard.SetText(string.Join(Environment.NewLine, urls));
        StatusTextBlock.Text = $"Copied {urls.Count} URL(s).";
    }

    private void OpenUrl_Click(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault();
        if (item is null)
        {
            StatusTextBlock.Text = "Select an item to open its source URL.";
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = item.Url,
            UseShellExecute = true
        });
        StatusTextBlock.Text = "Opened source URL.";
    }

    private void OpenDownloadedFile_Click(object sender, RoutedEventArgs e)
    {
        var item = GetSelectedItems().FirstOrDefault(item => File.Exists(item.OutputPath));
        if (item is null)
        {
            StatusTextBlock.Text = "No selected item has a downloaded file path that exists.";
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = item.OutputPath,
            UseShellExecute = true
        });
        StatusTextBlock.Text = "Opened downloaded file.";
    }

    private void OpenDownloadFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = GetSelectedItems()
            .Select(item => GetExistingOutputFolder(item.OutputPath))
            .FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));

        if (string.IsNullOrWhiteSpace(folder))
        {
            StatusTextBlock.Text = "No selected item has a downloaded folder that exists.";
            return;
        }

        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = folder,
            UseShellExecute = true
        });
        StatusTextBlock.Text = "Opened download folder.";
    }

    private void ImportLinks_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Import links",
            Filter = "Link files (*.txt;*.csv)|*.txt;*.csv|All files (*.*)|*.*"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var text = LinkListService.ImportText(dialog.FileName);
            LinksTextBox.Text = string.IsNullOrWhiteSpace(LinksTextBox.Text)
                ? text
                : $"{LinksTextBox.Text}{Environment.NewLine}{text}";
            var added = _downloadManager.AddUrls(text);
            RefreshFilters();
            StatusTextBlock.Text = added == 0 ? "No new valid links found in imported file." : $"Imported {added} new link(s).";
            RefreshQueueSummary();
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Import failed: {ex.Message}";
        }
    }

    private void ExportLinks_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export links",
            Filter = "Text file (*.txt)|*.txt|CSV file (*.csv)|*.csv",
            FileName = "dowloader-links.txt"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var items = GetSelectedItems();
            var exportItems = items.Count > 0 ? items : _downloadManager.Items.ToList();
            var count = LinkListService.Export(dialog.FileName, exportItems);
            StatusTextBlock.Text = count == 0 ? "No links to export." : $"Exported {count} link(s).";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Export failed: {ex.Message}";
        }
    }

    private void DownloadsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        RefreshQueueSummary();
    }

    private void BrowseOutput_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose output folder",
            InitialDirectory = Directory.Exists(OutputFolderTextBox.Text) ? OutputFolderTextBox.Text : _settings.OutputFolder
        };

        if (dialog.ShowDialog(this) == true)
        {
            OutputFolderTextBox.Text = dialog.FolderName;
            SaveSettingsFromUi();
        }
    }

    private void OpenOutput_Click(object sender, RoutedEventArgs e)
    {
        SaveSettingsFromUi();
        Directory.CreateDirectory(_settings.OutputFolder);
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = _settings.OutputFolder,
            UseShellExecute = true
        });
    }

    private void OpenAppData_Click(object sender, RoutedEventArgs e)
    {
        var appDataFolder = AppPaths.GetAppDataFolder();
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = appDataFolder,
            UseShellExecute = true
        });
        StatusTextBlock.Text = "Opened app data folder.";
    }

    private void BrowseCookies_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose cookies file",
            Filter = "Cookies files (*.txt)|*.txt|All files (*.*)|*.*",
            InitialDirectory = File.Exists(CookiesFileTextBox.Text)
                ? Path.GetDirectoryName(CookiesFileTextBox.Text)
                : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        if (dialog.ShowDialog(this) == true)
        {
            CookiesFileTextBox.Text = dialog.FileName;
            SaveSettingsFromUi();
        }
    }

    private void ClearCookies_Click(object sender, RoutedEventArgs e)
    {
        CookiesFileTextBox.Text = string.Empty;
        SaveSettingsFromUi();
        StatusTextBlock.Text = "Cookies file cleared.";
    }

    private void ExportDiagnostics_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Choose diagnostics export folder",
            InitialDirectory = Directory.Exists(OutputFolderTextBox.Text) ? OutputFolderTextBox.Text : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        try
        {
            var bundlePath = _diagnosticsExporter.Export(dialog.FolderName);
            StatusTextBlock.Text = $"Exported diagnostics: {bundlePath}";
        }
        catch (Exception ex)
        {
            StatusTextBlock.Text = $"Diagnostics export failed: {ex.Message}";
        }
    }

    private IEnumerable<DownloadItem> GetSelectedOrAllActive()
    {
        var selected = DownloadsGrid.SelectedItems.Cast<DownloadItem>().ToList();
        return selected.Count > 0
            ? selected
            : _downloadManager.Items.Where(item => item.Status == DownloadStatus.Downloading).ToList();
    }

    private IReadOnlyList<DownloadItem> GetSelectedItems()
    {
        return DownloadsGrid.SelectedItems.Cast<DownloadItem>().ToList();
    }

    private IEnumerable<DownloadItem> GetSelectedOrAllRetryable()
    {
        var selected = DownloadsGrid.SelectedItems.Cast<DownloadItem>().ToList();
        return selected.Count > 0
            ? selected
            : _downloadManager.Items.Where(item => item.Status is DownloadStatus.Failed or DownloadStatus.Skipped or DownloadStatus.Stopped).ToList();
    }

    private void LoadSettingsIntoUi()
    {
        OutputFolderTextBox.Text = _settings.OutputFolder;
        MaxDurationTextBox.Text = _settings.MaxDurationMinutes.ToString();
        ConcurrentTextBox.Text = _settings.MaxConcurrentDownloads.ToString();
        CacheHoursTextBox.Text = _settings.MetadataCacheHours.ToString();
        SpeedLimitTextBox.Text = _settings.SpeedLimitMbps.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        MaxFileSizeTextBox.Text = _settings.MaxFileSizeGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        MinimumFreeSpaceTextBox.Text = _settings.MinimumFreeSpaceGb.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
        AllowPlaylistsCheckBox.IsChecked = _settings.AllowPlaylists;
        UseDownloadArchiveCheckBox.IsChecked = _settings.UseDownloadArchive;
        CookiesFileTextBox.Text = _settings.CookiesFilePath;
        SelectComboBoxItem(QualityComboBox, DownloadFormatOptions.Normalize(_settings.PreferredQuality));
    }

    private void SaveSettingsFromUi()
    {
        _settings.OutputFolder = string.IsNullOrWhiteSpace(OutputFolderTextBox.Text)
            ? _settings.OutputFolder
            : OutputFolderTextBox.Text.Trim();
        _settings.MaxDurationMinutes = SettingsNormalizer.ParseBoundedInt(MaxDurationTextBox.Text, _settings.MaxDurationMinutes, 1, SettingsNormalizer.MaxDurationMinutes);
        _settings.MaxConcurrentDownloads = SettingsNormalizer.ParseBoundedInt(ConcurrentTextBox.Text, _settings.MaxConcurrentDownloads, 1, SettingsNormalizer.MaxConcurrentDownloads);
        _settings.MetadataCacheHours = SettingsNormalizer.ParseBoundedInt(CacheHoursTextBox.Text, _settings.MetadataCacheHours, 1, SettingsNormalizer.MaxMetadataCacheHours);
        _settings.PreferredQuality = DownloadFormatOptions.Normalize(GetSelectedComboText(QualityComboBox));
        _settings.SpeedLimitMbps = SpeedLimitOptions.ParseMbps(SpeedLimitTextBox.Text, _settings.SpeedLimitMbps);
        _settings.MaxFileSizeGb = FileSizeLimitOptions.ParseGb(MaxFileSizeTextBox.Text, _settings.MaxFileSizeGb);
        _settings.MinimumFreeSpaceGb = FreeSpaceOptions.ParseGb(MinimumFreeSpaceTextBox.Text, _settings.MinimumFreeSpaceGb);
        _settings.AllowPlaylists = AllowPlaylistsCheckBox.IsChecked == true;
        _settings.UseDownloadArchive = UseDownloadArchiveCheckBox.IsChecked == true;
        _settings.CookiesFilePath = CookiesFileTextBox.Text;
        _settings = SettingsNormalizer.Normalize(_settings);
        _settingsService.Save(_settings);
    }

    private static string GetSelectedComboText(ComboBox comboBox)
    {
        return comboBox.SelectedItem is ComboBoxItem item ? item.Content?.ToString() ?? string.Empty : string.Empty;
    }

    private static void SelectComboBoxItem(ComboBox comboBox, string value)
    {
        foreach (var item in comboBox.Items.OfType<ComboBoxItem>())
        {
            if (string.Equals(item.Content?.ToString(), value, StringComparison.OrdinalIgnoreCase))
            {
                comboBox.SelectedItem = item;
                return;
            }
        }

        comboBox.SelectedIndex = 0;
    }

    private static string DescribeToolSource(EngineToolStatus status)
    {
        if (!status.IsAvailable)
        {
            return "missing";
        }

        return status.IsBundled ? $"bundled: {status.ExecutablePath}" : $"PATH: {status.ExecutablePath}";
    }

    private void AddDroppedContent(DragEventArgs e)
    {
        var text = ReadDroppedText(e);
        if (string.IsNullOrWhiteSpace(text))
        {
            StatusTextBlock.Text = "Drop text, .txt, or .csv files containing links.";
            return;
        }

        LinksTextBox.Text = string.IsNullOrWhiteSpace(LinksTextBox.Text)
            ? text
            : $"{LinksTextBox.Text}{Environment.NewLine}{text}";
        var added = _downloadManager.AddUrls(text);
        RefreshFilters();
        StatusTextBlock.Text = added == 0
            ? "No new valid links found in dropped content."
            : $"Added {added} dropped item(s).";
        RefreshQueueSummary();
    }

    private static string ReadDroppedText(DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.Text))
        {
            return e.Data.GetData(DataFormats.Text) as string ?? string.Empty;
        }

        if (!e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            return string.Empty;
        }

        var files = e.Data.GetData(DataFormats.FileDrop) as string[] ?? [];
        var supportedFiles = files.Where(file =>
            string.Equals(Path.GetExtension(file), ".txt", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(Path.GetExtension(file), ".csv", StringComparison.OrdinalIgnoreCase));

        return string.Join(Environment.NewLine, supportedFiles.Select(File.ReadAllText));
    }

    private static string GetExistingOutputFolder(string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            return string.Empty;
        }

        if (Directory.Exists(outputPath))
        {
            return outputPath;
        }

        var folder = Path.GetDirectoryName(outputPath);
        return !string.IsNullOrWhiteSpace(folder) && Directory.Exists(folder) ? folder : string.Empty;
    }

    private void RefreshQueueSummary()
    {
        if (QueueSummaryTextBlock is null || DownloadsGrid is null)
        {
            return;
        }

        var summary = _downloadManager.GetSummary();
        var selected = DownloadsGrid.SelectedItems.Count;
        QueueSummaryTextBlock.Text = selected == 0
            ? summary.ToString()
            : $"{summary} | Selected {selected}";
    }

    private void Filter_Changed(object sender, RoutedEventArgs e)
    {
        RefreshFilters();
    }

    private void ResetFilters_Click(object sender, RoutedEventArgs e)
    {
        SearchTextBox.Text = string.Empty;
        StatusFilterComboBox.SelectedIndex = 0;
        RefreshFilters();
    }

    private bool FilterDownloadItem(object value)
    {
        return value is DownloadItem item && GetCurrentFilter().Matches(item);
    }

    private QueueFilter GetCurrentFilter()
    {
        var status = StatusFilterComboBox.SelectedItem is ComboBoxItem item
            ? item.Content?.ToString() ?? "All"
            : "All";

        return new QueueFilter
        {
            SearchText = SearchTextBox?.Text ?? string.Empty,
            Status = status
        };
    }

    private void RefreshFilters()
    {
        if (_downloadsView is not null)
        {
            _downloadsView.Refresh();
        }

        RefreshQueueSummary();
    }

    private async Task RunExclusiveUiOperationAsync(Func<Task> operation)
    {
        using var lease = _operationGate.TryEnter();
        if (lease is null)
        {
            StatusTextBlock.Text = "Another operation is already running.";
            return;
        }

        await operation();
    }
}
