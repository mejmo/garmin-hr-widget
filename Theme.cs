using System.Windows.Media;

namespace HeartRateWidget;

/// <summary>Extra ornament at the left of the chart.</summary>
public enum Decor { None, Mascot, Gear }

/// <summary>One look for the widget: colours, fonts, heart shape and chart style.</summary>
public sealed class Theme
{
    public required string Id { get; init; }
    public required string Label { get; init; }

    // Card
    public required Color CardTop { get; init; }
    public required Color CardBottom { get; init; }
    public required Color StrokeTop { get; init; }
    public required Color StrokeBottom { get; init; }
    public double CornerRadius { get; init; } = 22;
    public bool Scanlines { get; init; }
    /// <summary>Phosphor bloom over all content (null = none).</summary>
    public Color? Bloom { get; init; }
    /// <summary>Dark shadow under all content, for busy card pictures.</summary>
    public bool TextShadow { get; init; }
    public byte WashAlpha { get; init; } = 0x38;
    /// <summary>Card background picture from Assets (null = gradient).</summary>
    public string? CardImage { get; init; }
    /// <summary>Heart picture from Assets (null = vector heart).</summary>
    public string? HeartImage { get; init; }
    public Decor Decor { get; init; }
    /// <summary>Space between the card edge and the content (thicker frames need more).</summary>
    public System.Windows.Thickness Padding { get; init; } = new(18, 14, 18, 12);

    // Text
    public required Color Fg { get; init; }
    public required Color Dim { get; init; }
    public required FontFamily NumberFont { get; init; }
    public required FontFamily LabelFont { get; init; }
    public required FontFamily StatusFont { get; init; }
    public double NumberSkew { get; init; }

    // Heart and status
    public required Color Accent { get; init; }
    public Color? HeartGlow { get; init; }
    public double HeartShine { get; init; } = 0.5;
    public bool PixelHeart { get; init; }
    public required Color Ok { get; init; }
    public required Color Warn { get; init; }
    public required Color Bad { get; init; }
    /// <summary>Garmin-style zones: start as fraction of max HR, colour.</summary>
    public required (double Start, Color Colour)[] Zones { get; init; }

    // Chart
    public bool Smooth { get; init; } = true;
    public bool LineGlow { get; init; } = true;
    public byte FillAlpha { get; init; } = 0x70;
    public required Color GridColor { get; init; }
    public bool VerticalGrid { get; init; }
    /// <summary>The line fades from this colour (left) to the zone colour (right); null = one colour.</summary>
    public Color? LineStart { get; init; }

    private static Color C(uint argb) => Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);

    public static readonly Theme Classic = new()
    {
        Id = "classic", Label = "Classic",
        CardTop = C(0xF21E2433), CardBottom = C(0xF70B0E15),
        StrokeTop = C(0x33FFFFFF), StrokeBottom = C(0x0DFFFFFF),
        Fg = C(0xFFF5F7FA), Dim = C(0xFF8A93A3),
        NumberFont = new("Bahnschrift SemiBold"), LabelFont = new("Bahnschrift"), StatusFont = new("Segoe UI"),
        Accent = C(0xFFFF3D68),
        Ok = C(0xFF37D67A), Warn = C(0xFFFFB020), Bad = C(0xFFFF5A5A),
        Zones = new[]
        {
            (0.50, C(0xFFA3ADBB)), (0.60, C(0xFF3D9DF3)), (0.70, C(0xFF37D67A)),
            (0.80, C(0xFFFF9F1A)), (0.90, C(0xFFFF3D68)),
        },
        GridColor = C(0x16FFFFFF),
    };

    /// <summary>Retro green-phosphor terminal.</summary>
    public static readonly Theme Wasteland = new()
    {
        Id = "wasteland", Label = "Wasteland (retro terminal)",
        CardTop = C(0xF4071C0F), CardBottom = C(0xF8020A05),
        StrokeTop = C(0xAA2CFF7A), StrokeBottom = C(0x552CFF7A),
        CornerRadius = 5, Scanlines = true, Bloom = C(0xFF2CFF7A), WashAlpha = 0x20,
        Fg = C(0xFF4DFF8C), Dim = C(0xFF1FA651),
        NumberFont = new("Consolas"), LabelFont = new("Consolas"), StatusFont = new("Consolas"),
        Accent = C(0xFF4DFF8C), HeartShine = 0.15, PixelHeart = true,
        Ok = C(0xFF4DFF8C), Warn = C(0xFFD8FF4A), Bad = C(0xFFFF6A3D),
        Zones = new[]
        {
            (0.50, C(0xFF2E9E50)), (0.60, C(0xFF3CC966)), (0.70, C(0xFF4DFF8C)),
            (0.80, C(0xFFA8FF7A)), (0.90, C(0xFFE6FF9E)),
        },
        Decor = Decor.Mascot,
        Smooth = false, LineGlow = true, FillAlpha = 0x30,
        GridColor = C(0x302CFF7A), VerticalGrid = true,
    };

    /// <summary>Riveted brass plate, clockwork heart and a gear that turns with the heart rate.</summary>
    public static readonly Theme Steampunk = new()
    {
        Id = "steampunk", Label = "Steampunk",
        CardTop = C(0xFF2A2116), CardBottom = C(0xFF15100A),
        StrokeTop = C(0xCCD4A256), StrokeBottom = C(0x88835A2A),
        CornerRadius = 10, WashAlpha = 0x26,
        CardImage = "steampunk-plate.jpg", HeartImage = "steampunk-heart.png", Decor = Decor.Gear,
        Padding = new(24, 19, 26, 17), TextShadow = true,
        Fg = C(0xFFF6E7C8), Dim = C(0xFFC4A46A),
        NumberFont = new("Palatino Linotype"), LabelFont = new("Constantia"), StatusFont = new("Constantia"),
        Accent = C(0xFFE8663A),
        Ok = C(0xFF9CC46A), Warn = C(0xFFE6A93A), Bad = C(0xFFE0432E),
        Zones = new[]
        {
            (0.50, C(0xFFB8AE98)), (0.60, C(0xFF5FB3AC)), (0.70, C(0xFFD9B04E)),
            (0.80, C(0xFFE8843A)), (0.90, C(0xFFE0432E)),
        },
        FillAlpha = 0x50,
        GridColor = C(0x40D4A256), VerticalGrid = true,
    };

    public static readonly Theme[] All = { Classic, Wasteland, Steampunk };

    public static Theme Find(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Classic;

    public static System.Windows.Media.Imaging.BitmapImage Asset(string file) =>
        new(new Uri($"pack://application:,,,/Assets/{file}"));
}
