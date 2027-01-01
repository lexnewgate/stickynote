using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;

namespace StickyNote;

internal sealed record Release(Version Version, Uri Url, string Sha256, long Size);

internal sealed class Updates(HttpClient client)
{
    internal const string Project = "lexnewgate/stickynote";
    const string Installer = "StickyNote-Setup.exe";
    const long MaxBytes = 300L * 1024 * 1024;
    internal static readonly Version Current = new(typeof(Desk).Assembly.GetName().Version!.ToString(3));
    public static readonly Updates Default = new(new HttpClient { Timeout = TimeSpan.FromSeconds(30) });

    public async Task<Release?> Latest(Version current, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"https://api.github.com/repos/{Project}/releases/latest");
        request.Headers.UserAgent.ParseAdd($"StickyNote/{Current}");
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var response = await client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(token));
        var data = json.RootElement;
        if (data.GetProperty("draft").GetBoolean() || data.GetProperty("prerelease").GetBoolean()) return null;
        string tag = data.GetProperty("tag_name").GetString() ?? "";
        if (!Regex.IsMatch(tag, @"\Av\d+\.\d+\.\d+\z") || !Version.TryParse(tag[1..], out var version))
            throw new InvalidDataException("Invalid release tag");
        if (version <= current) return null;

        // Never execute a URL or arguments supplied by release notes.
        var expected = $"https://github.com/{Project}/releases/download/{tag}/{Installer}";
        foreach (var asset in data.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != Installer ||
                asset.GetProperty("state").GetString() != "uploaded" ||
                asset.GetProperty("browser_download_url").GetString() != expected) continue;
            string digest = asset.GetProperty("digest").GetString() ?? "";
            long size = asset.GetProperty("size").GetInt64();
            if (size > 0 && size <= MaxBytes && Regex.IsMatch(digest, @"\Asha256:[0-9a-fA-F]{64}\z"))
                return new Release(version, new Uri(expected), digest[7..], size);
        }
        throw new InvalidDataException(T("新版本缺少可验证的安装包", "No verifiable installer in the release"));
    }

    public async Task<string> Fetch(Release release, string folder, IProgress<int> progress, CancellationToken token)
    {
        Directory.CreateDirectory(folder);
        var file = Path.Combine(folder, $"StickyNote-{Guid.NewGuid():N}.exe");
        using var request = new HttpRequestMessage(HttpMethod.Get, release.Url);
        request.Headers.UserAgent.ParseAdd($"StickyNote/{Current}");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        try
        {
            await using var input = await response.Content.ReadAsStreamAsync(token);
            await using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[81920];
            int count, last = -1;
            long bytes = 0;
            while ((count = await input.ReadAsync(buffer, token)) > 0)
            {
                bytes += count;
                if (bytes > release.Size) throw new InvalidDataException("Invalid download size");
                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), token);
                int percent = (int)(bytes * 100 / release.Size);
                if (percent != last) progress.Report(last = percent);
            }
            if (bytes != release.Size || !Convert.ToHexString(hash.GetHashAndReset())
                .Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException(T("更新校验失败，已取消安装", "Update verification failed. Installation cancelled."));
            return file;
        }
        catch
        {
            File.Delete(file);
            throw;
        }
    }

    public static void Launch(string path)
    {
        var start = new ProcessStartInfo(path) { UseShellExecute = false };
        foreach (string flag in new[] { "/UPDATE=1", "/SILENT", "/NORESTART" })
            start.ArgumentList.Add(flag);
        using var installer = Process.Start(start) ?? throw new IOException("StickyNote Setup");
    }

    public static void Clean(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return;
            foreach (var file in Directory.EnumerateFiles(folder, "StickyNote-*.exe"))
                if (Regex.IsMatch(Path.GetFileName(file), @"\AStickyNote-[a-f0-9]{32}\.exe\z"))
                    File.Delete(file);
        }
        catch (IOException) { } // Windows may still have the installer open during restart.
        catch (UnauthorizedAccessException) { }
    }
}
