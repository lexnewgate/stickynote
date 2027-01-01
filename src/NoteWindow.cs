using System.Windows.Controls.Primitives;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace StickyNote;

internal sealed class NoteWindow : FrameWindow
{
    internal readonly RichTextBox Editor = new()
    {
        Background = Brushes.Transparent,
        BorderThickness = new(0),
        Padding = new(0),
        Margin = new(12, 6, 7, 5),
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        AcceptsTab = true,
        AllowDrop = true,
        UndoLimit = 300
    };
    readonly Note note;
    readonly DockPanel body = new();
    readonly DockPanel bar;
    TitleField titleField = null!;
    readonly UniformGrid format = new() { Rows = 1, Columns = 6, Height = 38, Margin = new(6, 0, 6, 3) };
    readonly StackPanel images = new() { Orientation = Orientation.Horizontal };
    readonly ScrollViewer gallery = new() { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled };
    bool modified;
    public NoteWindow(Desk app, Note n) : base(app, n.Window, 278, 206)
    {
        note = n;
        bar = Bar();
        body.Add(bar);
        body.Add(format, Dock.Bottom);
        gallery.Content = images;
        body.Add(gallery);
        body.Add(Editor);
        Content = body;
        Editor.Document = RichText.Decode(n);
        Editor.TextChanged += (_, _) =>
        {
            modified = true;
            App.SaveSoon();
        };
        Editor.SelectionChanged += (_, _) => Highlight();
        DataObject.AddPastingHandler(Editor, (_, e) =>
        {
            var data = e.DataObject;
            if (data.GetDataPresent(DataFormats.Bitmap) && data.GetData(DataFormats.Bitmap) is BitmapSource bitmap)
            {
                e.CancelCommand();
                AddImage(bitmap);
            }
            else if (data.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText;
            else e.CancelCommand();
        });
        Editor.PreviewDragOver += (_, e) =>
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; }
        };
        Editor.PreviewDrop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is string[] files) { e.Handled = true; Import(files); }
        };
        PreviewKeyDown += (_, e) =>
        {
            if (titleField.IsKeyboardFocusWithin) return;
            if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.L)
            {
                Toggle(4);
                e.Handled = true;
                return;
            }
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            int which = e.Key switch { Key.B => 0, Key.I => 1, Key.U => 2, Key.T => 3, Key.L => 4, _ => -1 };
            if (which >= 0) Toggle(which);
            else if (e.Key == Key.D) App.Delete(note);
            else if (e.Key == Key.P) Pin();
            else return;
            e.Handled = true;
        };
        Loaded += (_, _) => Editor.Focus();
        Activated += (_, _) => VisibilityChanged();
        Deactivated += (_, _) => VisibilityChanged();
        MouseEnter += (_, _) => VisibilityChanged();
        MouseLeave += (_, _) => VisibilityChanged();
        Closing += (_, _) => Capture();
        Closed += (_, _) => App.Closed(note);
        Refresh();
        Gallery();
    }
    void VisibilityChanged()
    {
        bool show = IsActive || IsMouseOver;
        foreach (UIElement child in bar.Children)
            child.Visibility = show || child == titleField && !string.IsNullOrWhiteSpace(note.Title)
                ? Visibility.Visible : Visibility.Hidden;
        format.Visibility = show ? Visibility.Visible : Visibility.Hidden;
        bar.Background = show ? Paint(Swatches[note.Color]) : Brushes.Transparent;
        if (Dark && show) bar.Background = Paint("#33FFFFFF");
    }
    void Pin()
    {
        note.Window.Pinned = Topmost = !Topmost;
        App.SaveSoon();
        Refresh();
    }
    public void Refresh()
    {
        var ink = Ink(note.Color);
        Background = Paper(note.Color);
        Editor.Foreground = Editor.CaretBrush = ink;
        Editor.FontSize = App.Data.FontSize;
        Editor.Document.FontSize = App.Data.FontSize;
        Editor.Document.FontFamily = FontFamily;
        Editor.Document.Foreground = ink;
        bar.Children.Clear();
        bar.Add(IconButton("\uE710", T("新建便签", "New note") + "  Ctrl+N", () => App.New(this), ink), Dock.Left);
        bar.Add(IconButton("\uE8BB", T("关闭", "Close") + "  Ctrl+W", Close, ink), Dock.Right);
        var more = IconButton("\uE712", T("更多", "More"), Menu, ink);
        bar.Add(more, Dock.Right);
        if (Topmost) bar.Add(IconButton("\uE718", T("取消置顶", "Unpin"), Pin, ink), Dock.Right);
        // The gap stays draggable even while selecting text in the title.
        titleField = new TitleField(App, note, () => Editor.Focus(), 15) { Margin = new(0, 5, 44, 4) };
        EnableTitleDrag(titleField);
        bar.Add(titleField);
        format.Children.Clear();
        string[] titles = [T("加粗", "Bold"), T("斜体", "Italic"), T("下划线", "Underline"), T("删除线", "Strikethrough"), T("项目符号", "Bullets")];
        for (int i = 0; i < 5; i++)
        {
            int idx = i;
            var t = i == 4 ? Symbol("\uE8FD", ink, 17) : Label("BIUS"[i].ToString(), 17, ink, i == 0);
            if (i == 1) t.FontStyle = FontStyles.Italic;
            if (i == 2) t.TextDecorations = TextDecorations.Underline;
            if (i == 3) t.TextDecorations = TextDecorations.Strikethrough;
            format.Children.Add(Btn(t, titles[i] + (i == 4 ? "  Ctrl+Shift+L" : "  Ctrl+" + "BIUT"[i]), () => Toggle(idx), double.NaN));
        }
        format.Children.Add(Btn(Symbol("\uEB9F", ink, 17), T("添加图片", "Add image"), Pick, double.NaN));
        Highlight();
        VisibilityChanged();
        Caption();
    }
    void EnableTitleDrag(TitleField field)
    {
        var input = field.Input;
        input.Cursor = Cursors.Arrow;
        input.IsKeyboardFocusedChanged += (_, _) => input.Cursor = input.IsKeyboardFocused ? Cursors.IBeam : Cursors.Arrow;
        Point start = default;
        // Defer editing until release. Once editing, let TextBox handle selection normally.
        field.PreviewMouseLeftButtonDown += (_, e) =>
        {
            if (input.IsKeyboardFocused) return;
            start = e.GetPosition(field);
            e.Handled = field.CaptureMouse();
        };
        field.MouseMove += (_, e) =>
        {
            if (!field.IsMouseCaptured) return;
            if (e.LeftButton != MouseButtonState.Pressed) { field.ReleaseMouseCapture(); return; }
            var delta = e.GetPosition(field) - start;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            e.Handled = true;
            field.ReleaseMouseCapture();
            DragMove();
        };
        field.MouseLeftButtonUp += (_, e) =>
        {
            if (!field.IsMouseCaptured) return;
            e.Handled = true;
            field.ReleaseMouseCapture();
            input.Focus();
            input.CaretIndex = Math.Max(0, input.GetCharacterIndexFromPoint(start, true));
        };
    }
    public void UpdateTitle()
    {
        if (titleField.Input.Text != note.Title) titleField.Input.Text = note.Title;
        VisibilityChanged();
        Caption();
    }
    void Caption()
    {
        var line = string.IsNullOrWhiteSpace(note.Title) ? note.Preview().Split('\n')[0] : note.Title;
        Title = (line.Length == 0 ? T("便签", "Note") : line[..Math.Min(60, line.Length)]) + " · StickyNote";
    }
    void Toggle(int index)
    {
        RichText.Toggle(Editor, index);
        Highlight();
    }
    void Highlight()
    {
        if (format.Children.Count < 5) return;
        for (int i = 0; i < 5; i++)
            ((Button)format.Children[i]).Background = RichText.Active(Editor, i) ? Tint : Brushes.Transparent;
    }
    public void Capture()
    {
        if (!modified) return;
        var body = RichText.Encode(Editor.Document);
        if (body.Length == 0) body = "<p />";
        if (body != note.Body)
        {
            note.Body = body;
            App.Edit(note);
            Caption();
        }
        modified = false;
    }

    void Menu()
    {
        var popup = new Popup { PlacementTarget = bar, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true };
        var menu = new StackPanel { Width = Math.Max(260, ActualWidth - 2), Background = Ui.Panel };
        var colors = new UniformGrid { Columns = 7, Rows = 1 };
        string[] names = [T("黄色", "Yellow"), T("绿色", "Green"), T("粉色", "Pink"), T("紫色", "Purple"), T("蓝色", "Blue"), T("浅灰", "Gray"), T("深灰", "Charcoal")];
        for (int i = 0; i < 7; i++)
        {
            int c = i;
            var b = Btn(Symbol(note.Color == i ? "\uE73E" : "", i == 6 ? Brushes.White : Brushes.Black),
                names[i], () => { popup.IsOpen = false; note.Color = c; App.Edit(note); Refresh(); }, double.NaN, 42);
            b.Background = Paint(Swatches[i]);
            colors.Children.Add(b);
        }
        menu.Children.Add(colors);
        void Row(string symbol, string title, string key, Action act)
        {
            var line = new DockPanel { Margin = new(13, 0, 13, 0) };
            line.Add(Symbol(symbol), Dock.Left);
            line.Add(Label(key, 12, Muted), Dock.Right);
            line.Add(Label("   " + title));
            var b = Btn(line, title, () => { popup.IsOpen = false; act(); }, double.NaN, 39);
            b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            menu.Children.Add(b);
        }
        Row("\uE8A5", T("便签列表", "Notes list"), "Ctrl+H", () => App.List());
        Row("\uE718", Topmost ? T("取消置顶", "Unpin") : T("窗口置顶", "Always on top"), "Ctrl+P", Pin);
        Row("\uE74D", T("删除便签", "Delete note"), "Ctrl+D", () => App.Delete(note));
        popup.Child = new Border { Child = menu, BorderBrush = Tint, BorderThickness = new(1) };
        popup.IsOpen = true;
    }
    void Pick()
    {
        var dlg = new OpenFileDialog { Filter = "Images|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.tiff", Multiselect = true };
        if (dlg.ShowDialog(this) == true) Import(dlg.FileNames);
    }
    void Import(string[] paths)
    {
        foreach (var file in paths)
        {
            try
            {
                using var stream = File.OpenRead(file);
                AddImage(BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad));
            }
            catch (Exception ex) { Alert(ex); }
        }
    }
    void AddImage(BitmapSource bitmap)
    {
        try
        {
            note.Images.Add(App.Store.Import(bitmap));
            App.Edit(note);
            Gallery();
        }
        catch (Exception ex) { Alert(ex); }
    }
    void Gallery()
    {
        images.Children.Clear();
        gallery.Visibility = note.Images.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        foreach (var id in note.Images)
        {
            var img = new Image { Source = App.Store.Load(id, 220), Stretch = Stretch.UniformToFill, Width = 96, Height = 70 };
            var tile = Btn(img, T("查看图片", "View image"), () =>
            {
                var viewer = new Window
                {
                    Title = "StickyNote",
                    Owner = this,
                    Background = Ui.Panel,
                    Width = 680,
                    Height = 480,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Content = new Image { Source = App.Store.Load(id) }
                };
                viewer.KeyDown += (_, e) => { if (e.Key == Key.Escape) viewer.Close(); };
                viewer.ShowDialog();
            }, 96, 70);
            tile.Margin = new(6, 2, 0, 2);
            tile.ContextMenu = new ContextMenu();
            tile.ContextMenu.Items.Add(Item(T("复制", "Copy"), () => Clipboard.SetImage(App.Store.Load(id))));
            tile.ContextMenu.Items.Add(Item(T("另存为", "Save as"), () =>
            {
                var dlg = new SaveFileDialog { Filter = "PNG|*.png" };
                if (dlg.ShowDialog(this) == true)
                    try { File.Copy(App.Store.Asset(id), dlg.FileName, true); } catch (Exception ex) { Alert(ex); }
            }));
            tile.ContextMenu.Items.Add(Item(T("移除", "Remove"), () => { note.Images.Remove(id); App.Edit(note); Gallery(); }));
            images.Children.Add(tile);
        }
    }
}
