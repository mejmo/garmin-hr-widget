using System.Windows;

namespace HeartRateWidget;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var options = Options.Parse(e.Args);
        new MainWindow(options).Show();
    }
}

/// <summary>Command-line options: --max-hr 188, --name fenix, --theme classic|wasteland|steampunk,
/// --size normal|small, --demo (simulated data, no Bluetooth),
/// --screenshot file.png (with --demo: save the widget as a PNG after a few seconds, then quit),
/// --record folder (with --demo: save 6 s of frames as PNGs for an animated GIF, then quit), --span 60.</summary>
public sealed record Options(int? MaxHr, string? DeviceName, bool Demo = false, string? Screenshot = null,
    string? Theme = null, string? Size = null, string? Record = null, int? Span = null)
{
    public static Options Parse(string[] args)
    {
        int? maxHr = null;
        string? name = null;
        bool demo = false;
        string? shot = null, theme = null, size = null, record = null;
        int? span = null;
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
        }
        return new Options(maxHr, name, demo, shot, theme, size, record, span);
    }
}
