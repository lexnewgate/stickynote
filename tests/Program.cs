using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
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
            if (args.Contains("--check-release"))
            {
                CheckRelease().GetAwaiter().GetResult();
                return 0;
            }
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
            UpdateTests().GetAwaiter().GetResult();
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
            TestTitles(app, list, w, n);
            Screenshot(list, "list");
            TestShowAll(app, list, w);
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
            Check(new Store(Root).Data.Notes.First() is { Deleted: true, Title: "" }, "delete clears title");
            app.Quit();
            return 0;
        }
        catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        finally { if (Directory.Exists(Root)) Directory.Delete(Root, true); }
    }

    static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match) yield return match;
            foreach (var nested in Descendants<T>(child)) yield return nested;
        }
    }

    static void TestShowAll(Desk app, HomeWindow list, NoteWindow first)
    {
        void Click(string hint)
        {
            var command = Descendants<Button>(list).Single(b => hint.Equals(b.ToolTip));
            command.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Pump();
        }
        var deleted = new Note { Deleted = true };
        app.Data.Notes.Add(deleted);
        var show = Ui.T("显示所有便签", "Show all notes");
        Click(show);
        var notes = app.Windows.OfType<NoteWindow>().ToArray();
        Check(notes.Length == 3 && notes.All(w => w.IsVisible) && !deleted.Window.Open, "show all opens each non-deleted note");
        Click(Ui.T("隐藏所有便签", "Hide all notes"));
        Check(list.IsVisible && notes.All(w => !w.IsVisible), "hide all keeps the list");
        Click(show);
        Check(notes.All(w => w.IsVisible) && app.Windows.OfType<NoteWindow>().Count() == 3, "show all restores existing windows");
        foreach (var note in notes.Where(w => w != first)) note.Close();
        app.Data.Notes.Remove(deleted);
    }

    static void TestTitles(Desk app, HomeWindow list, NoteWindow w, Note n)
    {
        static bool Hit(TextBox input)
        {
            var window = Window.GetWindow(input);
            var center = input.TranslatePoint(new Point(input.ActualWidth / 2, input.ActualHeight / 2), window);
            return window.InputHitTest(center) is DependencyObject hit && (hit == input || input.IsAncestorOf(hit));
        }
        string body = n.Body;
        var top = Descendants<TitleField>(w).Single().Input;
        string title = Ui.T("本周计划", "Weekly plans");
        w.Activate();
        Pump();
        Check(Hit(top), "note title receives clicks");
        var field = (TitleField)top.Parent;
        bool TitleMouse(RoutedEvent evt)
        {
            var press = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
                { RoutedEvent = evt };
            field.RaiseEvent(press);
            return press.Handled;
        }
        // WPF emits a move on capture using the physical mouse state, even for a simulated click.
        static void IgnoreMove(object sender, MouseEventArgs e) => e.Handled = true;
        field.PreviewMouseMove += IgnoreMove;
        Check(TitleMouse(UIElement.PreviewMouseLeftButtonDownEvent) && field.IsMouseCaptured && !top.IsKeyboardFocused,
            "press leaves title available for dragging");
        field.PreviewMouseMove -= IgnoreMove;
        Check(TitleMouse(UIElement.MouseLeftButtonUpEvent) && top.IsKeyboardFocused && !field.IsMouseCaptured,
            "release without dragging starts editing");
        Check(!TitleMouse(UIElement.PreviewMouseLeftButtonDownEvent), "editing preserves text selection");
        top.Text = title;
        top.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(top), 0, Key.Enter)
            { RoutedEvent = Keyboard.KeyDownEvent });
        Check(w.Editor.IsKeyboardFocusWithin, "enter returns to body");
        app.Flush();
        list.Activate();
        Pump();
        var query = Descendants<TextBox>(list).Single(t => t.Tag == null);
        query.Text = title;
        Pump();
        var card = Descendants<TitleField>(list).Single().Input;
        Check(Hit(card), "card title receives clicks");
        Check(card.Text == title && w.Title.StartsWith(title), "title in list, search and caption");
        card.Focus();
        card.Text = "临时 <&> 🚀";
        app.Flush();
        Pump();
        Check(card.IsKeyboardFocused && card.IsLoaded && top.Text == card.Text, "card keeps focus through autosave");
        card.AppendText("第二次输入");
        app.Flush();
        Check(new Store(Root).Data.Notes.First().Title == card.Text && n.Body == body, "card rename persists without changing body");
        query.Focus();
        Pump();
        Check(!Descendants<TitleField>(list).Any(), "search refreshes after editing");
        query.Clear();
        top.Clear();
        app.Flush();
        Check(n.Title == "" && n.Body == body && !n.Markdown().Contains("<!--StickyNote title-->"), "clear title and restore legacy format");
        top.Text = title;
        app.Flush();
        Pump();
        var legacyRoot = Path.Combine(Root, "legacy");
        Directory.CreateDirectory(legacyRoot);
        var legacy = new Note { Title = title, Body = "<p>正文</p>" };
        string cached = legacy.Markdown().Split('\n', 2)[1].Trim();
        File.WriteAllText(Path.Combine(legacyRoot, "notes.json"), JsonSerializer.Serialize(new
            { Notes = new[] { new { Body = body }, new { Body = cached } } }));
        var upgraded = new Store(legacyRoot).Data.Notes;
        Check(upgraded[0].Title == "" && upgraded[0].Body == body && upgraded[1].Title == title &&
            upgraded[1].Body == legacy.Body, "upgrade local notes and titles cached by older clients");
    }

    static async Task CheckRelease()
    {
        var update = await Updates.Default.Latest(new Version(1, 1, 0), default);
        Check(update?.Version == Updates.Current, "production feed offers published build to v1.1.0");
        var path = await Updates.Default.Fetch(update!, Root, new Progress<int>(), default);
        Check(Store.Hash(File.ReadAllBytes(path)) == Store.Hash(File.ReadAllBytes("artifacts/StickyNote-Setup.exe")),
            "published update matches local installer");
        Check(await Updates.Default.Latest(Updates.Current, default) == null, "current build does not prompt again");
    }

    sealed class Feed : System.Net.Http.HttpMessageHandler
    {
        public byte[] Bytes = [9, 8, 7];
        public string Digest = "sha256:" + Store.Hash([9, 8, 7]);
        public bool Preview, Draft;
        public string Url = "https://github.com/lexnewgate/stickynote/releases/download/v1.10.0/StickyNote-Setup.exe";

        protected override Task<System.Net.Http.HttpResponseMessage> SendAsync(System.Net.Http.HttpRequestMessage request, CancellationToken token)
        {
            var response = new System.Net.Http.HttpResponseMessage();
            if (request.RequestUri!.Host == "api.github.com")
                response.Content = new System.Net.Http.StringContent(JsonSerializer.Serialize(new
                {
                    tag_name = "v1.10.0", draft = Draft, prerelease = Preview,
                    assets = new[] { new { name = "StickyNote-Setup.exe", state = "uploaded", size = 3, browser_download_url = Url, digest = Digest } }
                }));
            else response.Content = new System.Net.Http.ByteArrayContent(Bytes);
            return Task.FromResult(response);
        }
    }

    static async Task UpdateTests()
    {
        var feed = new Feed();
        using var http = new System.Net.Http.HttpClient(feed);
        var service = new Updates(http);
        var current = new Version(1, 9, 0);
        var next = await service.Latest(current, default);
        Check(next?.Version == new Version(1, 10, 0), "numeric version ordering");
        Check(await service.Latest(next!.Version, default) == null &&
            await service.Latest(new Version(2, 0, 0), default) == null, "ignore same and older versions");
        feed.Preview = true;
        Check(await service.Latest(current, default) == null, "ignore prereleases");
        feed.Preview = false;
        feed.Draft = true;
        Check(await service.Latest(current, default) == null, "ignore drafts");
        feed.Draft = false;
        var cache = Path.Combine(Root, "Updates");
        var path = await service.Fetch(next, cache, new Progress<int>(), default);
        Check(File.ReadAllBytes(path).SequenceEqual(feed.Bytes), "download verified");
        Updates.Clean(cache);
        async Task Reject(Func<Task> run, string test)
        {
            try { await run(); throw new Exception("Accepted invalid update"); }
            catch (InvalidDataException) { Check(!Directory.EnumerateFiles(cache).Any(), test); }
        }
        feed.Bytes = [1, 2];
        await Reject(() => service.Fetch(next, cache, new Progress<int>(), default), "reject truncated file");
        feed.Bytes = [1, 2, 3];
        await Reject(() => service.Fetch(next, cache, new Progress<int>(), default), "reject wrong checksum");
        feed.Bytes = [1, 2, 3, 4];
        await Reject(() => service.Fetch(next, cache, new Progress<int>(), default), "reject oversized file");
        var saved = feed.Digest;
        feed.Digest = "";
        await Reject(() => service.Latest(current, default), "reject missing hash");
        feed.Digest = saved;
        feed.Url = "https://example.com/StickyNote-Setup.exe";
        await Reject(() => service.Latest(current, default), "reject unrelated asset URL");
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
        var n = new Note { Title = "计划 & 🚀 </b> -->", Body = "<p><b>StickyNote</b> · 测试 🚀</p>", Images = [a.PutImage(png)] };
        a.Data.Notes.Add(n);
        await sa.Run(true);
        Check(!n.Dirty && n.BaseSha != null, "Git commit and baseline");
        await sb.Run(true);
        var copy = b.Data.Notes.Single(x => x.Id == n.Id);
        Check(copy.Title == n.Title && copy.Body == n.Body && copy.Markdown() == n.Markdown() &&
            File.ReadAllBytes(b.Asset(n.Images[0])).SequenceEqual(png), "second device downloads title, text, formatting and image");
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
            var titleOnly = new Note { Title = "只有标题" };
            a.Data.Notes.Add(titleOnly);
            await sa.Run();
            await sb.Run();
            var received = b.Data.Notes.Single(x => x.Id == titleOnly.Id);
            Check(received.Title == titleOnly.Title && received.Preview() == "", "sync title without body");
            received.Title = "";
            received.Dirty = true;
            await sb.Run();
            await sa.Run();
            Check(a.Data.Notes.Single(x => x.Id == titleOnly.Id).Title == "", "sync title removal");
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
