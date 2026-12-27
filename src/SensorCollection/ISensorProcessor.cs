using SeniorDesign.src.SensorCollection;

namespace SeniorDesign.src.SensorProcessing;

internal enum SensorState
{
    Idle,
    Scanning,
    Ready,
    Streaming
}

internal interface ISensorProcessor : IDisposable
{
    public static readonly int CONNECTION_TIME = 10000;
    public static readonly int CONNECTION_ATTEMPTS = 3;
    public static abstract ISensorProcessor Instance { get; }

    public SensorState State { get; }

    /// <summary>How many sensors are connected right now, including ones from earlier scans.</summary>
    public int ConnectedCount { get; }

    public event Action<string>? SensorConnected;

    /// <summary>
    /// Connect to all sensors within bluetooth range asynchronously as advertisements arrive.
    /// </summary>
    public Task<bool> ConnectNearbySensorsAsync(TimeSpan? scanWindow = null, CancellationToken ct = default);

    /// <summary>
    /// Begin live data streaming from sensors.
    /// </summary>
    public Task<bool> BeginDataLivestreamAsync();

    /// <summary>
    /// End live data streaming from sensors.
    /// </summary>
    public Task<bool> EndDataLivestreamAsync();

    /// <summary>
    /// Calibrate the streaming sensors while the player stands still: resets each sensor's heading,
    /// so yaw reads zero in the current pose. Roll and pitch are not zeroed (they stay relative to
    /// gravity). Returns false if no sensor is streaming or any reset fails.
    /// </summary>
    public Task<bool> CalibrateAsync();

    /// <summary>
    /// Disconnect from all connected sensors.
    /// </summary>
    public Task<bool> DisconnectSensorsAsync();

    /// <summary>
    /// Get the next data packet from the sensors or null if none is available.
    /// </summary>
    public SensorDataPacket? GetNextPacket();
}
