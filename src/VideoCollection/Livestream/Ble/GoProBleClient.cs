using Google.Protobuf;

namespace SeniorDesign.src.VideoCollection.Livestream.Ble;

public sealed class GoProBleException : Exception
{
    public GoProBleException(string message) : base(message) { }
}

/// <summary>
/// Speaks the Open GoPro BLE protocol on top of an <see cref="IGoProBleTransport"/>:
/// frames outgoing messages into packets, rebuilds incoming ones, and matches responses to requests.
///
/// Three message shapes are used:
///   TLV command   [commandId, paramLength, param...]  answered by [commandId, status]
///   setting       [settingId, valueLength, value...]  answered by [settingId, status]
///   protobuf      [featureId, actionId, proto...]     answered by [featureId, responseActionId, proto...]
/// </summary>
public sealed class GoProBleClient : IAsyncDisposable
{
    private readonly IGoProBleTransport _transport;
    private readonly Dictionary<GoProChannel, BlePacketAccumulator> _accumulators =
        Enum.GetValues<GoProChannel>().ToDictionary(c => c, _ => new BlePacketAccumulator());
    private readonly List<Waiter> _waiters = new();
    private readonly object _gate = new();
    private readonly SemaphoreSlim _writeLock = new(1, 1);

    public GoProBleClient(IGoProBleTransport transport)
    {
        _transport = transport;
        _transport.PacketReceived += OnPacketReceived;
        _transport.Disconnected += OnDisconnected;
    }

    /// <summary>How long to wait for the camera to answer a request.</summary>
    public TimeSpan ResponseTimeout { get; init; } = TimeSpan.FromSeconds(5);

    public bool IsConnected => _transport.IsConnected;

    /// <summary>Every complete message from the camera, responses and unsolicited notifications alike.</summary>
    public event Action<GoProChannel, byte[]>? MessageReceived;

    /// <summary>Raised if the BLE link drops.</summary>
    public event Action? Disconnected;

    public Task ConnectAsync(CancellationToken ct = default) => _transport.ConnectAsync(ct);

    /// <summary>Sends a TLV command and throws unless the camera reports success.</summary>
    public async Task SendCommandAsync(byte commandId, byte[] parameter, CancellationToken ct = default)
    {
        byte[] message = parameter.Length == 0 ? [commandId] : [commandId, (byte)parameter.Length, .. parameter];
        var response = await RequestAsync(GoProChannel.Command, message, m => m.Length >= 2 && m[0] == commandId, ct);
        EnsureTlvSuccess(response, $"command 0x{commandId:X2}");
    }

    /// <summary>Sets a one-byte setting and throws unless the camera reports success.</summary>
    public async Task SetSettingAsync(byte settingId, byte value, CancellationToken ct = default)
    {
        var response = await RequestAsync(GoProChannel.Settings, [settingId, 1, value], m => m.Length >= 2 && m[0] == settingId, ct);
        EnsureTlvSuccess(response, $"setting {settingId}");
    }

    /// <summary>Sends a protobuf request and parses the matching protobuf response.</summary>
    public async Task<TResponse> RequestProtobufAsync<TResponse>(
        GoProChannel channel, byte featureId, byte actionId, IMessage request,
        byte responseActionId, MessageParser<TResponse> parser, CancellationToken ct = default)
        where TResponse : IMessage<TResponse>
    {
        byte[] message = [featureId, actionId, .. request.ToByteArray()];
        var response = await RequestAsync(channel, message, m => IsProtobuf(m, featureId, responseActionId), ct);
        return parser.ParseFrom(response, 2, response.Length - 2);
    }

    /// <summary>
    /// Waits for a protobuf notification that satisfies <paramref name="until"/>. The waiter is registered
    /// before this method returns, so call it first, then send the request that triggers the notification.
    /// </summary>
    public Task<T> WaitForProtobufAsync<T>(
        GoProChannel channel, byte featureId, byte actionId, MessageParser<T> parser,
        Func<T, bool> until, TimeSpan timeout, CancellationToken ct = default)
        where T : IMessage<T>
    {
        var waiter = AddWaiter(channel, m =>
        {
            if (!IsProtobuf(m, featureId, actionId)) return false;
            try { return until(parser.ParseFrom(m, 2, m.Length - 2)); }
            catch (InvalidProtocolBufferException) { return false; }
        });

        return Await();

        async Task<T> Await()
        {
            var message = await WaitAsync(waiter, timeout, $"notification 0x{featureId:X2}/0x{actionId:X2}", ct);
            return parser.ParseFrom(message, 2, message.Length - 2);
        }
    }

    /// <summary>Writes a message without waiting for an answer.</summary>
    public async Task WriteMessageAsync(GoProChannel channel, byte[] message, CancellationToken ct = default)
    {
        await _writeLock.WaitAsync(ct);
        try
        {
            foreach (var packet in BlePacketFramer.Fragment(message))
                await _transport.WriteAsync(channel, packet, ct);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public static bool IsProtobuf(byte[] message, byte featureId, byte actionId) =>
        message.Length >= 2 && message[0] == featureId && message[1] == actionId;

    private async Task<byte[]> RequestAsync(GoProChannel channel, byte[] message, Func<byte[], bool> isResponse, CancellationToken ct)
    {
        // Register before writing: the camera can answer before WriteAsync returns.
        var waiter = AddWaiter(channel, isResponse);
        try
        {
            await WriteMessageAsync(channel, message, ct);
        }
        catch
        {
            RemoveWaiter(waiter);
            throw;
        }
        return await WaitAsync(waiter, ResponseTimeout, $"response to 0x{message[0]:X2} on {channel}", ct);
    }

    private async Task<byte[]> WaitAsync(Waiter waiter, TimeSpan timeout, string what, CancellationToken ct)
    {
        try
        {
            return await waiter.Completion.Task.WaitAsync(timeout, ct);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException($"The camera did not send the {what} within {timeout.TotalSeconds:0.#} s.");
        }
        finally
        {
            RemoveWaiter(waiter);
        }
    }

    private Waiter AddWaiter(GoProChannel channel, Func<byte[], bool> matches)
    {
        var waiter = new Waiter(channel, matches);
        lock (_gate) _waiters.Add(waiter);
        return waiter;
    }

    private void RemoveWaiter(Waiter waiter)
    {
        lock (_gate) _waiters.Remove(waiter);
    }

    private void OnPacketReceived(GoProChannel channel, byte[] packet)
    {
        byte[]? message;
        List<Waiter> matched;
        lock (_gate)
        {
            message = _accumulators[channel].Add(packet);
            if (message is null) return;
            matched = _waiters.Where(w => w.Channel == channel && w.Matches(message)).ToList();
            foreach (var w in matched) _waiters.Remove(w);
        }

        foreach (var w in matched) w.Completion.TrySetResult(message);
        MessageReceived?.Invoke(channel, message);
    }

    private void OnDisconnected() => Disconnected?.Invoke();

    private static void EnsureTlvSuccess(byte[] response, string what)
    {
        // Status byte: 0 = success, 1 = error, 2 = invalid parameter.
        var status = response[1];
        if (status != 0)
            throw new GoProBleException($"The camera rejected {what} (status {status}).");
    }

    public async ValueTask DisposeAsync()
    {
        _transport.PacketReceived -= OnPacketReceived;
        _transport.Disconnected -= OnDisconnected;
        lock (_gate)
        {
            foreach (var w in _waiters) w.Completion.TrySetCanceled();
            _waiters.Clear();
        }
        await _transport.DisposeAsync();
        _writeLock.Dispose();
    }

    private sealed record Waiter(GoProChannel Channel, Func<byte[], bool> Matches)
    {
        public TaskCompletionSource<byte[]> Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
