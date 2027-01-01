using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Json;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace RyzenPboStudio;

/// <summary>GitHub Release fields used by this application.</summary>
internal sealed class GhRelease
{
    [JsonPropertyName("tag_name")] public string TagName { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("body")] public string Body { get; set; } = "";
    [JsonPropertyName("draft")] public bool Draft { get; set; }
    [JsonPropertyName("prerelease")] public bool Prerelease { get; set; }
    [JsonPropertyName("assets")] public List<GhAsset> Assets { get; set; } = new();
}

internal sealed class GhAsset
{
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("size")] public long Size { get; set; }
    [JsonPropertyName("browser_download_url")] public string DownloadUrl { get; set; } = "";
    // "sha256:<hex>", computed by GitHub on upload; absent on assets uploaded before GitHub added it.
    [JsonPropertyName("digest")] public string? Digest { get; set; }
}

/// <summary>One change from the Release notes: a headline and its one-line explanation.</summary>
internal sealed record ReleaseNote(string Title, string Detail);

/// <summary>Available update metadata; Sha256 is null when the Release does not publish a digest. Forced updates install
/// without asking. NewRuntime is the .NET version of a release that has to be downloaded by hand, otherwise null.</summary>
internal sealed record UpdateInfo(Version Version, string Tag, IReadOnlyList<ReleaseNote> Notes, string DownloadUrl, long Size,
    string? Sha256, bool Forced, int? NewRuntime = null);

/// <summary>
/// Checks GitHub Releases and applies updates.
///
/// Download and extraction finish while the application can report failures. Installation renames the running files
/// aside and copies the new ones in, then the new version starts; logs and profiles are never replaced.
/// </summary>
internal static class Updater
{
    private const string Owner = "lengmo23";
    private const string Repo = "RyzenPboStudio";
    private const string LatestReleaseApi = $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest";

    /// <summary>Project homepage.</summary>
    public const string HomePage = $"https://github.com/{Owner}/{Repo}";

    /// <summary>Release page opened from update details.</summary>
    public const string ReleasesPage = $"{HomePage}/releases";

    /// <summary>QQ group where users get the latest version when the in-app update fails.</summary>
    public const string QqGroup = "1132124359";

    /// <summary>Response-header timeout for one source.</summary>
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    /// <summary>Idle-transfer timeout; slow but active downloads continue.</summary>
    private static readonly TimeSpan IdleTimeout = TimeSpan.FromSeconds(20);

    /// <summary>Try GitHub directly before mirror sources.</summary>
    private static readonly (string Prefix, string Name)[] DownloadSources =
    {
        ("", "GitHub"),
        ("https://ghfast.top/", "ghfast.top"),
        ("https://gh-proxy.com/", "gh-proxy.com"),
        ("https://ghproxy.net/", "ghproxy.net"),
    };

    public static Version CurrentVersion =>
        typeof(Updater).Assembly.GetName().Version is { } v ? new Version(v.Major, v.Minor, v.Build) : new Version(0, 0, 0);

    /// <summary>True for a prerelease build such as 4.0.0-beta, whose CurrentVersion equals the final 4.0.0.</summary>
    private static bool IsPrerelease =>
        typeof(Updater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion is { } v
        && v.Split('+')[0].Contains('-');

    // Assets with bundled .NET, named "...-net<major><kind>.zip":
    //   contained        app, tools and runtime
    //   patch-rt<x.y.z>  app only, for self-contained installs on exactly that runtime
    // These names must never contain "update", "lite" or "full", and only "contained" may contain "net8contained":
    // versions up to 4.1.2 select by those words.
    private static readonly Regex RuntimeAssetPattern = new(@"net(\d+)(contained|patch-rt[\d.]+)\.zip$", RegexOptions.IgnoreCase);

    /// <summary>True when .NET is bundled next to the executable rather than installed on the system.</summary>
    private static bool IsSelfContained => File.Exists(Path.Combine(AppContext.BaseDirectory, "coreclr.dll"));

    /// <summary>Returns the latest update, or null when absent or unavailable. currentNotes holds the Release notes of
    /// the running version when it is the latest release, otherwise null.</summary>
    public static async Task<(UpdateInfo? update, IReadOnlyList<ReleaseNote>? currentNotes)> CheckAsync(
        CancellationToken token = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        // GitHub API requires User-Agent.
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"RyzenPboStudio/{CurrentVersion}");
        http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");

        GhRelease? release = await http.GetFromJsonAsync<GhRelease>(LatestReleaseApi, token);
        if (release == null || release.Draft || release.Prerelease) return (null, null);

        if (!TryParseTag(release.TagName, out Version latest)) return (null, null);
        // Release tags carry no prerelease label, so a prerelease build still updates to the final release of its number.
        if (latest == CurrentVersion && !IsPrerelease) return (null, ParseNotes(release.Body));
        if (latest < CurrentVersion) return (null, null);

        var zips = release.Assets
            .Where(a => a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && a.DownloadUrl.Length > 0)
            .ToList();
        if (NewerRuntime(zips, Environment.Version.Major) is { } net)
            return (new UpdateInfo(latest, release.TagName, ParseNotes(release.Body), "", 0, null, false, net), null);
        GhAsset? zip = SelectAsset(zips, Environment.Version, IsSelfContained);
        if (zip == null && IsSelfContained)
            throw new InvalidOperationException(L.F("{0} has no package with .NET included; download it from the project page.", release.TagName));
        if (zip == null) return (null, null);

        string? sha256 = ParseSha256(zip.Digest);
        // The archive may come from a mirror, so nothing installs unattended without GitHub's digest.
        bool forced = sha256 != null && HasForceMarker(release.Body) && !WasForced(latest);
        return (new UpdateInfo(latest, release.TagName, ParseNotes(release.Body), zip.DownloadUrl, zip.Size, sha256, forced), null);
    }

    /// <summary>The .NET version of a release built only for a newer .NET than <paramref name="current"/>, otherwise null.</summary>
    internal static int? NewerRuntime(IReadOnlyList<GhAsset> zips, int current)
    {
        var majors = zips.Select(a => RuntimeAssetPattern.Match(a.Name)).Where(m => m.Success).Select(m => int.Parse(m.Groups[1].Value)).ToList();
        return majors.Count > 0 && majors.Min() > current ? majors.Max() : null;
    }

    /// <summary>Picks the archive that runs on this install; null when there is none.</summary>
    internal static GhAsset? SelectAsset(IReadOnlyList<GhAsset> zips, Version runtime, bool selfContained)
    {
        if (selfContained)
        {
            // The app-only package keeps the installed runtime and fits only the runtime it was built against.
            string patch = $"-net{runtime.Major}patch-rt{runtime.Major}.{runtime.Minor}.{runtime.Build}.zip";
            string contained = $"-net{runtime.Major}contained.zip";
            return zips.FirstOrDefault(a => a.Name.EndsWith(patch, StringComparison.OrdinalIgnoreCase))
                   ?? zips.FirstOrDefault(a => a.Name.EndsWith(contained, StringComparison.OrdinalIgnoreCase));
        }
        // Prefer the smaller update archive; use lite (named full before 3.0.3) only when update is absent.
        var plain = zips.Where(a => !RuntimeAssetPattern.IsMatch(a.Name)).ToList();
        return plain.FirstOrDefault(a => a.Name.Contains("update", StringComparison.OrdinalIgnoreCase))
               ?? plain.FirstOrDefault(a => a.Name.Contains("lite", StringComparison.OrdinalIgnoreCase)
                                         || a.Name.Contains("full", StringComparison.OrdinalIgnoreCase))
               ?? plain.FirstOrDefault();
    }

    /// <summary>True when the .NET installation running this program also has a Desktop Runtime of the same major version
    /// that is at least <paramref name="required"/>. False with bundled .NET, which does not use installed runtimes.</summary>
    private static bool HasDesktopRuntime(Version required)
    {
        if (IsSelfContained) return false;
        // <dotnet>\shared\Microsoft.NETCore.App\<version>\
        string shared = Path.GetFullPath(Path.Combine(RuntimeEnvironment.GetRuntimeDirectory(), "..", ".."));
        string desktop = Path.Combine(shared, "Microsoft.WindowsDesktop.App");
        return Directory.Exists(desktop) && Directory.EnumerateDirectories(desktop)
            .Any(d => Version.TryParse(Path.GetFileName(d), out var v) && v.Major == required.Major && v >= required);
    }

    /// <summary>The .NET version a package needs installed, or null when it includes the runtime.</summary>
    internal static Version? RequiredRuntime(string runtimeConfigJson)
    {
        using var doc = JsonDocument.Parse(runtimeConfigJson);
        var options = doc.RootElement.GetProperty("runtimeOptions");
        if (options.TryGetProperty("includedFrameworks", out _)) return null;
        return options.GetProperty("frameworks").EnumerateArray()
            .Select(f => Version.Parse(f.GetProperty("version").GetString()!)).Max();
    }

    /// <summary>True when the Release notes carry a <c>&lt;!-- force-update --&gt;</c> line.</summary>
    internal static bool HasForceMarker(string markdown) =>
        Regex.IsMatch(markdown, @"^\s*<!--\s*force-update\s*-->\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);

    /// <summary>Hex SHA-256 from a GitHub asset digest such as "sha256:ab12…"; null for other or missing digests.</summary>
    private static string? ParseSha256(string? digest)
    {
        const string prefix = "sha256:";
        if (digest == null || !digest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return null;
        string hex = digest[prefix.Length..].Trim();
        return hex.Length == 64 && hex.All(Uri.IsHexDigit) ? hex : null;
    }

    // Release sections that explain which archive to download by hand; meaningless inside the app.
    private static readonly HashSet<string> DownloadGuideHeadings = new(StringComparer.OrdinalIgnoreCase)
    {
        "下载哪个",
        "Which download",
    };

    private static readonly Regex LangMarkerPattern = new(@"^<!--\s*lang:([a-zA-Z0-9_-]+)\s*-->$", RegexOptions.IgnoreCase);

    /// <summary>Splits Release Markdown into one note per heading, selecting the language block matching
    /// <paramref name="langCode"/> (Chinese → zh, all other languages → en) when <c>&lt;!-- lang:xx --&gt;</c>
    /// markers are present, and dropping the manual download guide.</summary>
    internal static List<ReleaseNote> ParseNotes(string markdown, string? langCode = null)
    {
        string body = SelectLanguageBlock(markdown, langCode ?? L.Code);
        var notes = new List<ReleaseNote>();
        string title = "";
        var detail = new List<string>();

        void Flush()
        {
            if (!DownloadGuideHeadings.Contains(title) && (title.Length > 0 || detail.Count > 0))
                notes.Add(new ReleaseNote(title, string.Join("\n", detail)));
            detail.Clear();
        }

        foreach (string raw in body.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line.StartsWith("```")) continue;
            if (line.StartsWith("<!--") && line.EndsWith("-->")) continue;
            if (line.All(c => c is '-' or '=' or '*')) continue;
            if (line.StartsWith('#'))
            {
                Flush();
                title = CleanMarkdown(line.TrimStart('#'));
                continue;
            }
            line = line.TrimStart('>').Trim();
            if (line.StartsWith("- ") || line.StartsWith("* ") || line.StartsWith("+ "))
                line = "· " + line[2..].Trim();
            detail.Add(CleanMarkdown(line));
        }
        Flush();
        return notes;
    }

    private static string SelectLanguageBlock(string markdown, string langCode)
    {
        var blocks = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        string? current = null;

        foreach (string raw in markdown.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
        {
            var m = LangMarkerPattern.Match(raw.Trim());
            if (m.Success)
            {
                string tag = m.Groups[1].Value;
                if (tag.Equals("end", StringComparison.OrdinalIgnoreCase))
                {
                    current = null;
                }
                else
                {
                    current = tag;
                    if (!blocks.ContainsKey(current)) blocks[current] = new List<string>();
                }
                continue;
            }
            if (current != null) blocks[current].Add(raw);
        }

        if (blocks.Count == 0) return markdown;

        string preferred = langCode.StartsWith("zh", StringComparison.OrdinalIgnoreCase) ? "zh" : "en";
        string fallback = preferred == "zh" ? "en" : "zh";
        if (blocks.TryGetValue(preferred, out var lines) && lines.Count > 0) return string.Join("\n", lines);
        if (blocks.TryGetValue(fallback, out lines) && lines.Count > 0) return string.Join("\n", lines);
        return markdown;
    }

    private static string CleanMarkdown(string text)
    {
        text = text.Replace("**", "").Replace("__", "").Replace("`", "");
        return Regex.Replace(text, @"\[([^\]]*)\]\([^)]*\)", "$1").Trim();
    }

    // Local changelog: CHANGELOG.txt beside the executable, one "# v1.2.3" section per version in the Release notes format.

    private static readonly Regex ChangelogVersionPattern = new(@"^#\s+v?(\d+\.\d+\.\d+)$");

    /// <summary>Notes of the running version from the local changelog; null when the file or its section is missing.</summary>
    public static IReadOnlyList<ReleaseNote>? LocalNotes()
    {
        string[] lines;
        try { lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "CHANGELOG.txt")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }

        var section = new List<string>();
        bool inside = false;
        foreach (string line in lines)
        {
            var m = ChangelogVersionPattern.Match(line.Trim());
            if (m.Success)
            {
                if (inside) break;
                inside = Version.TryParse(m.Groups[1].Value, out var v) && v == CurrentVersion;
                continue;
            }
            if (inside) section.Add(line);
        }
        if (!inside) return null;
        var notes = ParseNotes(string.Join("\n", section));
        return notes.Count > 0 ? notes : null;
    }

    // Remember skipped updates

    private static string SkipFile => Path.Combine(Workspace.ProfilesDir, "update_skip.txt");

    /// <summary>Records a declined version so startup does not prompt for it again.</summary>
    public static void SkipVersion(Version version)
    {
        try { File.WriteAllText(SkipFile, version.ToString()); } catch { /* A failed save only repeats the prompt next time. */ }
    }

    /// <summary>Checks skipped versions only during silent startup checks.</summary>
    public static bool IsSkipped(Version version)
    {
        try
        {
            return File.Exists(SkipFile)
                && Version.TryParse(File.ReadAllText(SkipFile).Trim(), out Version? skipped)
                && skipped == version;
        }
        catch { return false; }
    }

    /// <summary>Clears obsolete skipped-version and forced-version records when already current.</summary>
    public static void ClearSkip()
    {
        try { if (File.Exists(SkipFile)) File.Delete(SkipFile); } catch { }
        try { if (File.Exists(ForcedFile)) File.Delete(ForcedFile); } catch { }
    }

    private static string ForcedFile => Path.Combine(Workspace.ProfilesDir, "update_forced.txt");

    /// <summary>Records a version before its forced install, which is tried only once: a failed or mislabelled package
    /// then falls back to the normal prompt instead of restarting the program over and over. Throws when it cannot be saved.</summary>
    public static void MarkForced(Version version) => File.WriteAllText(ForcedFile, version.ToString());

    private static bool WasForced(Version version)
    {
        try
        {
            return File.Exists(ForcedFile)
                && Version.TryParse(File.ReadAllText(ForcedFile).Trim(), out Version? forced)
                && forced == version;
        }
        catch { return true; }
    }

    /// <summary>Parses tags with or without a leading v.</summary>
    private static bool TryParseTag(string tag, out Version version)
    {
        version = new Version(0, 0, 0);
        string t = tag.Trim().TrimStart('v', 'V');
        return Version.TryParse(t, out Version? parsed) && (version = parsed) != null;
    }

    /// <summary>Downloads an archive from whichever of GitHub and the mirrors answers first, falls back to the others when
    /// a transfer fails, and reports percent progress, the active source and the connection stage. An archive already
    /// downloaded for this release is reused.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info, IProgress<int>? progress,
        Action<string>? onSource = null, Action<string>? onStage = null, CancellationToken token = default)
    {
        Directory.CreateDirectory(WorkDir);
        string zipPath = Path.Combine(WorkDir, $"update-{info.Tag}.zip");
        if (await IsCompleteAsync(zipPath, info.Size, info.Sha256, token))
            return zipPath;

        var errors = new List<string>();
        var remaining = DownloadSources.ToList();
        while (remaining.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            onStage?.Invoke(L.T("Connecting to the download sources…"));
            using var attempt = await ConnectFirstAsync(remaining, info.DownloadUrl, errors, token);
            if (attempt == null) break;
            remaining.Remove(attempt.Source);
            onSource?.Invoke(attempt.Source.Name);
            try
            {
                await ReceiveAsync(attempt.Response!, zipPath, info.Size, info.Sha256, progress, onStage, attempt.Source.Name, token);
                Log.Write(info.Sha256 != null ? L.F("Update downloaded ({0}, SHA-256 verified)", attempt.Source.Name)
                                              : L.F("Update downloaded ({0})", attempt.Source.Name));
                return zipPath;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw; // Only user cancellation escapes; source timeouts trigger failover.
            }
            catch (Exception e)
            {
                Log.Write(L.F("Failed to download the update from {0}: {1}", attempt.Source.Name, e.Message), "WARN");
                errors.Add($"{attempt.Source.Name}: {e.Message}");
                onStage?.Invoke(L.F("{0} {1}, trying another source…", attempt.Source.Name, ShortReason(e)));
            }
        }

        throw new IOException(L.T("All download sources failed.\n") + string.Join("\n", errors));
    }

    /// <summary>True when <paramref name="zipPath"/> is a complete earlier download of the same archive.</summary>
    private static async Task<bool> IsCompleteAsync(string zipPath, long expectedSize, string? expectedSha256, CancellationToken token)
    {
        try
        {
            if (!File.Exists(zipPath) || expectedSize <= 0 || new FileInfo(zipPath).Length != expectedSize) return false;
            if (expectedSha256 == null) return true;
            await using var fs = File.OpenRead(zipPath);
            return Convert.ToHexString(await SHA256.HashDataAsync(fs, token)).Equals(expectedSha256, StringComparison.OrdinalIgnoreCase);
        }
        catch (IOException) { return false; }
    }

    /// <summary>One source's request; owns its client, connection timeout and response.</summary>
    private sealed class SourceAttempt : IDisposable
    {
        public readonly (string Prefix, string Name) Source;
        public readonly Task<HttpResponseMessage> Request;
        public HttpResponseMessage? Response;
        private readonly HttpClient _http;
        private readonly CancellationTokenSource _cts;

        public SourceAttempt((string Prefix, string Name) source, string url, CancellationToken token)
        {
            Source = source;
            // Use the system proxy for GitHub.
            var handler = new HttpClientHandler { UseProxy = true, Proxy = HttpClient.DefaultProxy, UseDefaultCredentials = true };
            // Separate connection and idle-transfer timeouts avoid a total download deadline.
            _http = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
            _http.DefaultRequestHeaders.UserAgent.ParseAdd($"RyzenPboStudio/{CurrentVersion}");
            _cts = CancellationTokenSource.CreateLinkedTokenSource(token);
            _cts.CancelAfter(ConnectTimeout);
            Request = _http.GetAsync(source.Prefix.Length == 0 ? url : source.Prefix + url,
                HttpCompletionOption.ResponseHeadersRead, _cts.Token);
        }

        /// <summary>Cancels a request that lost the race; a response that still arrives is released.</summary>
        public void Abandon()
        {
            _cts.Cancel();
            Request.ContinueWith(t =>
            {
                if (t.IsCompletedSuccessfully) t.Result.Dispose();
                Dispose();
            }, TaskScheduler.Default);
        }

        public void Dispose()
        {
            Response?.Dispose();
            _http.Dispose();
            _cts.Dispose();
        }
    }

    /// <summary>Requests the archive from every source at once and keeps the first successful response; the other
    /// requests are cancelled. Sources that fail are removed from <paramref name="sources"/>. Null when none answered.</summary>
    private static async Task<SourceAttempt?> ConnectFirstAsync(List<(string Prefix, string Name)> sources, string url,
        List<string> errors, CancellationToken token)
    {
        var waiting = sources.Select(s => new SourceAttempt(s, url, token)).ToList();
        SourceAttempt? winner = null;
        try
        {
            while (waiting.Count > 0 && winner == null)
            {
                var finished = await Task.WhenAny(waiting.Select(a => a.Request));
                var attempt = waiting.First(a => a.Request == finished);
                waiting.Remove(attempt);
                string? error = null;
                try
                {
                    attempt.Response = await attempt.Request;
                    if (attempt.Response.IsSuccessStatusCode)
                        winner = attempt;
                    else
                        error = L.F("returned {0}", (int)attempt.Response.StatusCode);
                }
                catch (OperationCanceledException) when (token.IsCancellationRequested)
                {
                    attempt.Dispose();
                    throw;
                }
                catch (OperationCanceledException)
                {
                    error = L.F("no response for {0:0} s", ConnectTimeout.TotalSeconds);
                }
                catch (Exception e)
                {
                    error = e.Message;
                }
                if (error == null) continue;
                Log.Write(L.F("Failed to download the update from {0}: {1}", attempt.Source.Name, error), "WARN");
                errors.Add($"{attempt.Source.Name}: {error}");
                sources.Remove(attempt.Source);
                attempt.Dispose();
            }
            return winner;
        }
        finally
        {
            foreach (var loser in waiting) loser.Abandon();
        }
    }

    /// <summary>Reads the response body into <paramref name="zipPath"/> and checks it against GitHub metadata: SHA-256
    /// when the Release publishes a digest, otherwise only the size. The digest comes from the GitHub API, so a mirror
    /// cannot pass off a different file.</summary>
    private static async Task ReceiveAsync(HttpResponseMessage resp, string zipPath, long expectedSize, string? expectedSha256,
        IProgress<int>? progress, Action<string>? onStage, string sourceName, CancellationToken token)
    {
        long total = resp.Content.Headers.ContentLength ?? expectedSize;
        onStage?.Invoke(L.F("Downloading from {0}…", sourceName));

        await using (Stream src = await resp.Content.ReadAsStreamAsync(token))
        await using (var dst = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
        {
            byte[] buffer = new byte[81920];
            long done = 0;
            using var idleCts = CancellationTokenSource.CreateLinkedTokenSource(token);
            idleCts.CancelAfter(IdleTimeout);
            while (true)
            {
                int read;
                try
                {
                    read = await src.ReadAsync(buffer, idleCts.Token);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    throw new TimeoutException(L.F("transfer stalled for {0:0} s", IdleTimeout.TotalSeconds));
                }
                if (read <= 0) break;
                idleCts.CancelAfter(IdleTimeout); // Reset idle timeout after each chunk.
                await dst.WriteAsync(buffer.AsMemory(0, read), token);
                done += read;
                if (total > 0) progress?.Report((int)(done * 100 / total));
            }
        }

        long actual = new FileInfo(zipPath).Length;
        if (expectedSize > 0 && actual != expectedSize)
            throw new IOException(L.F("File size mismatch: expected {0} bytes, got {1}", expectedSize, actual));
        if (expectedSha256 != null)
        {
            string hash;
            await using (var fs = File.OpenRead(zipPath)) hash = Convert.ToHexString(await SHA256.HashDataAsync(fs, token));
            if (!hash.Equals(expectedSha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(L.F("SHA-256 mismatch: expected {0}, got {1}", expectedSha256.ToLowerInvariant(), hash.ToLowerInvariant()));
        }
    }

    /// <summary>Shortens download errors for the status bar.</summary>
    private static string ShortReason(Exception e) => e switch
    {
        TimeoutException => e.Message,
        HttpRequestException { StatusCode: { } code } => L.F("returned {0}", (int)code),
        HttpRequestException => L.T("connection failed"),
        IOException => L.T("incomplete download"),
        InvalidDataException => L.T("verification failed"),
        _ => L.T("failed"),
    };

    /// <summary>
    /// Extracts the update and finds its root by locating the main executable.
    /// Rejects packages without the executable, or whose .NET version is missing, before replacing installed files.
    /// </summary>
    public static string ExtractAndVerify(string zipPath)
    {
        string extractDir = Path.Combine(Path.GetDirectoryName(zipPath)!, "extracted");
        if (Directory.Exists(extractDir)) Directory.Delete(extractDir, recursive: true);
        Directory.CreateDirectory(extractDir);

        ZipFile.ExtractToDirectory(zipPath, extractDir);

        string exeName = Path.GetFileName(Environment.ProcessPath ?? "AMD Ryzen PBO Studio.exe");
        string root = extractDir;
        if (!File.Exists(Path.Combine(root, exeName)))
        {
            // Release archives usually place the executable one directory below the archive root.
            string[] subDirs = Directory.GetDirectories(root);
            string? match = subDirs.FirstOrDefault(d => File.Exists(Path.Combine(d, exeName)));
            if (match == null)
                throw new InvalidDataException(L.F("Unexpected update package layout: {0} not found.", exeName));
            root = match;
        }

        string configName = Path.ChangeExtension(exeName, ".runtimeconfig.json");
        string config = Path.Combine(root, configName);
        if (!File.Exists(config))
            throw new InvalidDataException(L.F("Unexpected update package layout: {0} not found.", configName));
        if (RequiredRuntime(File.ReadAllText(config)) is { } required && !HasDesktopRuntime(required))
            throw new InvalidDataException(L.F("This update needs the .NET {0} Desktop Runtime, which is not installed.", required.Major));
        return root;
    }

    /// <summary>Argument the updated program is started with, followed by the pid of the instance it replaces.</summary>
    public const string AfterUpdateArg = "--after-update";

    /// <summary>Argument that keeps the updated program in the tray when the replaced instance was there.</summary>
    public const string InTrayArg = "--in-tray";

    private static string WorkDir => Path.Combine(Path.GetTempPath(), "RyzenPboStudioUpdate");

    /// <summary>Runtime data the update never touches.</summary>
    private static bool IsRuntimeData(string relativePath)
    {
        string first = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)[0];
        return first.Equals("logs", StringComparison.OrdinalIgnoreCase) || first.Equals("profiles", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Installs an extracted update over the running program and starts the new version, which waits for this process
    /// to exit. Each installed file the package replaces is first renamed to *.old (Windows allows renaming a running
    /// executable and loaded DLLs), then the new file is copied in. Any failure renames the old files back, so the
    /// installation is either complete or unchanged. Files the package lacks, logs and profiles stay as they are; the
    /// *.old files are removed when the next instance starts.
    /// </summary>
    public static void InstallAndRestart(string newVersionRoot, bool inTray)
    {
        string installDir = AppContext.BaseDirectory;
        string exePath = Environment.ProcessPath ?? Path.Combine(installDir, "AMD Ryzen PBO Studio.exe");
        var replaced = new List<(string Dest, string? Old)>();
        try
        {
            foreach (string src in Directory.EnumerateFiles(newVersionRoot, "*", SearchOption.AllDirectories))
            {
                string rel = Path.GetRelativePath(newVersionRoot, src);
                if (IsRuntimeData(rel)) continue;
                string dest = Path.Combine(installDir, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                string? old = null;
                if (File.Exists(dest))
                {
                    old = FreeOldName(dest);
                    File.Move(dest, old);
                }
                replaced.Add((dest, old));
                File.Copy(src, dest);
            }

            var start = new ProcessStartInfo(exePath) { UseShellExecute = false, WorkingDirectory = installDir };
            start.ArgumentList.Add(AfterUpdateArg);
            start.ArgumentList.Add(Environment.ProcessId.ToString());
            if (inTray) start.ArgumentList.Add(InTrayArg);
            using var process = Process.Start(start) ?? throw new InvalidOperationException(exePath);
        }
        catch
        {
            for (int i = replaced.Count - 1; i >= 0; i--)
            {
                var (dest, old) = replaced[i];
                try
                {
                    if (File.Exists(dest)) File.Delete(dest);
                    if (old != null) File.Move(old, dest);
                }
                catch (Exception e)
                {
                    Log.Write(L.F("Failed to restore {0}: {1}", dest, e.Message), "ERROR");
                }
            }
            throw;
        }
    }

    /// <summary>A free "*.old" name next to <paramref name="path"/>; a leftover that cannot be deleted gets a numbered sibling.</summary>
    private static string FreeOldName(string path)
    {
        string old = path + ".old";
        for (int n = 1; File.Exists(old); n++)
        {
            try
            {
                File.Delete(old);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                old = $"{path}.{n}.old";
            }
        }
        return old;
    }

    /// <summary>Preset folders under dram\ shipped up to 4.0.0 and replaced by the current ones.</summary>
    private static readonly string[] LegacyDramPresetDirs =
    {
        "台式海力士a代expo(超频有风险，黑屏自行扣BIOS电池)",
        "台式海力士m代expo(超频有风险，黑屏自行扣BIOS电池)",
        "笔记本expozc(超频有风险，黑屏自行扣BIOS电池)",
    };

    /// <summary>
    /// Called at startup once this is the only instance: deletes the *.old files an update left in the installation,
    /// the legacy DRAM preset folders and, right after an update, the downloaded package.
    /// </summary>
    public static void RemoveLeftovers(bool afterUpdate)
    {
        string installDir = AppContext.BaseDirectory;
        // Also covers updates installed by the 4.0.0 script, which copies the new presets but keeps the old folders.
        foreach (string name in LegacyDramPresetDirs)
        {
            try
            {
                string dir = Path.Combine(Workspace.DramDir, name);
                if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        try
        {
            foreach (string file in Directory.EnumerateFiles(installDir, "*.old", SearchOption.AllDirectories))
            {
                if (IsRuntimeData(Path.GetRelativePath(installDir, file))) continue;
                try { File.Delete(file); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
            if (afterUpdate && Directory.Exists(WorkDir)) Directory.Delete(WorkDir, recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}
