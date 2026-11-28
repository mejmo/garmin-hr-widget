namespace HeartRateWidget;

/// <summary>One Bluetooth "Heart Rate Measurement" (0x2A37) notification.</summary>
/// <param name="Contact">null = not reported; true/false = skin contact.</param>
public sealed record HeartRateMeasurement(int Bpm, bool? Contact, int? EnergyKj, IReadOnlyList<double> RrMs);

public static class HeartRateParser
{
    /// <summary>Decode the packet as defined by the Bluetooth SIG Heart Rate Service.</summary>
    public static HeartRateMeasurement Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < 2)
            throw new FormatException($"Heart rate packet too short ({data.Length} bytes).");

        byte flags = data[0];
        int i = 1;
        int bpm;
        if ((flags & 0x01) != 0) { bpm = data[i] | (data[i + 1] << 8); i += 2; } // uint16
        else { bpm = data[i]; i += 1; }                                          // uint8

        bool? contact = (flags & 0x04) != 0 ? (flags & 0x02) != 0 : null;

        int? energy = null;
        if ((flags & 0x08) != 0 && i + 1 < data.Length)
        {
            energy = data[i] | (data[i + 1] << 8);
            i += 2;
        }

        var rr = new List<double>();
        if ((flags & 0x10) != 0)
        {
            for (; i + 1 < data.Length; i += 2)
                rr.Add(Math.Round((data[i] | (data[i + 1] << 8)) * 1000.0 / 1024.0, 1)); // 1/1024 s
        }

        return new HeartRateMeasurement(bpm, contact, energy, rr);
    }
}
