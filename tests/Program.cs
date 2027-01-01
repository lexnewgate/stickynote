using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StickyNote;

class Program
{
    static readonly string Root = Path.Combine(Path.GetTempPath(), "StickyNote.Tests." + Guid.NewGuid().ToString("N"));
    static void Check(bool ok, string test)
    {
        if (!ok) throw new Exception("FAIL " + test);
        Console.WriteLine("PASS " + test);
    }

    [STAThread]
    static int Main(string[] args)
    {
        try
        {
            bool english = args.Contains("--english");
            System.Globalization.CultureInfo.CurrentUICulture = new(english ? "en-US" : "zh-CN");
            if (args.Contains("--device"))
            {
                using var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(20));
                bool displayed = false;
                try { new GitHub().Login(_ => { displayed = true; cancel.Cancel(); }, cancel.Token).GetAwaiter().GetResult(); }
                catch (Exception) when (displayed) { }
                Check(displayed, "GitHub CLI device prompt (cancelled before authentication)");
                return 0;
            }
            var icon = new System.Windows.Media.Imaging.IconBitmapDecoder(new Uri(Path.GetFullPath("src/StickyNote.ico")),
                BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            var s = new Store(Root);
            var image = s.Import(icon);
            byte[] png = File.ReadAllBytes(s.Asset(image));
            if (args.Contains("--live"))
            {
                Network(new GitHub(), png, true).GetAwaiter().GetResult();
                return 0;
            }
            Network(new Fake(), png, false).GetAwaiter().GetResult();
            s.Data.Theme = 1;
            var app = new Desk(s);
            var n = new Note { Body = "<p><b>桌面便签 · StickyNote</b></p>\n<p> </p>\n<ul><li>按 Ctrl + N 新建便签</li></ul>\n<ul><li>从剪贴板粘贴图片</li></ul>\n<ul><li><s>整理桌面</s></li></ul>", Color = 0 };
            if (english) n.Body = "<p><b>StickyNote · Quick start</b></p>\n<p> </p>\n<ul><li>Press Ctrl + N for a new note</li></ul>\n<ul><li>Paste images from the clipboard</li></ul>\n<ul><li><s>Organize the desktop</s></li></ul>";
            s.Data.Notes.Add(n);
            s.Data.Notes.Add(new Note { Color = 4, Body = "<p><b>Weekend plans</b></p>\n<p>Walk by the river, pick up coffee ☕</p>", Edited = n.Edited.AddMinutes(-10) });
            s.Data.Notes.Add(new Note { Color = 2, Images = [image], Body = english ? "<p>App icon draft</p>" : "<p>图标草稿</p>", Edited = n.Edited.AddMinutes(-60) });
            s.Data.Home.X = 50; s.Data.Home.Y = 50;
            app.List();
            var list = app.Windows.OfType<HomeWindow>().Single();
            n.Window.X = 480; n.Window.Y = 50;
            var w = app.Open(n);
            Pump();
            Check(w.IsVisible && list.IsVisible && w.Editor.ActualHeight > 0, "desktop windows");
            Check(RichText.Encode(w.Editor.Document).Contains("<ul><li><s>"), "bullet + strikethrough");
            Screenshot(list, "list");
            w.Activate();
            Pump();
            Screenshot(w, "note");
            list.Page(true);
            Pump();
            Screenshot(list, "settings");
            list.Page(false);
            Pump();
            list.Page(true);
            app.Data.Theme = 2;
            app.Appearance();
            list.Page(false);
            Pump();
            Screenshot(w, "dark");
            w.Editor.SelectAll();
            RichText.Toggle(w.Editor, 2);
            Pump();
            app.Flush();
            Check(n.Body.Contains("<u>"), "apply formatting");
            w.Editor.AppendText(" & ❤️ <end>");
            app.Flush();
            var again = new Store(Root);
            Check(again.Data.Notes.First().Preview().Contains(" & ❤️ <end>") && again.Data.Notes.First().Window.Open, "restart, UTF-8 and window state");
            Check(again.Load(image).PixelWidth == 256, "PNG saved and loaded");
            w.Close();
            Check(!n.Window.Open && !n.Deleted, "close keeps note");
            app.Open(n);
            app.Data.ConfirmDelete = false;
            app.Delete(n);
            Check(new Store(Root).Data.Notes.First().Deleted, "delete persists");
            app.Quit();
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { if (Directory.Exists(Root)) Directory.Delete(Root, true); }
    }

    static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
    static void Screenshot(Window w, string name)
    {
        var visual = w;
        var bmp = new RenderTargetBitmap((int)visual.ActualWidth, (int)visual.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        bmp.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bmp));
        Directory.CreateDirectory("artifacts");
        using var stream = File.Create($"artifacts/{name}.png");
        encoder.Save(stream);
    }

    static async Task Network(IApi api, byte[] png, bool live)
    {
        var a = new Store(Path.Combine(Root, "a"));
        var b = new Store(Path.Combine(Root, "b"));
        var sa = new SyncEngine(a, api);
        var sb = new SyncEngine(b, api);
        var n = new Note { Body = "<p><b>StickyNote</b> · 测试 🚀</p>", Images = [a.PutImage(png)] };
        a.Data.Notes.Add(n);
        await sa.Run(true);
        Check(!n.Dirty && n.BaseSha != null, "Git commit and baseline");
        await sb.Run(true);
        var copy = b.Data.Notes.Single(x => x.Id == n.Id);
        Check(copy.Markdown() == n.Markdown() && File.ReadAllBytes(b.Asset(n.Images[0])).SequenceEqual(png), "second device downloads text, formatting and image");
        copy.Body = "<p>Updated</p>";
        copy.Dirty = true;
        await sb.Run();
        if (!live)
        {
            n.Body = "<p>Concurrent</p>";
            n.Dirty = true;
            int conflicts = await sa.Run();
            Check(conflicts == 1 && a.Data.Notes.Count == 2 && a.Data.Notes.Any(x => x.Body == copy.Body), "offline conflict keeps both versions");
            await sb.Run();
            Check(b.Data.Notes.Count == 2, "conflict copy synchronized");
            var fake = (Fake)api;
            fake.IsPrivate = false;
            try { await sa.Run(); throw new Exception("Public repo accepted"); }
            catch (IOException) { Check(true, "public repository refused"); }
            fake.IsPrivate = true;
            a.Data.UserId = 99;
            try { await sa.Run(); throw new Exception("Account switch accepted"); }
            catch (IOException) { Check(true, "account switch refused"); }
            a.Data.UserId = 1;
        }
        else
        {
            await sa.Run();
            Check(a.Data.Notes.Single(x => x.Id == n.Id).Body == copy.Body, "remote revision applied");
        }
        copy.Images.Clear();
        copy.Dirty = copy.Deleted = true;
        await sb.Run();
        await sa.Run();
        Check(a.Data.Notes.Single(x => x.Id == copy.Id).Deleted, "deletion propagated");
    }
}

class Fake : IApi
{
    public bool IsPrivate = true;
    readonly Dictionary<string, string> blobs = [];
    readonly Dictionary<string, string> files = [];
    public Task<JsonNode> Call(string url, object? body = null, string method = "POST")
    {
        var json = JsonSerializer.SerializeToNode(body);
        if (url.EndsWith("/git/trees"))
            foreach (var entry in json!["tree"]!.AsArray())
            {
                string key = entry!["path"]!.ToString();
                if (entry["content"] != null)
                {
                    var bytes = Encoding.UTF8.GetBytes(entry["content"]!.ToString());
                    files[key] = Store.Hash(bytes);
                    blobs[files[key]] = Convert.ToBase64String(bytes);
                }
                else files[key] = entry["sha"]!.ToString();
            }
        if (url.EndsWith("/git/blobs")) blobs["blob"] = json!["content"]!.ToString();
        object response = url switch
        {
            "user" => new { login = "demo", id = 1 },
            "repos/demo/stickynote-data" => new { id = 2, owner = new { id = 1 }, @private = IsPrivate, visibility = "private", default_branch = "main" },
            _ when url.Contains("/git/trees") => new { truncated = false, sha = "tree", tree = files.Select(pair => new { type = "blob", path = pair.Key, sha = pair.Value }) },
            _ when url.Contains("/git/blobs/") => new { content = blobs[url.Split('/').Last()] },
            _ when url.EndsWith("/git/blobs") => new { sha = "blob" },
            _ => new { sha = "head", commit = new { tree = new { sha = "tree" } } }
        };
        return Task.FromResult(JsonSerializer.SerializeToNode(response)!);
    }
}
