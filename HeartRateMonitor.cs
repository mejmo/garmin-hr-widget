using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Storage.Streams;

namespace HeartRateWidget;

public enum LinkState { Searching, Connecting, Connected, Error }

/// <summary>
/// Finds a watch broadcasting heart rate over Bluetooth LE, subscribes to its
/// measurements and reconnects whenever the link drops.
/// Events are raised on a background thread.
/// </summary>
public sealed class HeartRateMonitor : IAsyncDisposable
{
    public event Action<HeartRateMeasurement>? Measurement;
    public event Action<LinkState, string>? StatusChanged;

    private readonly string? _nameFilter;
    private readonly CancellationTokenSource _cts = new();
    private Task? _loop;

    private BluetoothLEDevice? _device;
    private GattDeviceService? _service;
    private GattCharacteristic? _characteristic;

    public HeartRateMonitor(string? nameFilter) => _nameFilter = nameFilter;

    public void Start() => _loop = Task.Run(() => RunAsync(_cts.Token));

    private void Report(LinkState state, string text) => StatusChanged?.Invoke(state, text);

    private async Task RunAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                Report(LinkState.Searching, "Searching for watch…");
                var (address, name) = await FindAsync(ct);

                Report(LinkState.Connecting, $"Connecting to {name}…");
                var lost = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                await ConnectAsync(address, lost, ct);
                Report(LinkState.Connected, name);

                using (ct.Register(() => lost.TrySetResult()))
                    await lost.Task;

                await ReleaseAsync();
                if (!ct.IsCancellationRequested)
                    Report(LinkState.Searching, "Connection lost – reconnecting…");
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                await ReleaseAsync();
                Report(LinkState.Error, $"Connection failed – retrying ({ex.Message.Trim()})");
                try { await Task.Delay(3000, ct); }
                catch (OperationCanceledException) { break; }
            }
        }
        await ReleaseAsync();
    }

    /// <summary>One-off scan (used by the installer): the watch's name, or null if none shows up in time.</summary>
    public static async Task<string?> FindWatchNameAsync(TimeSpan timeout)
    {
        using var cts = new CancellationTokenSource(timeout);
        try
        {
            var (_, name) = await new HeartRateMonitor(null).FindAsync(cts.Token);
            return name;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
    }

    /// <summary>Scan until a device advertising the Heart Rate service shows up.</summary>
    private async Task<(ulong Address, string Name)> FindAsync(CancellationToken ct)
    {
        var names = new Dictionary<ulong, string>();
        var heartRateDevices = new HashSet<ulong>();
        var found = new TaskCompletionSource<(ulong, string)>(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new object();

        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        watcher.Received += (_, e) =>
        {
            lock (gate)
            {
                var localName = e.Advertisement.LocalName;
                if (!string.IsNullOrWhiteSpace(localName))
                    names[e.BluetoothAddress] = localName;
                if (e.Advertisement.ServiceUuids.Contains(GattServiceUuids.HeartRate))
                    heartRateDevices.Add(e.BluetoothAddress);
                if (!heartRateDevices.Contains(e.BluetoothAddress))
                    return;

                names.TryGetValue(e.BluetoothAddress, out var name);
                if (_nameFilter is not null &&
                    (name is null || !name.Contains(_nameFilter, StringComparison.OrdinalIgnoreCase)))
                    return;
                found.TrySetResult((e.BluetoothAddress, name ?? "heart-rate sensor"));
            }
        };

        watcher.Start();
        try
        {
            using var reg = ct.Register(() => found.TrySetCanceled(ct));
            _ = Task.Delay(TimeSpan.FromSeconds(15), ct)
                .ContinueWith(t =>
                {
                    if (!t.IsCanceled && !found.Task.IsCompleted)
                        Report(LinkState.Searching, "Searching… is Broadcast Heart Rate on?");
                }, TaskScheduler.Default);
            return await found.Task;
        }
        finally
        {
            watcher.Stop();
        }
    }

    private async Task ConnectAsync(ulong address, TaskCompletionSource lost, CancellationToken ct)
    {
        _device = await BluetoothLEDevice.FromBluetoothAddressAsync(address).AsTask(ct)
                  ?? throw new InvalidOperationException("watch not reachable");
        _device.ConnectionStatusChanged += (d, _) =>
        {
            if (d.ConnectionStatus == BluetoothConnectionStatus.Disconnected)
                lost.TrySetResult();
        };

        var services = await _device
            .GetGattServicesForUuidAsync(GattServiceUuids.HeartRate, BluetoothCacheMode.Uncached)
            .AsTask(ct);
        if (services.Status != GattCommunicationStatus.Success || services.Services.Count == 0)
            throw new InvalidOperationException($"heart-rate service {services.Status}");
        _service = services.Services[0];

        var chars = await _service
            .GetCharacteristicsForUuidAsync(GattCharacteristicUuids.HeartRateMeasurement, BluetoothCacheMode.Uncached)
            .AsTask(ct);
        if (chars.Status != GattCommunicationStatus.Success || chars.Characteristics.Count == 0)
            throw new InvalidOperationException($"measurement characteristic {chars.Status}");
        _characteristic = chars.Characteristics[0];
        _characteristic.ValueChanged += OnValueChanged;

        var status = await _characteristic
            .WriteClientCharacteristicConfigurationDescriptorAsync(
                GattClientCharacteristicConfigurationDescriptorValue.Notify)
            .AsTask(ct);
        if (status != GattCommunicationStatus.Success)
            throw new InvalidOperationException($"subscribe {status}");
    }

    private void OnValueChanged(GattCharacteristic sender, GattValueChangedEventArgs args)
    {
        var reader = DataReader.FromBuffer(args.CharacteristicValue);
        var bytes = new byte[reader.UnconsumedBufferLength];
        reader.ReadBytes(bytes);
        try
        {
            Measurement?.Invoke(HeartRateParser.Parse(bytes));
        }
        catch (FormatException)
        {
            // Ignore a malformed packet; the next one arrives within a second.
        }
    }

    /// <summary>
    /// Unsubscribe and close the link. Leaving it open keeps the watch busy and
    /// blocks the next connection until Windows times it out.
    /// </summary>
    private async Task ReleaseAsync()
    {
        var characteristic = Interlocked.Exchange(ref _characteristic, null);
        if (characteristic is not null)
        {
            characteristic.ValueChanged -= OnValueChanged;
            try
            {
                await characteristic
                    .WriteClientCharacteristicConfigurationDescriptorAsync(
                        GattClientCharacteristicConfigurationDescriptorValue.None)
                    .AsTask()
                    .WaitAsync(TimeSpan.FromSeconds(2));
            }
            catch
            {
                // Already gone; disposing below still releases it.
            }
        }
        Interlocked.Exchange(ref _service, null)?.Dispose();
        Interlocked.Exchange(ref _device, null)?.Dispose();
    }

    public async ValueTask DisposeAsync()
    {
        _cts.Cancel();
        if (_loop is not null)
        {
            try { await _loop.WaitAsync(TimeSpan.FromSeconds(5)); }
            catch { /* best effort on shutdown */ }
        }
        _cts.Dispose();
    }
}
