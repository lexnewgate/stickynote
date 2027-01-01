using System.Globalization;
using System.Windows.Markup;
using System.Windows.Shell;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace StickyNote;

internal static class Ui
{
    public static string T(string cn, string en) =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? cn : en;
    public static bool Dark;
    public static void Theme(int mode) => Dark = mode == 2 || mode == 0 &&
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
            "AppsUseLightTheme", 1) is 0;
    public static SolidColorBrush Paint(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
    public static Brush Panel => Paint(Dark ? "#232323" : "#FFFFFF");
    public static Brush Text => Paint(Dark ? "#F5F5F5" : "#242424");
    public static Brush Muted => Paint(Dark ? "#C5C5C5" : "#636363");
    public static Brush Field => Paint(Dark ? "#393939" : "#F2F2F2");
    public static Brush Tint => Paint(Dark ? "#28FFFFFF" : "#18000000");
    public static Brush Accent => Paint(Dark ? "#82D0FF" : "#0067C0");
    public static readonly string[] Swatches = ["#FFDF65", "#A1EF9B", "#FFAFDF", "#D4B1FF", "#9EDFFF", "#E0E0E0", "#707070"];
    static readonly string[] Light = ["#FFF2AB", "#CBF7C5", "#FFCCE7", "#E7D4FF", "#CAECFF", "#F4F4F4", "#444444"];
    static readonly string[] Dim = ["#51472B", "#284931", "#562E43", "#403151", "#253F51", "#414141", "#272727"];
    public static Brush Paper(int c) => Paint((Dark ? Dim : Light)[c]);
    public static Brush Ink(int c) => Dark || c == 6 ? Brushes.WhiteSmoke : Paint("#252525");
    public static TextBlock Label(string s, double size = 14, Brush? brush = null, bool strong = false)
        => new()
        {
            Text = s,
            FontSize = size,
            Foreground = brush ?? Text,
            FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap
        };
    public static TextBlock Symbol(string code, Brush? ink = null, double size = 16)
    {
        var t = Label(code, size, ink);
        t.FontFamily = new("Segoe MDL2 Assets");
        t.TextWrapping = TextWrapping.NoWrap;
        return t;
    }
    static ControlTemplate? flat;
    public static Button Btn(object content, string hint, Action click, double width = 38, double height = 36)
    {
        flat ??= (ControlTemplate)XamlReader.Parse("""
            <ControlTemplate xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
              xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" TargetType="Button">
              <Border Background="{TemplateBinding Background}" CornerRadius="4">
                <Border x:Name="surface" Padding="{TemplateBinding Padding}" CornerRadius="4">
                  <ContentPresenter VerticalAlignment="Center" HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}"/>
                </Border>
              </Border>
              <ControlTemplate.Triggers>
                <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="surface" Property="Background" Value="#26777777"/></Trigger>
                <Trigger Property="IsPressed" Value="True"><Setter TargetName="surface" Property="Background" Value="#48777777"/></Trigger>
                <Trigger Property="IsEnabled" Value="False"><Setter TargetName="surface" Property="Opacity" Value="0.5"/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate>
            """);
        var b = new Button
        {
            Content = content,
            ToolTip = hint,
            Background = Brushes.Transparent,
            Template = flat,
            Width = width,
            Height = height,
            Padding = new Thickness(0),
            Cursor = Cursors.Hand,
            Focusable = false
        };
        System.Windows.Automation.AutomationProperties.SetName(b, hint);
        b.Click += (_, _) => click();
        return b;
    }
    public static Button IconButton(string symbol, string title, Action click, Brush? ink = null)
        => Btn(Symbol(symbol, ink), title, click);
    public static Button ActionButton(string title, Action click, bool primary = false)
    {
        var b = Btn(Label(title, 14, primary ? (Dark ? Brushes.Black : Brushes.White) : Text), title, click, double.NaN);
        b.Background = primary ? Accent : Field;
        b.Padding = new(14, 0, 14, 0);
        b.HorizontalAlignment = HorizontalAlignment.Left;
        b.Margin = new(0, 7, 0, 5);
        return b;
    }
    public static MenuItem Item(string title, Action click, string key = "")
    {
        var item = new MenuItem { Header = title, InputGestureText = key, Padding = new(6, 5, 10, 5) };
        item.Click += (_, _) => click();
        return item;
    }
    public static void Add(this DockPanel p, UIElement child, Dock side = Dock.Top)
    {
        DockPanel.SetDock(child, side);
        p.Children.Add(child);
    }
    public static void Alert(Exception e) => MessageBox.Show(e.Message, "StickyNote", MessageBoxButton.OK, MessageBoxImage.Warning);
}

internal sealed class TitleField : Grid
{
    internal readonly TextBox Input;
    readonly TextBlock display;
    readonly string hint = T("添加标题", "Add title");
    readonly UIElement? hintTarget;

    public TitleField(Desk app, Note note, Action finish, double size = 14, UIElement? hintTarget = null)
    {
        this.hintTarget = hintTarget;
        if (hintTarget != null)
        {
            hintTarget.MouseEnter += (_, _) => RenderTitle();
            hintTarget.MouseLeave += (_, _) => RenderTitle();
        }
        var ink = Ink(note.Color);
        Input = new TextBox
        {
            Text = note.Title, Background = Brushes.Transparent, BorderThickness = new(0),
            Foreground = ink, CaretBrush = ink, FontSize = size, FontWeight = FontWeights.SemiBold,
            VerticalContentAlignment = VerticalAlignment.Center, Padding = new(0), Cursor = Cursors.IBeam
        };
        System.Windows.Automation.AutomationProperties.SetName(Input, T("便签标题", "Note title"));
        display = Label("", size, ink, true);
        display.IsHitTestVisible = false;
        display.TextWrapping = TextWrapping.NoWrap;
        display.TextTrimming = TextTrimming.CharacterEllipsis;
        display.Margin = new(2, 0, 2, 0);
        Children.Add(Input);
        Children.Add(display);
        Input.TextChanged += (_, _) =>
        {
            app.Rename(note, Input.Text);
            RenderTitle();
        };
        Input.IsKeyboardFocusedChanged += (_, _) => RenderTitle();
        Input.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Enter or Key.Escape)) return;
            e.Handled = true;
            finish();
        };
        RenderTitle();
    }

    void RenderTitle()
    {
        bool empty = string.IsNullOrWhiteSpace(Input.Text);
        display.Text = empty ? hint : Input.Text;
        display.Opacity = empty ? .55 : 1;
        display.FontWeight = empty ? FontWeights.Normal : FontWeights.SemiBold;
        display.Visibility = Input.IsKeyboardFocused || (empty && hintTarget?.IsMouseOver == false)
            ? Visibility.Hidden : Visibility.Visible;
        Input.Opacity = Input.IsKeyboardFocused ? 1 : 0;
    }
}

internal abstract class FrameWindow : Window
{
    readonly Placement position;
    protected readonly Desk App;
    protected FrameWindow(Desk app, Placement p, double minW, double minH)
    {
        App = app;
        position = p;
        Title = "StickyNote";
        FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/StickyNote;component/StickyNote.ico"));
        MinWidth = minW;
        MinHeight = minH;
        Width = Math.Clamp(p.W, minW, Math.Max(minW, SystemParameters.VirtualScreenWidth));
        Height = Math.Clamp(p.H, minH, Math.Max(minH, SystemParameters.VirtualScreenHeight));
        Topmost = p.Pinned;
        WindowStyle = WindowStyle.None;
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new(5),
            GlassFrameThickness = new(1),
            CornerRadius = new(0),
            UseAeroCaptionButtons = false
        });
        if (double.IsFinite(p.X) && double.IsFinite(p.Y))
        {
            Left = p.X;
            Top = p.Y;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Loaded += (_, _) =>
        {
            var top = PointToScreen(new Point(Width / 2, 16));
            if (!System.Windows.Forms.Screen.AllScreens.Any(s => s.WorkingArea.Contains((int)top.X, (int)top.Y)))
            {
                var area = SystemParameters.WorkArea;
                Left = area.Left + Math.Max(0, (area.Width - Width) / 2);
                Top = area.Top + Math.Max(0, (area.Height - Height) / 2);
            }
            Remember();
        };
        SizeChanged += (_, _) => Remember();
        LocationChanged += (_, _) => Remember();
        PreviewKeyDown += (_, e) =>
        {
            if (!Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) return;
            switch (e.Key)
            {
                case Key.N: App.New(this); break;
                case Key.W: Close(); break;
                case Key.H: App.List(); break;
                case Key.Tab: App.Cycle(this, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); break;
                case Key.S: App.Flush(); break;
                default: return;
            }
            e.Handled = true;
        };
    }
    void Remember()
    {
        if (!IsLoaded || WindowState != WindowState.Normal) return;
        position.X = Left;
        position.Y = Top;
        position.W = ActualWidth;
        position.H = ActualHeight;
        App.SaveSoon();
    }
    protected DockPanel Bar()
    {
        var bar = new DockPanel { Height = 38, Background = Brushes.Transparent };
        bar.MouseLeftButtonDown += (_, e) =>
        {
            if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed) return;
            if (e.ClickCount == 2) WindowState = WindowState == WindowState.Normal ? WindowState.Maximized : WindowState.Normal;
            else DragMove();
        };
        return bar;
    }
    public void Reveal()
    {
        Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }
}
