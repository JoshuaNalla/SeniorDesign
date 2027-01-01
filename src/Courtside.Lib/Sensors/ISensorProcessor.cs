namespace SeniorDesign.Sensors;

public enum SensorState
{
    Idle,
    Scanning,
    Ready,
    Streaming
}

public interface ISensorProcessor : IDisposable
{
    public const int CONNECTION_TIME = 10000;
    public const int CONNECTION_ATTEMPTS = 3;

    SensorState State { get; }
    int ConnectedCount { get; }
    event Action<string>? SensorConnected;

    Task<bool> ConnectNearbySensorsAsync(TimeSpan? scanWindow = null, CancellationToken ct = default);
    Task<bool> BeginDataLivestreamAsync();
    Task<bool> EndDataLivestreamAsync();
    Task<bool> CalibrateAsync();
    Task<bool> DisconnectSensorsAsync();
    SensorDataPacket? GetNextPacket();
}
