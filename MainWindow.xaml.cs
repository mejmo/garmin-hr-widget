using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace HeartRateWidget;

public partial class MainWindow : Window
{
    private const double BaseWidth = 356, BaseHeight = 200;
    private static readonly (string Id, string Label, double Scale)[] Sizes =
        { ("normal", "Normal", 1.0), ("small", "Small", 0.75) };
    private static readonly Geometry SmoothHeart = Geometry.Parse(
        "M12,21.35 L10.55,20.03 C5.4,15.36 2,12.28 2,8.5 C2,5.42 4.42,3 7.5,3 C9.24,3 10.91,3.81 12,5.09 " +
        "C13.09,3.81 14.76,3 16.5,3 C19.58,3 22,5.42 22,8.5 C22,12.28 18.6,15.36 13.45,20.04 Z");
    private static readonly Geometry PixelHeart = BuildPixelHeart();

    // Original pixel robot for the Wasteland design: two frames (arm down / waving) plus a chest light.
    private static readonly string[] RobotIdle =
    {
        "......#......", ".....###.....", "..#########..", "..#.......#..", "..#.##.##.#..", "..#.......#..",
        "..#..###..#..", "..#########..", "....#####....", ".###########.", "#.#.......#.#", "#.#.......#.#",
        "#.#.......#.#", "..#########..", "...##...##...", "...##...##...",
    };
    private static readonly string[] RobotWave =
    {
        "......#......", ".....###.....", "..#########..", "..#.......#..", "..#.##.##.#.#", "..#.......#.#",
        "..#..###..#.#", "..#########.#", "....#####..#.", ".##########..", "#.#.......#..", "#.#.......#..",
        "#.#.......#..", "..#########..", "...##...##...", "...##...##...",
    };
    private static readonly string[] RobotChest =
    {
        "", "", "", "", "", "", "", "", "", "", ".....#.#.....", "....#####....", ".....###.....", "", "", "",
    };
    private static readonly Geometry RobotIdleGeo = PixelArt(RobotIdle, 2.4);
    private static readonly Geometry RobotWaveGeo = PixelArt(RobotWave, 2.4);
    private static readonly Geometry RobotChestGeo = PixelArt(RobotChest, 2.4);
    private double _beatPhase;
    private bool _waving;

    private static readonly TimeSpan StaleAfter = TimeSpan.FromSeconds(5);
    private static readonly int[] SpanChoices = { 60, 300, 900, 1800 };
    private static readonly int[] OpacityChoices = { 100, 94, 85, 75, 60 };
    private static readonly int?[] MaxHrChoices = { null, 170, 175, 180, 185, 190, 195, 200, 205 };

    private readonly Settings _settings;
    private readonly HeartRateMonitor _monitor;
    private readonly bool _demo;
    private Theme _theme = Theme.Classic;

    private DateTime _lastSampleTime = DateTime.MinValue;
    private int _lastBpm;
    private bool? _contact;
    private LinkState _state = LinkState.Searching;
    private string _statusText = "Starting…";

    private DateTime _lastFrame = DateTime.UtcNow;
    private DateTime _lastStats = DateTime.MinValue;
    private double _shownBpm = double.NaN;
    private Color _lineColour;
    private Color _heartColour;
    private bool _closing;

    public MainWindow(Options options)
    {
        InitializeComponent();

        _settings = Settings.Load();
        _demo = options.Demo;
        _settings.Persist = !_demo;
        if (options.MaxHr is not null) _settings.MaxHr = options.MaxHr;
        if (options.DeviceName is not null) _settings.DeviceName = options.DeviceName;
        if (options.Theme is not null) _settings.Theme = options.Theme;
        if (options.Size is not null) _settings.Size = options.Size;
        if (options.Span is int span) _settings.SpanSeconds = span;

        Opacity = _settings.Opacity;
        Topmost = _settings.Topmost;
        TopmostItem.IsChecked = _settings.Topmost;
        Chart.SpanSeconds = _settings.SpanSeconds;
        ApplyTheme(Theme.Find(_settings.Theme));
        ApplySize(anchor: false);
        PlaceWindow();
        BuildMenus();
        UpdateSpanText();

        _monitor = new HeartRateMonitor(_settings.DeviceName);
        _monitor.Measurement += m => Dispatcher.BeginInvoke(() => OnMeasurement(m));
        _monitor.StatusChanged += (s, text) => Dispatcher.BeginInvoke(() => OnStatus(s, text));

        Loaded += (_, _) =>
        {
            CompositionTarget.Rendering += OnFrame;
            if (_demo) StartDemo(options.Screenshot, options.Record);
            else _monitor.Start();
        };
        Closing += OnClosing;
        MouseEnter += (_, _) => FadeCloseButton(1);
        MouseLeave += (_, _) => FadeCloseButton(0);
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
        if (maxHr is not int max || max <= 0) return (-1, _theme.Accent);
        int zone = 0;
        Color colour = _theme.Accent;
        var zones = _theme.Zones;
        for (int i = 0; i < zones.Length; i++)
        {
            if (bpm >= zones[i].Start * max) { zone = i + 1; colour = zones[i].Colour; }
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
        var t = _theme;
        var (zone, zoneColour) = fresh ? ZoneOf(_lastBpm) : (-1, t.Dim);
        double ease = 1 - Math.Exp(-dt * 5);
        _lineColour = Lerp(_lineColour, fresh ? zoneColour : t.Dim, ease);
        _heartColour = Lerp(_heartColour, fresh ? t.Accent : t.Dim, ease);

        // Static heart with a steady glow (only the colour eases).
        HeartLight.Color = Lerp(_heartColour, Colors.White, t.HeartShine);
        HeartDark.Color = Lerp(_heartColour, Colors.Black, 0.12);
        HeartGlow.Color = fresh && t.HeartGlow is Color g ? g : _heartColour;
        HeartGlow.Opacity = fresh ? 0.7 : 0.25;
        WashStop.Color = WithAlpha(_lineColour, (byte)(fresh ? t.WashAlpha : 0x14));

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

        // Heartbeat phase (0..1 per beat) drives the picture heart, gear and mascot.
        if (fresh && _lastBpm > 0) _beatPhase = (_beatPhase + dt * _lastBpm / 60.0) % 1.0;
        double pulse = fresh ? Math.Pow(Math.Max(0, Math.Cos(_beatPhase * Math.PI * 2)), 12) : 0;
        if (t.HeartImage is not null)
        {
            HeartImageScale.ScaleX = HeartImageScale.ScaleY = 1 + 0.07 * pulse;
            HeartImage.Opacity = fresh ? 1 : 0.55;
        }
        if (t.Decor == Decor.Gear && fresh)
            GearRotate.Angle = (GearRotate.Angle + dt * _lastBpm / 60.0 * 18) % 360; // one tooth per beat
        if (t.Decor == Decor.Mascot)
        {
            bool wave = fresh && now.Second % 6 < 2 && now.Millisecond / 250 % 2 == 0; // waves now and then
            if (wave != _waving) { _waving = wave; MascotBody.Data = wave ? RobotWaveGeo : RobotIdleGeo; }
            MascotHeart.Opacity = 0.35 + 0.65 * pulse;
            Mascot.Opacity = fresh ? 1 : 0.5;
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
            dot = _theme.Ok;
            if (_contact == false) { text = "No skin contact"; dot = _theme.Warn; }
        }
        else if (_state == LinkState.Connected)
        {
            dot = _theme.Warn;
            text = "Connected · waiting for data";
        }
        else
        {
            dot = _state == LinkState.Error ? _theme.Bad : _theme.Warn;
        }
        StatusText.Text = text;
        StatusDot.Fill = new SolidColorBrush(dot);
        StatusGlow.Color = dot;
    }

    private static Color Lerp(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t),
        (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    private static Color WithAlpha(Color c, byte a) => Color.FromArgb(a, c.R, c.G, c.B);

    // -- themes & sizes ------------------------------------------------------
    private void ApplyTheme(Theme t)
    {
        _theme = t;
        _settings.Theme = t.Id;
        Resources["Fg"] = new SolidColorBrush(t.Fg);
        Resources["Dim"] = new SolidColorBrush(t.Dim);
        Resources["NumberFont"] = t.NumberFont;
        Resources["LabelFont"] = t.LabelFont;
        Resources["StatusFont"] = t.StatusFont;

        StrokeTop.Color = t.StrokeTop;
        StrokeBottom.Color = t.StrokeBottom;
        var radius = new CornerRadius(t.CornerRadius);
        Card.CornerRadius = Wash.CornerRadius = Scanlines.CornerRadius = radius;
        if (t.CardImage is not null)
            Card.Background = new ImageBrush(Theme.Asset(t.CardImage)) { Stretch = Stretch.Fill };
        else
            Card.Background = new LinearGradientBrush(
                new GradientStopCollection { new(t.CardTop, 0), new(t.CardBottom, 1) }, new Point(0, 0), new Point(0.4, 1));

        HeartImage.Source = t.HeartImage is null ? null : Theme.Asset(t.HeartImage);
        HeartImage.Visibility = t.HeartImage is null ? Visibility.Collapsed : Visibility.Visible;
        HeartVector.Visibility = t.HeartImage is null ? Visibility.Visible : Visibility.Collapsed;

        Mascot.Visibility = t.Decor == Decor.Mascot ? Visibility.Visible : Visibility.Collapsed;
        MascotBody.Data = RobotIdleGeo;
        MascotHeart.Data = RobotChestGeo;
        GearImage.Visibility = t.Decor == Decor.Gear ? Visibility.Visible : Visibility.Collapsed;
        Chart.Margin = new Thickness(t.Decor == Decor.None ? 0 : 40, 8, 0, 6); // ornament gets its own space
        GearImage.Data ??= BuildGear(teeth: 10, rOuter: 17, rRoot: 13.2, rRim: 8.6, rHub: 4.6, spokes: 5, spokeWidth: 3.4);
        Scanlines.Visibility = t.Scanlines ? Visibility.Visible : Visibility.Collapsed;
        Body.Margin = t.Padding;
        Body.Effect = t.Bloom is Color bloom
            ? new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 7, Color = bloom, Opacity = 0.55 }
            : t.TextShadow
                ? new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 1, Direction = 270, BlurRadius = 5, Color = Colors.Black, Opacity = 0.95 }
                : null;

        NumberSkew.AngleX = t.NumberSkew;
        Heart.Data = t.PixelHeart ? PixelHeart : SmoothHeart;
        ZonePill.CornerRadius = new CornerRadius(t.PixelHeart ? 0 : 9);

        var closeBg = Lerp(t.CardTop, Colors.Black, 0.2);
        CloseButton.Background = new SolidColorBrush(WithAlpha(closeBg, 0xF2));
        CloseButton.BorderBrush = new SolidColorBrush(t.StrokeTop);
        CloseButton.CornerRadius = new CornerRadius(t.PixelHeart ? 2 : 10);

        Chart.Theme = t;
        _lineColour = _heartColour = t.Accent;
        _lastStats = DateTime.MinValue; // refresh status dot colours now
    }

    private void ApplySize(bool anchor)
    {
        var size = Sizes.FirstOrDefault(s => s.Id == _settings.Size);
        if (size.Id is null) size = Sizes[0];
        _settings.Size = size.Id;
        double right = Left + Width, bottom = Top + Height;
        RootScale.ScaleX = RootScale.ScaleY = size.Scale;
        Width = BaseWidth * size.Scale;
        Height = BaseHeight * size.Scale;
        if (anchor) { Left = right - Width; Top = bottom - Height; } // keep the bottom-right corner in place
    }

    /// <summary>Pixel-art heart on the same 24 x 24 canvas as the smooth one.</summary>
    private static Geometry BuildPixelHeart()
    {
        string[] rows = { ".##.##.", "#######", "#######", ".#####.", "..###..", "...#..." };
        double cell = 24.0 / 7;
        return PixelArt(rows, cell, top: (24 - rows.Length * cell) / 2);
    }

    /// <summary>Cog wheel centred in a (2 * rOuter) square: toothed ring, spokes and a hub with an axle hole.</summary>
    private static Geometry BuildGear(int teeth, double rOuter, double rRoot, double rRim, double rHub,
                                      int spokes, double spokeWidth)
    {
        var c = new Point(rOuter, rOuter);
        Point At(double angle, double r) => new(c.X + r * Math.Cos(angle), c.Y + r * Math.Sin(angle));
        double step = 2 * Math.PI / teeth;

        var outline = new StreamGeometry();
        using (var ctx = outline.Open())
        {
            for (int i = 0; i < teeth; i++)
            {
                double a = i * step;
                var rootStart = At(a - step * 0.27, rRoot);
                if (i == 0) ctx.BeginFigure(rootStart, true, true);
                else ctx.LineTo(rootStart, true, true);
                ctx.LineTo(At(a - step * 0.15, rOuter), true, true);   // tooth flank up
                ctx.LineTo(At(a + step * 0.15, rOuter), true, true);   // tooth top
                ctx.LineTo(At(a + step * 0.27, rRoot), true, true);    // flank down
                ctx.ArcTo(At(a + step * 0.73, rRoot), new Size(rRoot, rRoot), 0, false,
                          SweepDirection.Clockwise, true, true);        // root to the next tooth
            }
        }

        Geometry gear = new CombinedGeometry(GeometryCombineMode.Exclude, outline, new EllipseGeometry(c, rRim, rRim));
        for (int i = 0; i < spokes; i++)
        {
            var spoke = new RectangleGeometry(new Rect(c.X - spokeWidth / 2, c.Y - rRim - 0.5, spokeWidth, rRim + 0.5))
            {
                Transform = new RotateTransform(360.0 * i / spokes, c.X, c.Y),
            };
            gear = new CombinedGeometry(GeometryCombineMode.Union, gear, spoke);
        }
        gear = new CombinedGeometry(GeometryCombineMode.Union, gear, new EllipseGeometry(c, rHub, rHub));
        gear = new CombinedGeometry(GeometryCombineMode.Exclude, gear, new EllipseGeometry(c, rHub * 0.42, rHub * 0.42));

        var flat = gear.GetFlattenedPathGeometry(0.02, ToleranceType.Absolute);
        flat.Freeze();
        return flat;
    }

    /// <summary>Squares for every '#' in the rows.</summary>
    private static Geometry PixelArt(string[] rows, double cell, double top = 0)
    {
        var group = new GeometryGroup();
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
                if (rows[r][c] == '#')
                    group.Children.Add(new RectangleGeometry(new Rect(c * cell, top + r * cell, cell + 0.05, cell + 0.05)));
        group.Freeze();
        return group;
    }

    private void FadeCloseButton(double to) =>
        CloseButton.BeginAnimation(OpacityProperty,
            new System.Windows.Media.Animation.DoubleAnimation(to, TimeSpan.FromMilliseconds(to > 0 ? 120 : 250)));

    private void OnCloseButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true; // don't start a window drag
        Close();
    }

    // -- menus & interaction -------------------------------------------------
    private void BuildMenus()
    {
        foreach (var theme in Theme.All)
        {
            var item = new MenuItem { Header = theme.Label, IsCheckable = true, Tag = theme.Id,
                                      IsChecked = theme.Id == _theme.Id };
            item.Click += (_, _) =>
            {
                ApplyTheme(theme);
                foreach (MenuItem m in ThemeMenu.Items) m.IsChecked = (string)m.Tag == theme.Id;
                _settings.Save();
            };
            ThemeMenu.Items.Add(item);
        }

        foreach (var size in Sizes)
        {
            var item = new MenuItem { Header = size.Label, IsCheckable = true, Tag = size.Id,
                                      IsChecked = size.Id == _settings.Size };
            item.Click += (_, _) =>
            {
                _settings.Size = size.Id;
                ApplySize(anchor: true);
                foreach (MenuItem m in SizeMenu.Items) m.IsChecked = (string)m.Tag == size.Id;
                _settings.Save();
            };
            SizeMenu.Items.Add(item);
        }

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

    private void StartDemo(string? screenshot, string? record)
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

        if (screenshot is not null)
        {
            var shotTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
            shotTimer.Tick += (_, _) =>
            {
                shotTimer.Stop();
                SaveFrame(screenshot, scale: 2); // crisp on high-DPI screens
                Close();
            };
            shotTimer.Start();
        }
        else if (record is not null)
        {
            // 6 s at ~12 fps (covers the mascot's wave cycle), after 2 s to settle.
            System.IO.Directory.CreateDirectory(record);
            const int frames = 72;
            int n = 0;
            var recTimer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(83) };
            recTimer.Tick += (_, _) =>
            {
                SaveFrame(System.IO.Path.Combine(record, $"frame_{n:000}.png"), scale: 1.5);
                if (++n < frames) return;
                recTimer.Stop();
                Close();
            };
            var delay = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            delay.Tick += (_, _) => { delay.Stop(); recTimer.Start(); };
            delay.Start();
        }
    }

    /// <summary>Render the widget (without the hover-only close badge) to a PNG.</summary>
    private void SaveFrame(string path, double scale)
    {
        CloseButton.BeginAnimation(OpacityProperty, null);
        CloseButton.Opacity = 0;
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap(
            (int)(ActualWidth * scale), (int)(ActualHeight * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bmp.Render((FrameworkElement)Content);
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using var file = System.IO.File.Create(path);
        png.Save(file);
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
