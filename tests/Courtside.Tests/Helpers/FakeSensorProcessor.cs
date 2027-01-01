namespace Tests;

using SeniorDesign.Sensors;

internal sealed class FakeSensorProcessor : ISensorProcessor
{
    public SensorState State => SensorState.Idle;
    public int ConnectedCount => 0;
    public event Action<string>? SensorConnected { add { } remove { } }

    public Task<bool> ConnectNearbySensorsAsync(TimeSpan? scanWindow = null, CancellationToken ct = default) =>
        Task.FromResult(false);

    public Task<bool> BeginDataLivestreamAsync() => Task.FromResult(false);
    public Task<bool> EndDataLivestreamAsync() => Task.FromResult(false);
    public Task<bool> CalibrateAsync() => Task.FromResult(false);
    public Task<bool> DisconnectSensorsAsync() => Task.FromResult(true);
    public SensorDataPacket? GetNextPacket() => null;
    public void Dispose() { }
}
