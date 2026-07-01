using Dowloader.App.Models;
using Dowloader.App.Services;

AppPaths.UseOverrideFolder(Path.Combine(Path.GetTempPath(), "Dowloader.Tests", "AppData", Guid.NewGuid().ToString("N")));

var tests = new (string Name, Action Test)[]
{
    ("URL parser extracts unique HTTP links", UrlParserExtractsUniqueLinks),
    ("Download item clamps progress", DownloadItemClampsProgress),
    ("Duration text is stable", DurationTextIsStable),
    ("File size formatter is stable", FileSizeFormatterIsStable),
    ("Queue store round-trips snapshots", QueueStoreRoundTripsSnapshots),
    ("Download manager summarizes and removes queue items", DownloadManagerSummarizesAndRemovesQueueItems),
    ("Queue filter matches status and search text", QueueFilterMatchesStatusAndSearchText),
    ("Download format options map quality labels", DownloadFormatOptionsMapQualityLabels),
    ("Speed limit options normalize yt-dlp rates", SpeedLimitOptionsNormalizeYtDlpRates),
    ("File size limit options normalize GB values", FileSizeLimitOptionsNormalizeGbValues),
    ("Free space options normalize GB values", FreeSpaceOptionsNormalizeGbValues),
    ("Queue save throttle limits passive writes", QueueSaveThrottleLimitsPassiveWrites),
    ("UI operation gate prevents re-entry", UiOperationGatePreventsReEntry),
    ("Engine locator prefers bundled tools", EngineLocatorPrefersBundledTools),
    ("YtDlp arguments protect against accidental playlists", YtDlpArgumentsProtectAgainstAccidentalPlaylists),
    ("YtDlp output path parser handles common lines", YtDlpOutputPathParserHandlesCommonLines),
    ("Metadata cache prunes old entries", MetadataCachePrunesOldEntries),
    ("Download event log rotates when oversized", DownloadEventLogRotatesWhenOversized),
    ("Diagnostics exporter creates support bundle", DiagnosticsExporterCreatesSupportBundle),
    ("Thumbnail cache creates stable local paths", ThumbnailCacheCreatesStableLocalPaths),
    ("Thumbnail cache prunes old files", ThumbnailCachePrunesOldFiles),
    ("Link list service exports distinct URLs", LinkListServiceExportsDistinctUrls),
    ("Preflight validates writable output folders", PreflightValidatesWritableOutputFolders),
    ("Preflight validates minimum free space", PreflightValidatesMinimumFreeSpace),
    ("Preflight validates optional cookies file", PreflightValidatesOptionalCookiesFile),
    ("Download manager skips estimated oversized items", DownloadManagerSkipsEstimatedOversizedItems),
    ("Download manager shuts down active work", DownloadManagerShutsDownActiveWork),
    ("Download manager scopes metadata targets", DownloadManagerScopesMetadataTargets),
    ("Download manager cancels metadata fetch state", DownloadManagerCancelsMetadataFetchState),
    ("Download manager clears fetching rows cleanly", DownloadManagerClearsFetchingRowsCleanly),
    ("Download manager removes fetching rows cleanly", DownloadManagerRemovesFetchingRowsCleanly),
    ("Settings service backs up and quarantines settings", SettingsServiceBacksUpAndQuarantinesSettings),
    ("Settings normalizer clamps invalid settings", SettingsNormalizerClampsInvalidSettings)
};

foreach (var test in tests)
{
    test.Test();
    Console.WriteLine($"PASS {test.Name}");
}

static void UrlParserExtractsUniqueLinks()
{
    var urls = UrlParser.ExtractDistinctUrls("""
        https://www.youtube.com/watch?v=abc123,
        https://www.youtube.com/watch?v=abc123
        https://www.tiktok.com/@demo/video/12345.
        not-a-url
        """);

    Assert(urls.Count == 2, $"Expected 2 URLs, got {urls.Count}.");
    Assert(urls[0] == "https://www.youtube.com/watch?v=abc123", "Unexpected YouTube URL parsing.");
    Assert(urls[1] == "https://www.tiktok.com/@demo/video/12345", "Unexpected TikTok URL parsing.");
}

static void DownloadItemClampsProgress()
{
    var item = new DownloadItem("https://example.com/video");
    item.Progress = 150;
    Assert(item.Progress == 100, "Progress should clamp to 100.");
    item.Progress = -10;
    Assert(item.Progress == 0, "Progress should clamp to 0.");
}

static void DurationTextIsStable()
{
    var item = new DownloadItem("https://example.com/video")
    {
        Duration = TimeSpan.FromSeconds(3723)
    };

    Assert(item.DurationText == "01:02:03", $"Unexpected duration text: {item.DurationText}");
}

static void FileSizeFormatterIsStable()
{
    Assert(FileSizeFormatter.Format(null) == "-", "Missing file size should render as dash.");
    Assert(FileSizeFormatter.Format(512) == "512 B", "Byte file size should render without decimals.");
    Assert(FileSizeFormatter.Format(1_572_864) == "1.5 MB", "Megabyte file size should render with compact units.");
    Assert(FileSizeFormatter.Format(3L * 1024 * 1024 * 1024) == "3 GB", "Gigabyte file size should render with compact units.");
}

static void QueueStoreRoundTripsSnapshots()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var queuePath = Path.Combine(tempFolder, "queue.json");
    var store = new QueueStore(queuePath);
    var item = new DownloadItem("https://example.com/video")
    {
        Title = "Demo",
        Platform = "Example",
        ThumbnailUrl = "https://example.com/thumb.jpg",
        Duration = TimeSpan.FromSeconds(61),
        EstimatedFileSizeBytes = 1_572_864,
        Status = DownloadStatus.Downloading,
        Progress = 42,
        Speed = "1MiB/s",
        Eta = "00:10",
        Message = "Downloading",
        AttemptCount = 3,
        LastError = "Previous failure",
        OutputPath = "C:\\Downloads\\Demo.mp4"
    };

    store.Save([item]);
    var restored = store.Load();

    Assert(restored.Count == 1, $"Expected 1 restored item, got {restored.Count}.");
    Assert(restored[0].Url == item.Url, "URL did not round-trip.");
    Assert(restored[0].Title == "Demo", "Title did not round-trip.");
    Assert(restored[0].Status == DownloadStatus.Stopped, "Active download should restore as stopped.");
    Assert(restored[0].DurationText == "00:01:01", "Duration did not round-trip.");
    Assert(restored[0].EstimatedSizeText == "1.5 MB", "Estimated file size did not round-trip.");
    Assert(restored[0].AttemptCount == 3, "Attempt count did not round-trip.");
    Assert(restored[0].LastError == "Previous failure", "Last error did not round-trip.");
    Assert(restored[0].OutputPath == "C:\\Downloads\\Demo.mp4", "Output path did not round-trip.");
}

static void DownloadManagerSummarizesAndRemovesQueueItems()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var manager = new DownloadManager(
        new QueueStore(Path.Combine(tempFolder, "queue.json")),
        new DownloadEventLog(Path.Combine(tempFolder, "events.jsonl")));

    var added = manager.AddUrls("""
        https://example.com/one
        https://example.com/two
        https://example.com/one
        """);
    var summary = manager.GetSummary();

    Assert(added == 2, $"Expected 2 added URLs, got {added}.");
    Assert(summary.Total == 2, $"Expected 2 total items, got {summary.Total}.");
    Assert(summary.Queued == 2, $"Expected 2 queued items, got {summary.Queued}.");

    var first = manager.Items[0];
    first.Status = DownloadStatus.Downloading;
    first.EstimatedFileSizeBytes = 1024;
    var removed = manager.Remove(manager.Items.ToList());
    summary = manager.GetSummary();

    Assert(removed == 1, $"Expected 1 removable item, got {removed}.");
    Assert(summary.Total == 1, $"Expected 1 remaining item, got {summary.Total}.");
    Assert(summary.Active == 1, $"Expected active item to remain, got active count {summary.Active}.");
    Assert(summary.EstimatedBytes == 1024, "Summary should include estimated bytes for remaining items.");
    Assert(summary.ToString().Contains("Est. 1 KB"), "Summary text should include estimated size.");
}

static void QueueFilterMatchesStatusAndSearchText()
{
    var item = new DownloadItem("https://youtube.com/watch?v=abc")
    {
        Title = "Travel Video",
        Platform = "Youtube",
        Status = DownloadStatus.Ready,
        Message = "Ready"
    };

    Assert(new QueueFilter { Status = "All", SearchText = "travel" }.Matches(item), "Search should match title.");
    Assert(new QueueFilter { Status = "Ready", SearchText = "youtube" }.Matches(item), "Search should match platform with status.");
    Assert(!new QueueFilter { Status = "Failed", SearchText = "youtube" }.Matches(item), "Wrong status should not match.");
    item.Status = DownloadStatus.Downloading;
    Assert(new QueueFilter { Status = "Active" }.Matches(item), "Active filter should match downloading.");
}

static void DownloadFormatOptionsMapQualityLabels()
{
    Assert(DownloadFormatOptions.Normalize("bad") == "Best", "Unknown quality should normalize to Best.");
    Assert(DownloadFormatOptions.ToYtDlpFormat("Best") == "bv*+ba/best", "Best format mapping changed.");
    Assert(DownloadFormatOptions.ToYtDlpFormat("720p").Contains("height<=720"), "720p should cap height.");
    Assert(DownloadFormatOptions.ToYtDlpFormat("Audio only") == "bestaudio/best", "Audio format mapping changed.");
}

static void SpeedLimitOptionsNormalizeYtDlpRates()
{
    Assert(SpeedLimitOptions.ToYtDlpRate(0) == string.Empty, "Zero speed limit should be unlimited.");
    Assert(SpeedLimitOptions.ToYtDlpRate(-1) == string.Empty, "Negative speed limit should be unlimited.");
    Assert(SpeedLimitOptions.ToYtDlpRate(2.5) == "2.5M", "Speed limit should map to yt-dlp megabyte suffix.");
    Assert(SpeedLimitOptions.ParseMbps("3.456", 0) == 3.46, "Speed limit should round to two decimals.");
    Assert(SpeedLimitOptions.ParseMbps("bad", 7) == 7, "Invalid speed limit should preserve fallback.");
}

static void FileSizeLimitOptionsNormalizeGbValues()
{
    Assert(FileSizeLimitOptions.NormalizeGb(-1) == 0, "Negative file-size limit should disable the limit.");
    Assert(FileSizeLimitOptions.NormalizeGb(1.234) == 1.23, "File-size limit should round to two decimals.");
    Assert(FileSizeLimitOptions.ParseGb("bad", 7) == 7, "Invalid file-size input should preserve fallback.");
    Assert(FileSizeLimitOptions.ToBytes(1) == 1024L * 1024L * 1024L, "File-size GB should convert to bytes.");
}

static void EngineLocatorPrefersBundledTools()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    var toolsFolder = Path.Combine(tempFolder, "Tools");
    Directory.CreateDirectory(toolsFolder);
    var bundledYtDlp = Path.Combine(toolsFolder, "yt-dlp.exe");
    File.WriteAllText(bundledYtDlp, "placeholder");

    var locator = new EngineLocator(tempFolder);

    Assert(locator.ResolveBundledYtDlpPath() == bundledYtDlp, "Bundled yt-dlp path should point to the app Tools folder.");
    Assert(locator.ResolveYtDlpPath() == bundledYtDlp, "Bundled yt-dlp should be preferred over PATH fallback.");
    Assert(locator.IsBundled(bundledYtDlp), "Bundled yt-dlp should be recognized as bundled.");
}

static void YtDlpArgumentsProtectAgainstAccidentalPlaylists()
{
    var item = new DownloadItem("https://example.com/list");
    var settings = new AppSettings
    {
        OutputFolder = "C:\\Downloads",
        PreferredQuality = "720p",
        SpeedLimitMbps = 1.5,
        AllowPlaylists = false,
        CookiesFilePath = "C:\\Cookies\\cookies.txt"
    };

    var arguments = YtDlpArgumentBuilder.BuildDownloadArguments(item, settings, "C:\\Tools\\ffmpeg.exe");
    Assert(arguments.Contains("--no-playlist"), "Default download arguments should block playlist expansion.");
    Assert(!arguments.Contains("--yes-playlist"), "Default download arguments should not force playlist expansion.");
    Assert(arguments.Contains("--limit-rate") && arguments.Contains("1.5M"), "Speed limit should be included.");
    Assert(arguments.Contains("--download-archive"), "Download archive should be enabled by default.");
    Assert(arguments.Any(argument => argument.EndsWith("download-archive.txt", StringComparison.OrdinalIgnoreCase)), "Download archive path should be included.");
    Assert(arguments.Contains("--cookies") && arguments.Contains("C:\\Cookies\\cookies.txt"), "Cookies file should be included when configured.");
    Assert(arguments.Contains("--ffmpeg-location") && arguments.Contains("C:\\Tools\\ffmpeg.exe"), "Bundled ffmpeg path should be passed to yt-dlp.");

    settings.AllowPlaylists = true;
    settings.UseDownloadArchive = false;
    arguments = YtDlpArgumentBuilder.BuildDownloadArguments(item, settings, "ffmpeg");
    Assert(arguments.Contains("--yes-playlist"), "Playlist expansion should be explicit.");
    Assert(!arguments.Contains("--no-playlist"), "Explicit playlist mode should not include no-playlist.");
    Assert(!arguments.Contains("--download-archive"), "Download archive should be optional.");
    Assert(!arguments.Contains("--ffmpeg-location"), "PATH ffmpeg fallback should not force ffmpeg-location.");
}

static void YtDlpOutputPathParserHandlesCommonLines()
{
    Assert(
        YtDlpService.TryExtractOutputPath("[download] Destination: C:\\Videos\\Demo.f137.mp4") == "C:\\Videos\\Demo.f137.mp4",
        "Destination line should produce output path.");
    Assert(
        YtDlpService.TryExtractOutputPath("[Merger] Merging formats into \"C:\\Videos\\Demo.mp4\"") == "C:\\Videos\\Demo.mp4",
        "Merger line should produce final output path.");
    Assert(
        YtDlpService.TryExtractOutputPath("[download] C:\\Videos\\Demo.mp4 has already been downloaded") == "C:\\Videos\\Demo.mp4",
        "Already-downloaded line should produce output path.");
    Assert(
        YtDlpService.TryExtractOutputPath("[download] 42.0% of 10.00MiB at 1.00MiB/s ETA 00:05") == string.Empty,
        "Progress line should not produce output path.");
}

static void MetadataCachePrunesOldEntries()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    var cachePath = Path.Combine(tempFolder, "metadata-cache.json");
    var cache = new MetadataCache(cachePath, maxEntries: 2);

    cache.Upsert(new MediaMetadata { Url = "https://example.com/one", Title = "One" });
    Thread.Sleep(5);
    cache.Upsert(new MediaMetadata { Url = "https://example.com/two", Title = "Two" });
    Thread.Sleep(5);
    cache.Upsert(new MediaMetadata { Url = "https://example.com/three", Title = "Three" });

    Assert(cache.Count == 2, $"Expected 2 retained cache entries, got {cache.Count}.");

    var reloaded = new MetadataCache(cachePath, maxEntries: 2);
    Assert(!reloaded.TryGetFresh("https://example.com/one", TimeSpan.FromDays(1), out _), "Oldest cache entry should be pruned.");
    Assert(reloaded.TryGetFresh("https://example.com/two", TimeSpan.FromDays(1), out _), "Second cache entry should be retained.");
    Assert(reloaded.TryGetFresh("https://example.com/three", TimeSpan.FromDays(1), out _), "Newest cache entry should be retained.");
}

static void DownloadEventLogRotatesWhenOversized()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var logPath = Path.Combine(tempFolder, "download-events.jsonl");
    File.WriteAllText(logPath, new string('x', 128));
    var log = new DownloadEventLog(logPath, maxBytes: 64);

    log.Append(new DownloadItem("https://example.com/video")
    {
        Status = DownloadStatus.Completed,
        Message = "Completed"
    });

    var previousPath = Path.Combine(tempFolder, "download-events.previous.jsonl");
    Assert(File.Exists(previousPath), "Oversized event log should be rotated.");
    Assert(File.ReadAllText(previousPath).Length == 128, "Rotated event log should keep previous content.");
    Assert(File.ReadAllText(logPath).Contains("https://example.com/video"), "New event should be written to active log.");
}

static void DiagnosticsExporterCreatesSupportBundle()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    var appDataFolder = Path.Combine(tempFolder, "AppData");
    var exportFolder = Path.Combine(tempFolder, "Export");
    Directory.CreateDirectory(appDataFolder);
    File.WriteAllText(Path.Combine(appDataFolder, "settings.json"), "{}");
    File.WriteAllText(Path.Combine(appDataFolder, "queue.json"), "[]");
    AppPaths.UseOverrideFolder(appDataFolder);

    var exporter = new DiagnosticsExporter();
    var bundlePath = exporter.Export(exportFolder);

    Assert(File.Exists(bundlePath), "Diagnostics bundle was not created.");
    using var archive = System.IO.Compression.ZipFile.OpenRead(bundlePath);
    Assert(archive.GetEntry("settings.json") is not null, "Diagnostics bundle should include settings.");
    Assert(archive.GetEntry("queue.json") is not null, "Diagnostics bundle should include queue.");
    Assert(archive.GetEntry("manifest.txt") is not null, "Diagnostics bundle should include manifest.");
}

static void ThumbnailCacheCreatesStableLocalPaths()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"), "thumbs");
    var cache = new ThumbnailCache(tempFolder);
    var first = cache.GetCachePath("https://example.com/thumb.png?size=large");
    var second = cache.GetCachePath("https://example.com/thumb.png?size=large");
    var fallback = cache.GetCachePath("https://example.com/thumb");

    Assert(first == second, "Thumbnail cache paths should be stable.");
    Assert(Path.GetDirectoryName(first) == tempFolder, "Thumbnail cache path should stay inside cache folder.");
    Assert(Path.GetExtension(first) == ".png", "Known thumbnail extension should be preserved.");
    Assert(Path.GetExtension(fallback) == ".jpg", "Unknown thumbnail extension should use jpg fallback.");
}

static void ThumbnailCachePrunesOldFiles()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"), "thumbs");
    Directory.CreateDirectory(tempFolder);
    var oldFile = Path.Combine(tempFolder, "old.jpg");
    var middleFile = Path.Combine(tempFolder, "middle.png");
    var newFile = Path.Combine(tempFolder, "new.webp");
    var ignoredFile = Path.Combine(tempFolder, "notes.txt");
    File.WriteAllText(oldFile, "old");
    File.WriteAllText(middleFile, "middle");
    File.WriteAllText(newFile, "new");
    File.WriteAllText(ignoredFile, "ignored");
    File.SetLastWriteTimeUtc(oldFile, DateTime.UtcNow.AddMinutes(-3));
    File.SetLastWriteTimeUtc(middleFile, DateTime.UtcNow.AddMinutes(-2));
    File.SetLastWriteTimeUtc(newFile, DateTime.UtcNow.AddMinutes(-1));

    var cache = new ThumbnailCache(tempFolder, maxFiles: 2);
    var removed = cache.Prune();

    Assert(removed == 1, $"Expected 1 pruned thumbnail, got {removed}.");
    Assert(!File.Exists(oldFile), "Oldest thumbnail should be pruned.");
    Assert(File.Exists(middleFile), "Recent thumbnail should be retained.");
    Assert(File.Exists(newFile), "Newest thumbnail should be retained.");
    Assert(File.Exists(ignoredFile), "Unsupported files should not be pruned.");
}

static void LinkListServiceExportsDistinctUrls()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    var path = Path.Combine(tempFolder, "links.txt");
    var items = new[]
    {
        new DownloadItem("https://example.com/a"),
        new DownloadItem("https://example.com/b"),
        new DownloadItem("https://example.com/a")
    };

    var count = LinkListService.Export(path, items);
    var imported = LinkListService.ImportText(path);

    Assert(count == 2, $"Expected 2 exported URLs, got {count}.");
    Assert(imported.Contains("https://example.com/a"), "Export should include first URL.");
    Assert(imported.Contains("https://example.com/b"), "Export should include second URL.");
}

static void PreflightValidatesWritableOutputFolders()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"), "Output");
    var result = PreflightService.CheckOutputFolder(tempFolder);
    Assert(result.IsSuccess, $"Expected writable temp folder, got: {result.ToStatusMessage()}");

    result = PreflightService.CheckOutputFolder(string.Empty);
    Assert(!result.IsSuccess, "Empty output folder should fail preflight.");
}

static void PreflightValidatesMinimumFreeSpace()
{
    var result = new PreflightResult();
    PreflightService.CheckMinimumFreeSpace(3L * 1024 * 1024 * 1024, 2, result);
    Assert(result.IsSuccess, "Enough free space should pass preflight.");

    PreflightService.CheckMinimumFreeSpace(1L * 1024 * 1024 * 1024, 2, result);
    Assert(!result.IsSuccess, "Insufficient free space should fail preflight.");

    result = new PreflightResult();
    PreflightService.CheckMinimumFreeSpace(0, 0, result);
    Assert(result.IsSuccess, "Zero minimum free space should disable the check.");
}

static void FreeSpaceOptionsNormalizeGbValues()
{
    Assert(FreeSpaceOptions.NormalizeGb(-1) == FreeSpaceOptions.DefaultMinimumGb, "Negative free-space limit should reset to default.");
    Assert(FreeSpaceOptions.NormalizeGb(1.234) == 1.23, "Free-space limit should round to two decimals.");
    Assert(FreeSpaceOptions.ParseGb("bad", 7) == 7, "Invalid free-space input should preserve fallback.");
}

static void QueueSaveThrottleLimitsPassiveWrites()
{
    var throttle = new QueueSaveThrottle(TimeSpan.FromSeconds(2));
    var start = DateTimeOffset.Parse("2026-01-01T00:00:00Z");

    Assert(throttle.ShouldSave(start), "First passive save should run.");
    Assert(!throttle.ShouldSave(start.AddSeconds(1)), "Passive save inside interval should be skipped.");
    Assert(throttle.ShouldSave(start.AddSeconds(2)), "Passive save at interval boundary should run.");

    throttle.MarkSaved(start.AddSeconds(10));
    Assert(!throttle.ShouldSave(start.AddSeconds(11)), "Explicit save should reset the passive interval.");
}

static void UiOperationGatePreventsReEntry()
{
    var gate = new UiOperationGate();
    var first = gate.TryEnter();
    Assert(first is not null, "First operation should enter the gate.");
    Assert(gate.IsBusy, "Gate should report busy while leased.");
    using var second = gate.TryEnter();
    Assert(second is null, "Second operation should be denied while gate is busy.");
    first!.Dispose();
    using var third = gate.TryEnter();
    Assert(third is not null, "Gate should allow a new operation after release.");
}

static void PreflightValidatesOptionalCookiesFile()
{
    var result = new PreflightResult();
    PreflightService.CheckCookiesFile(string.Empty, result);
    Assert(result.IsSuccess, "Empty cookies file should be allowed.");

    PreflightService.CheckCookiesFile("C:\\Definitely\\Missing\\cookies.txt", result);
    Assert(!result.IsSuccess, "Missing configured cookies file should fail preflight.");
}

static void DownloadManagerCancelsMetadataFetchState()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var manager = new DownloadManager(
        new QueueStore(Path.Combine(tempFolder, "queue.json")),
        new DownloadEventLog(Path.Combine(tempFolder, "events.jsonl")));

    manager.AddUrls("https://example.com/video");
    manager.Items[0].Status = DownloadStatus.FetchingInfo;
    manager.CancelMetadataFetches();

    Assert(manager.Items[0].Status == DownloadStatus.Stopped, "Fetching metadata item should become stopped.");
    Assert(manager.Items[0].Message == "Metadata fetch stopped.", "Stopped metadata item should explain cancellation.");
}

static void DownloadManagerClearsFetchingRowsCleanly()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var manager = new DownloadManager(
        new QueueStore(Path.Combine(tempFolder, "queue.json")),
        new DownloadEventLog(Path.Combine(tempFolder, "events.jsonl")));

    manager.AddUrls("""
        https://example.com/fetching
        https://example.com/queued
        """);
    manager.Items[0].Status = DownloadStatus.FetchingInfo;

    var removed = manager.ClearAllStopped();

    Assert(removed == 2, $"Expected 2 rows to be cleared, got {removed}.");
    Assert(manager.Items.Count == 0, "Clearing the queue should remove fetching rows after canceling metadata work.");
}

static void DownloadManagerRemovesFetchingRowsCleanly()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var manager = new DownloadManager(
        new QueueStore(Path.Combine(tempFolder, "queue.json")),
        new DownloadEventLog(Path.Combine(tempFolder, "events.jsonl")));

    manager.AddUrls("""
        https://example.com/fetching
        https://example.com/queued
        """);
    var fetching = manager.Items[0];
    fetching.Status = DownloadStatus.FetchingInfo;

    var removed = manager.Remove([fetching]);

    Assert(removed == 1, $"Expected 1 selected row to be removed, got {removed}.");
    Assert(!manager.Items.Contains(fetching), "Selected fetching row should be removable after canceling metadata work.");
    Assert(manager.Items.Count == 1, "Unselected queued row should remain.");
}

static void DownloadManagerSkipsEstimatedOversizedItems()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var manager = new DownloadManager(
        new QueueStore(Path.Combine(tempFolder, "queue.json")),
        new DownloadEventLog(Path.Combine(tempFolder, "events.jsonl")));
    manager.AddUrls("https://example.com/video");
    var item = manager.Items[0];
    var applyMetadata = typeof(DownloadManager).GetMethod("ApplyMetadata", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);

    applyMetadata!.Invoke(null, [
        item,
        new MediaMetadata
        {
            Url = item.Url,
            Title = "Large demo",
            EstimatedFileSizeBytes = 3L * 1024 * 1024 * 1024
        },
        new AppSettings { MaxDurationMinutes = 60, MaxFileSizeGb = 2 },
        false
    ]);

    Assert(item.Status == DownloadStatus.Skipped, "Oversized item should be skipped.");
    Assert(item.Message.Contains("estimated size exceeds"), "Oversized skip should explain the size limit.");
}

static void DownloadManagerShutsDownActiveWork()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var manager = new DownloadManager(
        new QueueStore(Path.Combine(tempFolder, "queue.json")),
        new DownloadEventLog(Path.Combine(tempFolder, "events.jsonl")));
    manager.AddUrls("""
        https://example.com/downloading
        https://example.com/fetching
        """);
    manager.Items[0].Status = DownloadStatus.Downloading;
    manager.Items[1].Status = DownloadStatus.FetchingInfo;

    manager.ShutdownActiveWork();

    Assert(manager.Items[0].Status == DownloadStatus.Stopped, "Downloading item should stop on shutdown.");
    Assert(manager.Items[0].Message == "Stopped during app shutdown.", "Downloading shutdown message should be explicit.");
    Assert(manager.Items[1].Status == DownloadStatus.Stopped, "Metadata item should stop on shutdown.");
    Assert(manager.Items[1].Message == "Metadata fetch stopped.", "Metadata shutdown should reuse metadata cancellation message.");
}

static void DownloadManagerScopesMetadataTargets()
{
    var ready = new DownloadItem("https://example.com/ready")
    {
        Status = DownloadStatus.Ready
    };
    var queued = new DownloadItem("https://example.com/queued")
    {
        Status = DownloadStatus.Queued
    };
    var failed = new DownloadItem("https://example.com/failed")
    {
        Status = DownloadStatus.Failed
    };

    var selectedTargets = DownloadManager.GetMetadataFetchTargets([ready, queued, failed, queued]);

    Assert(selectedTargets.Count == 2, $"Expected 2 selected metadata targets, got {selectedTargets.Count}.");
    Assert(selectedTargets[0] == queued, "Queued selected item should be fetched.");
    Assert(selectedTargets[1] == failed, "Failed selected item should be fetched.");
}

static void SettingsNormalizerClampsInvalidSettings()
{
    var settings = new AppSettings
    {
        OutputFolder = "  C:\\Downloads  ",
        MaxDurationMinutes = -5,
        MaxConcurrentDownloads = 999,
        MetadataCacheHours = 9999,
        PreferredQuality = "bad",
        SpeedLimitMbps = -2,
        MaxFileSizeGb = -1,
        MinimumFreeSpaceGb = -1,
        CookiesFilePath = "  C:\\Cookies\\cookies.txt  "
    };

    var normalized = SettingsNormalizer.Normalize(settings);
    Assert(normalized.OutputFolder == "C:\\Downloads", "Output folder should be trimmed.");
    Assert(normalized.MaxDurationMinutes == SettingsNormalizer.DefaultMaxDurationMinutes, "Invalid duration should reset to default.");
    Assert(normalized.MaxConcurrentDownloads == SettingsNormalizer.MaxConcurrentDownloads, "Concurrency should clamp to max.");
    Assert(normalized.MetadataCacheHours == SettingsNormalizer.MaxMetadataCacheHours, "Cache hours should clamp to max.");
    Assert(normalized.PreferredQuality == "Best", "Invalid quality should normalize to Best.");
    Assert(normalized.SpeedLimitMbps == 0, "Invalid speed limit should normalize to unlimited.");
    Assert(normalized.MaxFileSizeGb == 0, "Invalid max file-size limit should normalize to disabled.");
    Assert(normalized.MinimumFreeSpaceGb == FreeSpaceOptions.DefaultMinimumGb, "Invalid free-space limit should reset to default.");
    Assert(normalized.CookiesFilePath == "C:\\Cookies\\cookies.txt", "Cookies file should be trimmed.");
}

static void SettingsServiceBacksUpAndQuarantinesSettings()
{
    var tempFolder = Path.Combine(Path.GetTempPath(), "Dowloader.Tests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(tempFolder);
    var settingsPath = Path.Combine(tempFolder, "settings.json");
    var service = new SettingsService(settingsPath);

    service.Save(new AppSettings { MaxDurationMinutes = 15 });
    var firstJson = File.ReadAllText(settingsPath);
    service.Save(new AppSettings { MaxDurationMinutes = 30 });

    var backupPath = Path.Combine(tempFolder, "settings.backup.json");
    Assert(File.Exists(backupPath), "Settings backup should be created before overwrite.");
    Assert(File.ReadAllText(backupPath) == firstJson, "Settings backup should contain the previous settings file.");

    File.WriteAllText(settingsPath, "{ bad json");
    var loaded = service.Load();
    Assert(loaded.MaxDurationMinutes == SettingsNormalizer.DefaultMaxDurationMinutes, "Corrupt settings should load defaults.");
    Assert(!File.Exists(settingsPath), "Corrupt settings file should be moved aside.");
    Assert(Directory.EnumerateFiles(tempFolder, "settings.corrupt-*.json").Any(), "Corrupt settings file should be quarantined.");
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
