#if WINDOWS
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.Advertisement;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Foundation;

namespace SeniorDesign.src.VideoCollection.Livestream.Ble;

/// <summary>
/// <see cref="IGoProBleTransport"/> over the Windows BLE stack (WinRT).
///
/// The first connection needs the camera in pairing mode:
/// Preferences > Wireless Connections > Connect Device > GoPro Quik App.
/// Later connections reuse the Windows pairing.
/// </summary>
public sealed class WindowsGoProBleTransport : IGoProBleTransport
{
    private readonly string? _cameraName;
    private readonly Dictionary<Guid, GattDeviceService> _services = new();
    private readonly Dictionary<GoProChannel, GattCharacteristic> _writeCharacteristics = new();
    // Keep references to the subscribed characteristics, or their ValueChanged events stop firing.
    private readonly List<(GattCharacteristic Characteristic, TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> Handler)> _subscriptions = new();
    private BluetoothLEDevice? _device;

    /// <param name="cameraName">
    /// Optional advertised name to connect to, such as "GoPro 1234" (the last four digits of the serial).
    /// If null, the first GoPro found is used.
    /// </param>
    public WindowsGoProBleTransport(string? cameraName = null) => _cameraName = cameraName;

    public TimeSpan ScanTimeout { get; init; } = TimeSpan.FromSeconds(15);

    public bool IsConnected => _device?.ConnectionStatus == BluetoothConnectionStatus.Connected && _subscriptions.Count > 0;

    public event Action<GoProChannel, byte[]>? PacketReceived;
    public event Action? Disconnected;

    public async Task ConnectAsync(CancellationToken ct = default)
    {
        if (IsConnected) return;
        await DisconnectAsync();

        var address = await FindCameraAsync(ct);
        _device = await BluetoothLEDevice.FromBluetoothAddressAsync(address)
            ?? throw new GoProBleException("Windows found the GoPro but could not open it.");
        _device.ConnectionStatusChanged += OnConnectionStatusChanged;

        await EnsurePairedAsync(_device);

        foreach (var channel in Enum.GetValues<GoProChannel>())
        {
            var service = await GetServiceAsync(GoProBleIds.ServiceFor(channel), ct);
            _writeCharacteristics[channel] = await GetCharacteristicAsync(service, GoProBleIds.WriteCharacteristic(channel), ct);

            var response = await GetCharacteristicAsync(service, GoProBleIds.ResponseCharacteristic(channel), ct);
            var status = await response
                .WriteClientCharacteristicConfigurationDescriptorAsync(GattClientCharacteristicConfigurationDescriptorValue.Notify)
                .AsTask(ct);
            if (status != GattCommunicationStatus.Success)
                throw new GoProBleException($"Could not subscribe to GoPro {channel} responses ({status}).");

            var ch = channel;
            TypedEventHandler<GattCharacteristic, GattValueChangedEventArgs> handler =
                (_, args) => PacketReceived?.Invoke(ch, args.CharacteristicValue.ToArray());
            response.ValueChanged += handler;
            _subscriptions.Add((response, handler));
        }
    }

    public async Task WriteAsync(GoProChannel channel, byte[] packet, CancellationToken ct = default)
    {
        if (!_writeCharacteristics.TryGetValue(channel, out var characteristic))
            throw new InvalidOperationException("Connect to the camera before writing to it.");

        var result = await characteristic
            .WriteValueWithResultAsync(packet.AsBuffer(), GattWriteOption.WriteWithResponse)
            .AsTask(ct);
        if (result.Status != GattCommunicationStatus.Success)
            throw new GoProBleException($"BLE write to {channel} failed ({result.Status}).");
    }

    private async Task<ulong> FindCameraAsync(CancellationToken ct)
    {
        var found = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
        var watcher = new BluetoothLEAdvertisementWatcher { ScanningMode = BluetoothLEScanningMode.Active };
        watcher.Received += (_, args) =>
        {
            var name = args.Advertisement.LocalName ?? "";
            var isGoPro = args.Advertisement.ServiceUuids.Contains(GoProBleIds.ControlAndQueryService)
                          || name.StartsWith("GoPro", StringComparison.OrdinalIgnoreCase);
            if (!isGoPro) return;
            // The name usually arrives in the scan response, so a nameless advert can't be ruled out yet.
            if (_cameraName is not null && !string.Equals(name, _cameraName, StringComparison.OrdinalIgnoreCase)) return;
            found.TrySetResult(args.BluetoothAddress);
        };

        watcher.Start();
        try
        {
            return await found.Task.WaitAsync(ScanTimeout, ct);
        }
        catch (TimeoutException)
        {
            throw new GoProBleException(
                $"No GoPro{(_cameraName is null ? "" : $" named \"{_cameraName}\"")} found over Bluetooth within " +
                $"{ScanTimeout.TotalSeconds:0} s. Check the camera is on and its wireless connections are enabled.");
        }
        finally
        {
            watcher.Stop();
        }
    }

    private static async Task EnsurePairedAsync(BluetoothLEDevice device)
    {
        var pairing = device.DeviceInformation.Pairing;
        if (pairing.IsPaired) return;
        if (!pairing.CanPair)
            throw new GoProBleException(
                "The GoPro is not paired with this PC and is not accepting new pairings. On the camera open " +
                "Preferences > Wireless Connections > Connect Device > GoPro Quik App, then try again.");

        TypedEventHandler<DeviceInformationCustomPairing, DevicePairingRequestedEventArgs> accept = (_, args) => args.Accept();
        pairing.Custom.PairingRequested += accept;
        try
        {
            var result = await pairing.Custom.PairAsync(DevicePairingKinds.ConfirmOnly, DevicePairingProtectionLevel.Encryption);
            if (result.Status is not (DevicePairingResultStatus.Paired or DevicePairingResultStatus.AlreadyPaired))
                throw new GoProBleException($"Pairing with the GoPro failed ({result.Status}).");
        }
        finally
        {
            pairing.Custom.PairingRequested -= accept;
        }
    }

    private async Task<GattDeviceService> GetServiceAsync(Guid uuid, CancellationToken ct)
    {
        if (_services.TryGetValue(uuid, out var cached)) return cached;

        var result = await _device!.GetGattServicesForUuidAsync(uuid, BluetoothCacheMode.Uncached).AsTask(ct);
        if (result.Status != GattCommunicationStatus.Success || result.Services.Count == 0)
            throw new GoProBleException($"The GoPro does not expose BLE service {uuid} ({result.Status}).");
        return _services[uuid] = result.Services[0];
    }

    private static async Task<GattCharacteristic> GetCharacteristicAsync(GattDeviceService service, Guid uuid, CancellationToken ct)
    {
        var result = await service.GetCharacteristicsForUuidAsync(uuid, BluetoothCacheMode.Uncached).AsTask(ct);
        if (result.Status != GattCommunicationStatus.Success || result.Characteristics.Count == 0)
            throw new GoProBleException($"The GoPro does not expose BLE characteristic {uuid} ({result.Status}).");
        return result.Characteristics[0];
    }

    private void OnConnectionStatusChanged(BluetoothLEDevice sender, object args)
    {
        if (sender.ConnectionStatus == BluetoothConnectionStatus.Disconnected)
            Disconnected?.Invoke();
    }

    private Task DisconnectAsync()
    {
        foreach (var (characteristic, handler) in _subscriptions)
            characteristic.ValueChanged -= handler;
        _subscriptions.Clear();
        _writeCharacteristics.Clear();

        foreach (var service in _services.Values) service.Dispose();
        _services.Clear();

        if (_device is not null)
        {
            _device.ConnectionStatusChanged -= OnConnectionStatusChanged;
            _device.Dispose();
            _device = null;
        }
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync() => await DisconnectAsync();
}
#endif
