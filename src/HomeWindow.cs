using Microsoft.Win32;
using System.Diagnostics;

namespace StickyNote;

internal sealed class HomeWindow : FrameWindow
{
    readonly StackPanel cards = new();
    readonly StackPanel status = new();
    readonly StackPanel updatePanel = new();
    readonly TextBlock updateMessage = Label("", 13, Muted);
    bool? showingCancel;
    readonly TextBox query = new();
    bool refreshPending;
    bool settings;
    string Heading => settings ? T("设置", "Settings") : T("便签", "Sticky Notes");
    public HomeWindow(Desk app) : base(app, app.Data.Home, 320, 320)
    {
        Closed += (_, _) => App.HomeClosed();
        query.TextChanged += (_, _) => Cards();
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (settings) Page(false);
                query.Focus();
                query.SelectAll();
                e.Handled = true;
            }
            if (e.Key == Key.Escape && !cards.IsKeyboardFocusWithin)
            {
                if (settings) Page(false);
                else query.Clear();
            }
            if (e.Key == Key.Enter && query.IsFocused && Matches().FirstOrDefault() is Note first) App.Open(first);
        };
    }
    public void Page(bool showSettings)
    {
        settings = showSettings;
        Background = Ui.Panel;
        Title = Heading + " · StickyNote";
        var body = new DockPanel();
        var bar = Bar();
        bar.Add(settings ? IconButton("\uE72B", T("返回", "Back"), () => Page(false)) :
            IconButton("\uE710", T("新建便签", "New note") + "  Ctrl+N", () => App.New(this)), Dock.Left);
        bar.Add(IconButton("\uE8BB", T("关闭", "Close"), Close), Dock.Right);
        if (!settings) bar.Add(IconButton("\uE713", T("设置", "Settings"), () => Page(true)), Dock.Right);
        bar.Add(new Border());
        body.Add(bar);
        var header = new DockPanel { Margin = new(17, 3, 12, 14) };
        if (!settings)
        {
            Button Command(string label, string hint, Action action)
            {
                var b = Btn(Label(label, 13, Accent), hint, action, double.NaN, 30);
                b.Padding = new(6, 0, 6, 0);
                return b;
            }
            header.Add(Command(T("隐藏全部", "Hide all"), T("隐藏所有便签", "Hide all notes"), App.HideAllNotes), Dock.Right);
            header.Add(Command(T("显示全部", "Show all"), T("显示所有便签", "Show all notes"), App.ShowAllNotes), Dock.Right);
        }
        header.Add(Label(Heading, 26, Text, true));
        body.Add(header);
        if (!settings)
        {
            if (query.Parent is Grid previous) previous.Children.Remove(query);
            var field = new Grid();
            query.BorderThickness = new(0);
            query.Background = Brushes.Transparent;
            query.Foreground = query.CaretBrush = Text;
            query.FontSize = 14;
            query.VerticalContentAlignment = VerticalAlignment.Center;
            query.Padding = new(9, 0, 38, 0);
            var hint = Label(T("搜索…", "Search…"), 14, Muted);
            hint.Margin = new(11, 0, 0, 0);
            hint.IsHitTestVisible = false;
            var action = IconButton("\uE721", T("搜索", "Search") + "  Ctrl+F", () => { query.Clear(); query.Focus(); }, Muted);
            action.HorizontalAlignment = HorizontalAlignment.Right;
            void SearchStyle()
            {
                hint.Visibility = query.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;
                ((TextBlock)action.Content).Text = query.Text.Length == 0 ? "\uE721" : "\uE8BB";
            }
            TextChangedEventHandler listener = (_, _) => SearchStyle();
            query.TextChanged += listener;
            field.Unloaded += (_, _) => query.TextChanged -= listener;
            SearchStyle();
            field.Children.Add(hint);
            field.Children.Add(query);
            field.Children.Add(action);
            body.Add(new Border { Background = Field, Margin = new(17, 0, 17, 14), Child = field, CornerRadius = new(4) });
            if (cards.Parent is ScrollViewer old) old.Content = null;
            body.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = cards });
            Cards();
        }
        else body.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = Settings() });
        Content = body;
    }

    IEnumerable<Note> Matches() => App.Data.Notes.Where(n => !n.Deleted &&
        (query.Text.Length == 0 || n.Title.Contains(query.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)
            || n.Preview().Contains(query.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)))
        .OrderByDescending(n => n.Edited);
    public void Cards()
    {
        if (settings) return;
        // Autosave and sync can refresh the list mid-keystroke. Keep the active editor
        // in place until focus leaves it, even if its new title no longer matches.
        if (cards.IsKeyboardFocusWithin && Keyboard.FocusedElement is TextBox { Tag: Note editing }
            && !editing.Deleted && App.Data.Notes.Contains(editing))
        {
            refreshPending = true;
            return;
        }
        refreshPending = false;
        cards.Children.Clear();
        foreach (var n in Matches())
        {
            var content = new StackPanel();
            var header = new DockPanel();
            var ink = Ink(n.Color);
            var when = n.Edited.LocalDateTime;
            var time = Label(when.ToString(when.Date == DateTime.Today ? "HH:mm" : "yyyy/MM/dd"), 12, ink);
            time.Opacity = .72;
            header.Add(time, Dock.Left);
            var menu = new ContextMenu();
            menu.Items.Add(Item(T("打开", "Open"), () => App.Open(n)));
            menu.Items.Add(Item(T("删除便签", "Delete note"), () => App.Delete(n)));
            var more = Btn(Symbol("\uE712", ink, 15), T("更多", "More"), () => menu.IsOpen = true, 30, 24);
            menu.PlacementTarget = more;
            header.Add(more, Dock.Right);
            var title = new TitleField(App, n, () => query.Focus(), hintTarget: content) { Margin = new(10, 0, 4, 0) };
            title.Input.Tag = n;
            title.Input.LostKeyboardFocus += (_, _) => Dispatcher.InvokeAsync(() =>
            {
                if (refreshPending) Cards();
            });
            header.Add(title);
            content.Children.Add(header);
            if (n.Images.Count != 0)
            {
                var gallery = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 5, 0, 2) };
                foreach (var id in n.Images.Take(3))
                    gallery.Children.Add(new Image { Source = App.Store.Load(id, 150), Width = 77, Height = 54, Stretch = Stretch.UniformToFill, Margin = new(0, 0, 5, 0) });
                content.Children.Add(gallery);
            }
            string preview = n.Preview();
            var text = Label(preview.Length == 0 && n.Images.Count == 0 && string.IsNullOrWhiteSpace(n.Title)
                ? T("空白便签", "Empty note") : preview, 15, ink);
            text.MaxHeight = 82;
            text.LineHeight = 20;
            text.TextTrimming = TextTrimming.CharacterEllipsis;
            text.Margin = new(0, 4, 0, 4);
            if (preview.Length == 0) text.Opacity = .6;
            content.Children.Add(text);
            var card = Btn(content, T("打开便签", "Open note"), () => App.Open(n), double.NaN, double.NaN);
            card.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            card.Background = Paper(n.Color);
            card.ContextMenu = menu;
            card.Margin = new(17, 0, 17, 10);
            card.Padding = new(13, 7, 7, 12);
            cards.Children.Add(card);
        }
        if (cards.Children.Count == 0)
        {
            var empty = Label(query.Text.Length == 0 ? T("按 Ctrl+N 新建便签", "Press Ctrl+N to create a note") : T("未找到便签", "No matching notes"), 15, Muted);
            empty.HorizontalAlignment = HorizontalAlignment.Center;
            empty.Margin = new(0, 54, 0, 0);
            cards.Children.Add(empty);
        }
    }

    StackPanel Settings()
    {
        var panel = new StackPanel { Margin = new(18, 0, 18, 18) };
        void Section(string title)
        {
            var label = Label(title, 16, Text, true);
            label.Margin = new(0, 12, 0, 7);
            panel.Children.Add(label);
        }
        Section(T("GitHub 同步", "GitHub sync"));
        if (status.Parent is StackPanel old) old.Children.Remove(status);
        panel.Children.Add(status);
        UpdateStatus();
        Section(T("外观", "Appearance"));
        var themes = new StackPanel { Orientation = Orientation.Horizontal };
        string[] options = [T("跟随系统", "System"), T("浅色", "Light"), T("深色", "Dark")];
        for (int i = 0; i < options.Length; i++)
        {
            int index = i;
            var b = ActionButton(options[i], () => { App.Data.Theme = index; App.Appearance(); }, App.Data.Theme == index);
            b.Margin = new(0, 0, 6, 0);
            themes.Children.Add(b);
        }
        panel.Children.Add(themes);
        var fonts = new StackPanel { Orientation = Orientation.Horizontal, Margin = new(0, 5, 0, 0) };
        void Size(int d) { App.Data.FontSize = Math.Clamp(App.Data.FontSize + d, 12, 32); App.Appearance(); }
        fonts.Children.Add(Label(T("字号   ", "Text size   ")));
        fonts.Children.Add(IconButton("\uE738", T("缩小", "Smaller"), () => Size(-1)));
        fonts.Children.Add(Label("  " + App.Data.FontSize + "  "));
        fonts.Children.Add(IconButton("\uE710", T("放大", "Larger"), () => Size(1)));
        panel.Children.Add(fonts);
        Section(T("常规", "General"));
        void Check(string title, bool on, Action<bool> handler)
        {
            var box = new CheckBox { Content = title, IsChecked = on, Foreground = Text, Margin = new(0, 5, 0, 7), FontSize = 14 };
            box.Click += (_, _) => handler(box.IsChecked == true);
            panel.Children.Add(box);
        }
        Check(T("自动检查新版本", "Automatically check for updates"), App.Data.AutoUpdate,
            b => { App.Data.AutoUpdate = b; App.SaveSoon(); });
        Check(T("删除前询问", "Confirm before deleting"), App.Data.ConfirmDelete, b => { App.Data.ConfirmDelete = b; App.SaveSoon(); });
        const string key = @"Software\Microsoft\Windows\CurrentVersion\Run";
        Check(T("登录 Windows 时启动", "Start when I sign in to Windows"),
            Registry.GetValue(@"HKEY_CURRENT_USER\" + key, "StickyNote", null) != null, b =>
            {
                try
                {
                    using var run = Registry.CurrentUser.CreateSubKey(key);
                    if (b) run.SetValue("StickyNote", "\"" + Environment.ProcessPath + "\"");
                    else run.DeleteValue("StickyNote", false);
                }
                catch (Exception ex) { Alert(ex); }
            });
        Section("StickyNote  v" + Updates.Current);
        if (updatePanel.Parent is StackPanel other) other.Children.Remove(updatePanel);
        panel.Children.Add(updatePanel);
        showingCancel = null;
        ShowUpdate();
        panel.Children.Add(ActionButton(T("退出 StickyNote", "Quit StickyNote"), App.Quit));
        return panel;
    }

    public void ShowUpdate()
    {
        if (!settings) return;
        updateMessage.Text = App.UpdateStatus;
        updateMessage.Foreground = Muted;
        updateMessage.Visibility = App.UpdateStatus.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        // Keep the same Cancel button under the mouse while progress changes.
        if (showingCancel == App.Checking)
        {
            if (App.Installing) updatePanel.BringIntoView();
            return;
        }
        showingCancel = App.Checking;
        updatePanel.Children.Clear();
        updatePanel.Children.Add(updateMessage);
        if (App.Checking)
            updatePanel.Children.Add(ActionButton(T("取消更新", "Cancel update"), App.CancelUpdate));
        else
            updatePanel.Children.Add(ActionButton(T("检查更新", "Check for updates"), async () => await App.CheckUpdate(true)));
        if (App.Installing) updatePanel.BringIntoView();
    }

    public void UpdateStatus()
    {
        if (!settings) return;
        status.Children.Clear();
        void Detail(string s) => status.Children.Add(Label(s, 13, Muted));
        if (App.Data.Sync)
        {
            Detail($"{App.Data.Account}/{SyncEngine.Repo}");
            if (App.Data.LastSync is DateTimeOffset dt) Detail(T("上次同步  ", "Last sync  ") + dt.LocalDateTime.ToString("g"));
        }
        else Detail(T("便签保存在本机。连接后将通过 GitHub CLI 同步到自己的私有仓库 stickynote-data。",
            "Notes are local. Connect with GitHub CLI to sync to your private stickynote-data repository."));
        if (App.Status != "") status.Children.Add(Label(App.Status, 13, Accent));
        if (App.DeviceCode is string code)
        {
            status.Children.Add(Label(code, 24, Text, true));
            status.Children.Add(ActionButton(T("复制并打开 GitHub", "Copy and open GitHub"), () =>
            {
                try
                {
                    Clipboard.SetText(code);
                    Process.Start(new ProcessStartInfo("https://github.com/login/device") { UseShellExecute = true });
                }
                catch (Exception ex) { Alert(ex); }
            }, true));
            status.Children.Add(ActionButton(T("取消", "Cancel"), App.CancelLogin));
        }
        if (App.Busy) return;
        if (App.Data.Sync)
        {
            status.Children.Add(ActionButton(T("立即同步", "Sync now"), async () => await App.Sync(), true));
            status.Children.Add(ActionButton(T("暂停同步", "Pause sync"), App.Disconnect));
        }
        else status.Children.Add(ActionButton(T("连接 GitHub", "Connect GitHub"), async () => await App.Sync(true), true));
        if (App.Status != "") status.Children.Add(ActionButton(T("重新登录 GitHub", "Sign in again"), async () => await App.Sync(true, true)));
    }
}
