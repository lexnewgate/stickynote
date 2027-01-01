using Forms = System.Windows.Forms;
using System.Threading;
using System.Diagnostics;

namespace StickyNote;

internal sealed class Desk : Application
{
    public Store Store { get; }
    public State Data => Store.Data;
    readonly Dictionary<Note, NoteWindow> opened = [];
    readonly DispatcherTimer save = new() { Interval = TimeSpan.FromMilliseconds(350) };
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(60) };
    readonly DispatcherTimer push = new() { Interval = TimeSpan.FromSeconds(6) };
    readonly GitHub hub = new();
    CancellationTokenSource? signIn;
    public string? DeviceCode { get; private set; }
    readonly SyncEngine engine;
    HomeWindow? home;
    Forms.NotifyIcon? tray;
    bool quitting, saving, changed;
    public bool Busy { get; private set; }
    public string Status { get; private set; } = "";
    static readonly string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StickyNote");

    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, @"Local\StickyNote_Desktop_1", out bool first);
        using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\StickyNote_Show_1");
        if (!first) { signal.Set(); return; }
        try
        {
            var app = new Desk(new Store(Root));
            var registered = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => app.Dispatcher.InvokeAsync(() => app.List()), null, -1, false);
            app.Run();
            registered.Unregister(null);
        }
        catch (Exception ex) { Alert(ex); }
    }

    internal Desk(Store store)
    {
        Store = store;
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        Ui.Theme(Data.Theme);
        engine = new SyncEngine(store, hub)
        {
            Flush = Flush,
            Replacing = n =>
            {
                bool wasOpen = n.Window.Open;
                if (opened.TryGetValue(n, out var w)) w.Close();
                n.Window.Open = wasOpen;
            },
            Changed = Restore
        };
        save.Tick += (_, _) => Flush();
        poll.Tick += async (_, _) => await Sync();
        push.Tick += async (_, _) => { push.Stop(); await Sync(); };
        SessionEnding += (_, _) => { quitting = true; Flush(); };
        Exit += (_, _) => tray?.Dispose();
    }

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(T("新建便签", "New note"), null, (_, _) => New());
        menu.Items.Add(T("便签列表", "Notes list"), null, (_, _) => List());
        menu.Items.Add(T("显示所有便签", "Show all notes"), null, (_, _) => { foreach (var n in Data.Notes.Where(n => !n.Deleted)) Open(n); });
        menu.Items.Add(T("隐藏所有便签", "Hide all notes"), null, (_, _) => { foreach (var w in opened.Values) w.Hide(); });
        menu.Items.Add(T("设置", "Settings"), null, (_, _) => List(true));
        menu.Items.Add(T("退出", "Quit"), null, (_, _) => Quit());
        tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!) ?? System.Drawing.SystemIcons.Application,
            Text = "StickyNote",
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.DoubleClick += (_, _) => List();
        if (Data.Home.Open || !Data.Notes.Any(n => !n.Deleted && n.Window.Open)) List();
        Restore();
        if (Data.Notes.Count == 0) New(home);
        poll.Start();
        _ = Sync();
    }

    public void Restore()
    {
        foreach (var n in Data.Notes.Where(n => !n.Deleted && n.Window.Open && !opened.ContainsKey(n))) Open(n);
        home?.Cards();
    }
    public void List(bool settings = false)
    {
        home ??= new HomeWindow(this);
        Data.Home.Open = true;
        home.Page(settings);
        home.Reveal();
        SaveSoon();
    }
    public void HomeClosed()
    {
        home = null;
        if (!quitting) { Data.Home.Open = false; SaveSoon(); }
    }
    public void New(Window? parent = null)
    {
        var n = new Note();
        if (parent != null)
        {
            n.Window.X = parent.Left + parent.ActualWidth + 12;
            n.Window.Y = parent.Top;
            if (n.Window.X + n.Window.W > SystemParameters.WorkArea.Right)
                n.Window.X = parent.Left - n.Window.W - 12;
        }
        Data.Notes.Add(n);
        Edit(n);
        Open(n);
    }
    public NoteWindow Open(Note n)
    {
        if (!opened.TryGetValue(n, out var w))
        {
            w = new NoteWindow(this, n);
            opened.Add(n, w);
        }
        n.Window.Open = true;
        w.Reveal();
        SaveSoon();
        return w;
    }
    public void Closed(Note n)
    {
        opened.Remove(n);
        if (!quitting)
        {
            n.Window.Open = false;
            SaveSoon();
        }
    }
    public void Cycle(Window current, bool reverse)
    {
        var all = Windows.OfType<FrameWindow>().Where(x => x.IsVisible).ToList();
        if (all.Count == 0) return;
        all[(all.FindIndex(w => w == current) + (reverse ? -1 : 1) + all.Count) % all.Count].Reveal();
    }
    public void Delete(Note n)
    {
        if (Data.ConfirmDelete && MessageBox.Show(T("删除这张便签？同步后其他设备也会删除。", "Delete this note on all synced devices?"),
            "StickyNote", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        if (opened.TryGetValue(n, out var w)) w.Close();
        n.Deleted = true;
        n.Images.Clear();
        n.Body = "<p />";
        Edit(n);
        Flush();
    }
    public void Appearance()
    {
        Ui.Theme(Data.Theme);
        foreach (var w in opened.Values) w.Refresh();
        home?.Page(true);
        SaveSoon();
    }
    public void Edit(Note n)
    {
        n.Dirty = changed = true;
        n.Edited = DateTimeOffset.UtcNow;
        if (Data.Sync) { push.Stop(); push.Start(); }
        SaveSoon();
    }
    public void SaveSoon()
    {
        if (!saving && !quitting && !save.IsEnabled) save.Start();
    }
    public void Flush()
    {
        if (saving) return;
        save.Stop();
        saving = true;
        try
        {
            foreach (var w in opened.Values) w.Capture();
            Store.Save();
            if (changed) { home?.Cards(); changed = false; }
        }
        catch (Exception ex) { Alert(ex); }
        finally { saving = false; }
    }
    public void Disconnect()
    {
        if (Busy) return;
        Data.Sync = false;
        Status = "";
        Flush();
        home?.Page(true);
    }
    public void CancelLogin() => signIn?.Cancel();
    async Task Login()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(15));
        signIn = timeout;
        try
        {
            await hub.Login(code =>
            {
                DeviceCode = code;
                Status = T("复制一次性代码，在 GitHub 页面完成登录。", "Copy the one-time code and continue on GitHub.");
                home?.UpdateStatus();
            }, timeout.Token);
        }
        finally
        {
            DeviceCode = null;
            signIn = null;
            Status = T("正在同步…", "Syncing…");
            home?.UpdateStatus();
        }
    }
    public async Task Sync(bool connect = false, bool login = false)
    {
        if (Busy || !connect && !Data.Sync) return;
        Busy = true;
        Status = T("正在同步…", "Syncing…");
        home?.UpdateStatus();
        try
        {
            if (connect)
            {
                if (login) await Login();
                else
                {
                    try { await hub.Call("user"); }
                    catch (IOException) { await Login(); }
                }
                var who = await hub.Call("user");
                var owner = who["login"]!.ToString();
                if (MessageBox.Show(T($"将本机所有便签同步到 {owner}/{SyncEngine.Repo}？\n如仓库不存在，将自动创建私有仓库。",
                    $"Sync all local notes to {owner}/{SyncEngine.Repo}?\nA private repository will be created if needed."),
                    "StickyNote", MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) { Status = ""; return; }
                if (Data.UserId == 0) Data.UserId = who["id"]!.GetValue<long>();
            }
            int conflicts = await engine.Run(connect);
            Status = "";
            if (conflicts > 0)
            {
                List();
                MessageBox.Show(T("同一便签在两端被修改，已保留所有未删除的版本。", "Conflicting edits detected. All non-deleted versions were kept."), "StickyNote");
            }
        }
        catch (OperationCanceledException) { Status = T("操作已取消或超时", "Cancelled or timed out"); }
        catch (Exception ex) { Status = ex.Message; }
        finally { Busy = false; home?.UpdateStatus(); }
    }
    public void Quit()
    {
        quitting = true;
        CancelLogin();
        Flush();
        Shutdown();
    }
}
