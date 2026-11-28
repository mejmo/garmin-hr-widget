using System.Windows;

namespace HeartRateWidget;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = Options.Parse(e.Args);
        if (options.FindWatch is not null) { FindWatch(options.FindWatch); return; }
        if (options.Configure) { Configure(options); return; }
        new MainWindow(options).Show();
    }

    /// <summary>--find-watch file: scan for up to 20 s, write the watch's name to the file. Exit code 0 = found.</summary>
    private async void FindWatch(string outFile)
    {
        string? name = null;
        try { name = await HeartRateMonitor.FindWatchNameAsync(TimeSpan.FromSeconds(20)); }
        catch { /* no Bluetooth adapter, radio off, ... */ }
        if (name is not null)
            System.IO.File.WriteAllText(outFile, name, new System.Text.UTF8Encoding(true));
        Shutdown(name is null ? 1 : 0);
    }

    /// <summary>--configure: save --theme / --size / --name to the settings without opening the widget.</summary>
    private void Configure(Options options)
    {
        var settings = Settings.Load();
        if (options.Theme is not null) settings.Theme = Theme.Find(options.Theme).Id;
        if (options.Size is "normal" or "small") settings.Size = options.Size;
        if (options.DeviceName is not null) settings.DeviceName = options.DeviceName;
        settings.Save();
        Shutdown(0);
    }
}

/// <summary>Command-line options: --max-hr 188, --name fenix, --theme classic|wasteland|steampunk,
/// --size normal|small, --demo (simulated data, no Bluetooth),
/// --screenshot file.png (with --demo: save the widget as a PNG after a few seconds, then quit),
/// --record folder (with --demo: save 6 s of frames as PNGs for an animated GIF, then quit), --span 60.
/// For the installer: --configure (save the options above and exit), --find-watch file (scan, write the name, exit).</summary>
public sealed record Options(int? MaxHr, string? DeviceName, bool Demo = false, string? Screenshot = null,
    string? Theme = null, string? Size = null, string? Record = null, int? Span = null,
    bool Configure = false, string? FindWatch = null)
{
    public static Options Parse(string[] args)
    {
        int? maxHr = null;
        string? name = null;
        bool demo = false;
        string? shot = null, theme = null, size = null, record = null;
        int? span = null;
        bool configure = false;
        string? findWatch = null;
        for (int i = 0; i < args.Length; i++)
        {
            string a = args[i].ToLowerInvariant();
            string? next = i + 1 < args.Length ? args[i + 1] : null;
            if (a is "--max-hr" && int.TryParse(next, out var hr)) { maxHr = hr; i++; }
            else if (a is "--name" && next is not null) { name = next; i++; }
            else if (a is "--demo") demo = true;
            else if (a is "--screenshot" && next is not null) { shot = next; i++; }
            else if (a is "--theme" && next is not null) { theme = next.ToLowerInvariant(); i++; }
            else if (a is "--size" && next is not null) { size = next.ToLowerInvariant(); i++; }
            else if (a is "--record" && next is not null) { record = next; i++; }
            else if (a is "--span" && int.TryParse(next, out var sp) && sp > 0) { span = sp; i++; }
            else if (a is "--configure") configure = true;
            else if (a is "--find-watch" && next is not null) { findWatch = next; i++; }
        }
        return new Options(maxHr, name, demo, shot, theme, size, record, span, configure, findWatch);
    }
}
