using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace StickyNote;

internal interface IApi
{
    Task<JsonNode> Call(string url, object? body = null, string method = "POST");
}

internal sealed class GitHub : IApi
{
    static ProcessStartInfo Command(params string[] args)
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "tools", "gh.exe");
        var info = new ProcessStartInfo(File.Exists(bundled) ? bundled : "gh.exe")
        {
            WorkingDirectory = AppContext.BaseDirectory
        };
        foreach (var s in args) info.ArgumentList.Add(s);
        return info;
    }

    public async Task Login(Action<string> showCode, System.Threading.CancellationToken cancel)
    {
        var info = Command("auth", "login", "--web", "--clipboard=false", "--hostname", "github.com", "--git-protocol", "https");
        info.CreateNoWindow = true;
        info.RedirectStandardInput = info.RedirectStandardError = info.RedirectStandardOutput = true;
        info.Environment["NO_COLOR"] = "1";
        using var p = Process.Start(info) ?? throw new IOException("GitHub CLI");
        p.StandardInput.Close();
        using var registration = cancel.Register(() => { if (!p.HasExited) p.Kill(); });
        var stdout = p.StandardOutput.ReadToEndAsync();
        while (await p.StandardError.ReadLineAsync(cancel) is string line)
        {
            var code = Regex.Match(line, @"one-time code[: (]+([A-Z0-9]{4}-[A-Z0-9]{4})", RegexOptions.IgnoreCase);
            if (code.Success) showCode(code.Groups[1].Value);
        }
        await stdout;
        await p.WaitForExitAsync(cancel);
        if (p.ExitCode != 0) throw new IOException(T("登录已取消或失败", "Sign-in cancelled or failed"));
    }

    // gh owns the login. No OAuth secrets or access tokens are handled by StickyNote.
    public async Task<JsonNode> Call(string url, object? body = null, string method = "POST")
    {
        var info = Command("api", "--hostname", "github.com", url);
        if (body != null)
            foreach (var a in new[] { "--method", method, "--input", "-", "-H", "Content-Type: application/json" })
                info.ArgumentList.Add(a);
        info.CreateNoWindow = true;
        info.RedirectStandardInput = info.RedirectStandardOutput = info.RedirectStandardError = true;
        info.StandardInputEncoding = info.StandardOutputEncoding = info.StandardErrorEncoding = new UTF8Encoding(false);
        info.Environment["GH_PROMPT_DISABLED"] = "1";
        using var p = Process.Start(info) ?? throw new IOException("GitHub CLI");
        var output = p.StandardOutput.ReadToEndAsync();
        var error = p.StandardError.ReadToEndAsync();
        using var timeout = new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(90));
        try
        {
            if (body != null) await p.StandardInput.WriteAsync(JsonSerializer.Serialize(body).AsMemory(), timeout.Token);
            p.StandardInput.Close();
            await p.WaitForExitAsync(timeout.Token);
        }
        catch
        {
            if (!p.HasExited) p.Kill();
            throw;
        }
        string text = await output, stderr = await error;
        if (p.ExitCode != 0)
        {
            if (stderr.Contains("HTTP 404")) throw new FileNotFoundException("GitHub 404");
            var http = Regex.Match(stderr, @"HTTP \d{3}").Value;
            throw new IOException("GitHub " + http + T(" 请检查网络和登录状态", " Check your connection and sign-in"));
        }
        return JsonNode.Parse(text) ?? throw new InvalidDataException();
    }
}

internal sealed class SyncEngine(Store store, IApi api)
{
    public const string Repo = "stickynote-data";
    State Data => store.Data;
    public Action? Flush;
    public Action<Note>? Replacing;
    public Action? Changed;

    static string Value(JsonNode node, string key) => node[key]!.GetValue<string>();
    static string Sha(JsonNode node) => Value(node, "sha");
    static string ImagePath(string id) => $"assets/{id}.png";

    public async Task<int> Run(bool connect = false)
    {
        var user = await api.Call("user");
        string login = Value(user, "login");
        long uid = user["id"]!.GetValue<long>();
        if (Data.UserId != 0 && Data.UserId != uid)
            throw new IOException(T("账号已变化，已停止同步", "Account changed. Sync stopped."));
        string path = $"repos/{login}/{Repo}";
        JsonNode repo;
        try { repo = await api.Call(path); }
        catch (FileNotFoundException) when (connect && Data.RepoId == 0)
        {
            repo = await api.Call("user/repos", new { name = Repo, @private = true, auto_init = true });
        }
        long rid = repo["id"]!.GetValue<long>();
        if (repo["private"]!.GetValue<bool>() != true || Value(repo, "visibility") != "private" ||
            repo["owner"]!["id"]!.GetValue<long>() != uid || (Data.RepoId != 0 && rid != Data.RepoId))
            throw new IOException(T("仓库非私有或归属已变，已停止同步", "Repository privacy or identity changed. Sync stopped."));
        Data.Account = login;
        Data.UserId = uid;
        Data.RepoId = rid;
        Data.Sync = true;
        store.Save();
        string branch = Value(repo, "default_branch");
        if (!Regex.IsMatch(branch, @"^[a-zA-Z0-9_./-]+$")) throw new InvalidDataException("Branch name");
        var head = await api.Call($"{path}/commits/{branch}");
        string tree = Sha(head["commit"]!["tree"]!);
        var index = await api.Call($"{path}/git/trees/{tree}?recursive=1");
        if (index["truncated"]!.GetValue<bool>()) throw new IOException("Repository tree too large");
        var files = index["tree"]!.AsArray().Where(x => x?["type"]?.ToString() == "blob")
            .ToDictionary(x => Value(x!, "path"), x => Sha(x!));
        async Task<byte[]> Blob(string sha)
            => Convert.FromBase64String(Value(await api.Call($"{path}/git/blobs/{sha}"), "content"));

        int conflicts = 0;
        foreach (var (name, sha) in files)
        {
            var match = Regex.Match(name, @"^notes/([a-f0-9]{32})\.md$");
            if (!match.Success) continue;
            var id = match.Groups[1].Value;
            var old = Data.Notes.Find(n => n.Id == id);
            if (old?.BaseSha == sha) continue;
            var remote = Note.Read(id, sha, Encoding.UTF8.GetString(await Blob(sha)));
            foreach (string image in remote.Images)
                if (!File.Exists(store.Asset(image))) store.PutImage(await Blob(files[ImagePath(image)]), image);

            // The editor can change while the network request is pending.
            Flush?.Invoke();
            if (old != null)
            {
                if (old.Markdown() == remote.Markdown())
                {
                    old.BaseSha = sha;
                    old.Dirty = false;
                    continue;
                }
                if (old.Dirty && !old.Deleted)
                {
                    old.Id = Guid.NewGuid().ToString("N");
                    old.BaseSha = null;
                    conflicts++;
                }
                else
                {
                    if (old.Dirty) conflicts++;
                    Replacing?.Invoke(old);
                    remote.Window = old.Window;
                    if (remote.Deleted) remote.Window.Open = false;
                    Data.Notes.Remove(old);
                }
            }
            Data.Notes.Add(remote);
            store.Save();
            Changed?.Invoke();
        }

        Flush?.Invoke();
        // Snapshot exactly the bytes being committed. A later edit must stay dirty.
        var pending = Data.Notes.Where(n => n.Dirty &&
            (n.BaseSha != null || (!n.Deleted && (n.Images.Count > 0 || !string.IsNullOrWhiteSpace(n.Title) || n.Preview().Length > 0)))).Select(n =>
            (Note: n, Text: n.Markdown(), Images: n.Images.ToArray())).ToArray();
        if (pending.Length > 0)
        {
            var entries = new List<object>();
            foreach (var image in pending.SelectMany(p => p.Images).Distinct())
            {
                string name = ImagePath(image);
                if (files.ContainsKey(name)) continue;
                var blob = await api.Call($"{path}/git/blobs", new
                {
                    encoding = "base64",
                    content = Convert.ToBase64String(File.ReadAllBytes(store.Asset(image)))
                });
                entries.Add(new { path = name, mode = "100644", type = "blob", sha = Sha(blob) });
            }
            foreach (var p in pending)
                entries.Add(new { path = p.Note.Path, mode = "100644", type = "blob", content = p.Text });
            var next = await api.Call($"{path}/git/trees", new { base_tree = tree, tree = entries });
            var hashes = next["tree"]!.AsArray().ToDictionary(x => Value(x!, "path"), x => Sha(x!));
            if (pending.Any(p => !hashes.ContainsKey(p.Note.Path)))
            {
                var full = await api.Call($"{path}/git/trees/{Sha(next)}?recursive=1");
                hashes = full["tree"]!.AsArray().ToDictionary(x => Value(x!, "path"), x => Sha(x!));
            }
            var commit = await api.Call($"{path}/git/commits", new
            {
                tree = Sha(next),
                parents = new[] { Sha(head) },
                message = $"Sync {pending.Length} note(s)"
            });
            await api.Call($"{path}/git/refs/heads/{branch}", new { sha = Sha(commit), force = false }, "PATCH");
            foreach (var p in pending)
            {
                p.Note.BaseSha = hashes[p.Note.Path];
                p.Note.Dirty = p.Text != p.Note.Markdown();
            }
        }
        Data.LastSync = DateTimeOffset.Now;
        store.Save();
        return conflicts;
    }
}
