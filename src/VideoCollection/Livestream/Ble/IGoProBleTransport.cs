namespace SeniorDesign.src.VideoCollection.Livestream.Ble;

/// <summary>
/// Raw BLE access to one GoPro: write packets to a characteristic and receive notification packets.
/// Knows nothing about GoPro message framing. That lives in <see cref="GoProBleClient"/>.
/// The real implementation is <c>WindowsGoProBleTransport</c>; tests use a fake.
/// </summary>
public interface IGoProBleTransport : IAsyncDisposable
{
    bool IsConnected { get; }

    /// <summary>Finds a GoPro, pairs if needed, and subscribes to every response characteristic.</summary>
    Task ConnectAsync(CancellationToken ct = default);

    /// <summary>Writes one packet (at most 20 bytes) to the write characteristic of <paramref name="channel"/>.</summary>
    Task WriteAsync(GoProChannel channel, byte[] packet, CancellationToken ct = default);

    /// <summary>One notification packet from the response characteristic of a channel.</summary>
    event Action<GoProChannel, byte[]>? PacketReceived;

    /// <summary>Raised if the BLE link drops.</summary>
    event Action? Disconnected;
}
