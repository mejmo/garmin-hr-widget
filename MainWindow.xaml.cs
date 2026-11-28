using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HeartRateWidget;

public partial class MainWindow : Window
{
    // Palette.
    private static readonly Color Accent = Color.FromRgb(0xFF, 0x3D, 0x68);
    private static readonly Color Dim = Color.FromRgb(0x8A, 0x93, 0xA3);
    private static readonly Color Ok = Color.FromRgb(0x37, 0xD6, 0x7A);
    private static readonly Color Warn = Color.FromRgb(0xFF, 0xB0, 0x20);
    private static readonly Color Bad = Color.FromRgb(0xFF, 0x5A, 0x5A);
    /// <summary>Garmin-style zones: start as fraction of max HR, colour.</summary>
    private static readonly (double Start, Color Colour)[] Zones =
    {
        (0.50, Color.FromRgb(0xA3, 0xAD, 0xBB)),
        (0.60, Color.FromRgb(0x3D, 0x9D, 0xF3)),
        (0.70, Color.FromRgb(0x37, 0xD6, 0x7A)),
        (0.80, Color.FromRgb(0xFF, 0x9F, 0x1A)),
        (0.90, Color.FromRgb(0xFF, 0x3D, 0x68)),
    };
    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(5);
    private static readonly int[] SpanChoices = { 60, 300, 900, 1800 };
    private static readonly int[] OpacityChoices = { 100, 94, 85, 75, 60 };
    private static readonly int?[] MaxHrChoices = { null, 170, 175, 180, 185, 190, 195, 200, 205 };

    private readonly Settings _settings;
    private readonly HeartRateMonitor _monitor;
    private readonly bool _demo;

    private DateTime _lastSampleTime = DateTime.MinValue;
    private int _lastBpm;
    private bool? _contact;
    private LinkState _state = LinkState.Searching;
    private string _statusText = "Starting…";

    private DateTime _lastFrame = DateTime.UtcNow;
    private DateTime _lastStats = DateTime.MinValue;
    private double _shownBpm = double.NaN;
    private Color _lineColour = Accent;
    private Color _heartColour = Accent;
    private bool _closing;

    public MainWindow(Options options)
    {
        InitializeComponent();

        _settings = Settings.Load();
        _demo = options.Demo;
        if (options.MaxHr is not null) _settings.MaxHr = options.MaxHr;
        if (options.DeviceName is not null) _settings.DeviceName = options.DeviceName;

        Opacity = _settings.Opacity;
        Topmost = _settings.Topmost;
        TopmostItem.IsChecked = _settings.Topmost;
        Chart.SpanSeconds = _settings.SpanSeconds;
        PlaceWindow();
        BuildMenus();
        UpdateSpanText();

        _monitor = new HeartRateMonitor(_settings.DeviceName);
        _monitor.Measurement += m => Dispatcher.BeginInvoke(() => OnMeasurement(m));
        _monitor.StatusChanged += (s, text) => Dispatcher.BeginInvoke(() => OnStatus(s, text));

        Loaded += (_, _) =>
        {
            CompositionTarget.Rendering += OnFrame;
            if (_demo) StartDemo(options.Screenshot);
            else _monitor.Start();
        };
        Closing += OnClosing;
        LocationChanged += (_, _) => { _settings.Left = Left; _settings.Top = Top; };
    }

    // -- data -----------------------------------------------------------
    private void OnMeasurement(HeartRateMeasurement m)
    {
        var now = DateTime.UtcNow;
        _lastSampleTime = now;
        _lastBpm = m.Bpm;
        _contact = m.Contact;

        // The fenix repeats each value ~2x per second; keep ~1 point per second.
        var samples = Chart.Samples;
        if (samples.Count == 0 || (now - samples[^1].Time).TotalSeconds >= 0.9 || samples[^1].Bpm != m.Bpm)
            samples.Add((now, m.Bpm));
        var cutoff = now.AddSeconds(-SpanChoices.Max() - 10);
        int old = samples.FindIndex(s => s.Time >= cutoff);
        if (old > 0) samples.RemoveRange(0, old);
    }

    private void OnStatus(LinkState state, string text)
    {
        _state = state;
        _statusText = state == LinkState.Connected ? $"Connected · {text}" : text;
    }

    private bool Fresh(DateTime now) => now - _lastSampleTime < StaleAfter;

    private (int Zone, Color Colour) ZoneOf(int bpm)
    {
        int? maxHr = _settings.MaxHr ?? (_demo ? 190 : null);
        if (maxHr is not int max || max <= 0) return (-1, Accent);
        int zone = 0;
        Color colour = Accent;
        for (int i = 0; i < Zones.Length; i++)
        {
            if (bpm >= Zones[i].Start * max) { zone = i + 1; colour = Zones[i].Colour; }
        }
        return (zone, colour);
    }

    // -- per-frame animation ------------------------------------------------
    private void OnFrame(object? sender, EventArgs e)
    {
        var now = DateTime.UtcNow;
        double dt = Math.Clamp((now - _lastFrame).TotalSeconds, 0, 0.1);
        _lastFrame = now;
        bool fresh = Fresh(now);

        // Colours ease toward their targets.
        var (zone, zoneColour) = fresh ? ZoneOf(_lastBpm) : (-1, Dim);
        double ease = 1 - Math.Exp(-dt * 5);
        _lineColour = Lerp(_lineColour, fresh ? zoneColour : Dim, ease);
        _heartColour = Lerp(_heartColour, fresh ? Accent : Dim, ease);

        // Static heart with a steady glow (only the colour eases).
        HeartLight.Color = Lerp(_heartColour, Colors.White, 0.5);
        HeartDark.Color = Lerp(_heartColour, Colors.Black, 0.12);
        HeartGlow.Color = _heartColour;
        HeartGlow.Opacity = fresh ? 0.7 : 0.25;
        WashStop.Color = WithAlpha(_lineColour, (byte)(fresh ? 0x38 : 0x14));

        // Number glides to the new value.
        if (fresh)
        {
            _shownBpm = double.IsNaN(_shownBpm) ? _lastBpm : _shownBpm + (_lastBpm - _shownBpm) * (1 - Math.Exp(-dt * 6));
            BpmText.Text = Math.Round(_shownBpm).ToString();
            BpmText.Opacity = 1;
        }
        else
        {
            _shownBpm = double.NaN;
            BpmText.Text = "--";
            BpmText.Opacity = 0.55;
        }

        // Zone pill.
        if (zone >= 0 && fresh)
        {
            ZonePill.Visibility = Visibility.Visible;
            ZoneText.Text = zone == 0 ? "REST" : $"ZONE {zone}";
            ZoneText.Foreground = new SolidColorBrush(_lineColour);
            ZonePill.Background = new SolidColorBrush(WithAlpha(_lineColour, 0x30));
        }
        else
        {
            ZonePill.Visibility = Visibility.Collapsed;
        }

        // Chart.
        Chart.LineColor = _lineColour;
        Chart.Live = fresh;
        Chart.InvalidateVisual();

        if ((now - _lastStats).TotalMilliseconds >= 400)
        {
            _lastStats = now;
            UpdateStats(now, fresh);
        }
    }

    private void UpdateStats(DateTime now, bool fresh)
    {
        var start = now.AddSeconds(-Chart.SpanSeconds);
        var visible = Chart.Samples.Where(s => s.Time >= start).Select(s => s.Bpm).ToList();
        MinText.Text = visible.Count > 0 ? visible.Min().ToString() : "–";
        AvgText.Text = visible.Count > 0 ? Math.Round(visible.Average()).ToString() : "–";
        MaxText.Text = visible.Count > 0 ? visible.Max().ToString() : "–";

        string text = _statusText;
        Color dot;
        if (_state == LinkState.Connected && fresh)
        {
            dot = Ok;
            if (_contact == false) { text = "No skin contact"; dot = Warn; }
        }
        else if (_state == LinkState.Connected)
        {
            dot = Warn;
            text = "Connected · waiting for data";
        }
        else
        {
            dot = _state == LinkState.Error ? Bad : Warn;
        }
        StatusText.Text = text;
        StatusDot.Fill = new SolidColorBrush(dot);
        StatusGlow.Color = dot;
    }

    private static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    // -- menus & interaction -------------------------------------------------
    private void BuildMenus()
    {
        foreach (var span in SpanChoices)
        {
            var item = new MenuItem { Header = $"{span / 60} min", IsCheckable = true, Tag = span,
                                      IsChecked = span == _settings.SpanSeconds };
            item.Click += (_, _) =>
            {
                _settings.SpanSeconds = span;
                Chart.SpanSeconds = span;
                foreach (MenuItem m in SpanMenu.Items) m.IsChecked = (int)m.Tag == span;
                UpdateSpanText();
                _settings.Save();
            };
            SpanMenu.Items.Add(item);
        }

        foreach (var pct in OpacityChoices)
        {
            var item = new MenuItem { Header = $"{pct} %" };
            item.Click += (_, _) => SetOpacity(pct / 100.0);
            OpacityMenu.Items.Add(item);
        }

        foreach (var max in MaxHrChoices)
        {
            var item = new MenuItem
            {
                Header = max is null ? "Off" : $"Max HR {max}",
                IsCheckable = true,
                Tag = max,
                IsChecked = max == _settings.MaxHr,
            };
            item.Click += (_, _) =>
            {
                _settings.MaxHr = max;
                foreach (MenuItem m in ZonesMenu.Items) m.IsChecked = Equals(m.Tag, max);
                _settings.Save();
            };
            ZonesMenu.Items.Add(item);
        }
    }

    private void UpdateSpanText() => SpanText.Text = $"{_settings.SpanSeconds / 60} MIN";

    private void SetOpacity(double value)
    {
        _settings.Opacity = Math.Clamp(value, 0.3, 1.0);
        Opacity = _settings.Opacity;
        _settings.Save();
    }

    private void OnDragStart(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        DragMove();
        _settings.Save();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e) =>
        SetOpacity(_settings.Opacity + (e.Delta > 0 ? 0.05 : -0.05));

    private void OnTopmostClick(object sender, RoutedEventArgs e)
    {
        _settings.Topmost = TopmostItem.IsChecked;
        Topmost = _settings.Topmost;
        _settings.Save();
    }

    private void OnQuitClick(object sender, RoutedEventArgs e) => Close();

    private void PlaceWindow()
    {
        var area = SystemParameters.WorkArea;
        double left = _settings.Left ?? area.Right - Width - 16;
        double top = _settings.Top ?? area.Bottom - Height - 16;
        // Keep it on screen if the monitor layout changed.
        var virt = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop,
                            SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
        if (!virt.Contains(new Point(left + Width / 2, top + Height / 2)))
        {
            left = area.Right - Width - 16;
            top = area.Bottom - Height - 16;
        }
        Left = left;
        Top = top;
    }

    // -- demo mode (--demo): simulated workout, no Bluetooth --------------------
    private static int DemoBpm(double t) =>
        (int)Math.Round(128 + 22 * Math.Sin(t / 70) + 9 * Math.Sin(t / 17 + 1) + 3 * Math.Sin(t / 4.3));

    private void StartDemo(string? screenshot)
    {
        var start = DateTime.UtcNow;
        for (int s = (int)Chart.SpanSeconds; s > 0; s--)
            Chart.Samples.Add((start.AddSeconds(-s), DemoBpm(-s)));
        OnStatus(LinkState.Connected, "Demo");
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        timer.Tick += (_, _) =>
            OnMeasurement(new HeartRateMeasurement(DemoBpm((DateTime.UtcNow - start).TotalSeconds), true, null, []));
        timer.Start();
        OnMeasurement(new HeartRateMeasurement(DemoBpm(0), true, null, []));

        if (screenshot is null) return;
        var shotTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        shotTimer.Tick += (_, _) =>
        {
            shotTimer.Stop();
            var root = (FrameworkElement)Content;
            double scale = 2; // crisp on high-DPI screens
            var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
                (int)(ActualWidth * scale), (int)(ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
            bmp.Render(root);
            var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
            png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
            using (var file = System.IO.File.Create(screenshot)) png.Save(file);
            Close();
        };
        shotTimer.Start();
    }

    // -- shutdown ------------------------------------------------------------
    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_closing) return;
        e.Cancel = true;
        _closing = true;
        CompositionTarget.Rendering -= OnFrame;
        StatusText.Text = "Disconnecting…";
        _settings.Save();
        await _monitor.DisposeAsync(); // clean disconnect frees the watch for next time
        // Defer: if the dispose finished synchronously we're still inside this Closing event.
        _ = Dispatcher.BeginInvoke(Close);
    }
}
