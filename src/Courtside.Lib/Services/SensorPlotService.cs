using System.Collections.Concurrent;
using SeniorDesign.Components.Controls.ViewModels;
using SeniorDesign.Sensors;

namespace SeniorDesign.Services;

public class SensorPlotService(ISensorProcessor sensorProcessor)
{
    public ConcurrentDictionary<string, Dictionary<SensorPacketField, LivePlotViewModel>> LivePlotGroups { get; } = new();

    private PeriodicTimer Timer { get; } = new(TimeSpan.FromMilliseconds(100));
    private Action? _pageRefresh;
    private int _isBound;

    public void Init(Action pageRefresh)
    {
        _pageRefresh -= pageRefresh;
        _pageRefresh += pageRefresh;
    }

    public void Release(Action pageRefresh)
    {
        _pageRefresh -= pageRefresh;
    }

    public async Task Bind()
    {
        if (Interlocked.Exchange(ref _isBound, 1) == 1)
            return;

        try
        {
            Update();
            while (await Timer.WaitForNextTickAsync())
            {
                Update();
            }
        }
        catch (Exception ex)
        {
            CrashLog.Error("SensorPlotService.Bind", ex);
            throw;
        }
        finally
        {
            Interlocked.Exchange(ref _isBound, 0);
        }
    }

    private void Update()
    {
        AddNewValues();
        Refresh();
    }

    private void AddNewValues()
    {
        foreach (var packet in GetDataPackets())
        {
            if (!LivePlotGroups.TryGetValue(packet.SensorID, out var livePlotGroup))
            {
                BindPlotGroup(packet.SensorID, packet.Data.Keys.ToList());
                livePlotGroup = LivePlotGroups[packet.SensorID];
            }

            _pageRefresh?.Invoke();

            foreach (var point in packet.Data)
                livePlotGroup[point.Key].Plot?.AddValue(point.Value);
        }
    }

    private List<SensorDataPacket> GetDataPackets()
    {
        List<SensorDataPacket> packets = [];
        try
        {
            while (sensorProcessor.GetNextPacket() is { } packet)
            {
                packets.Add(packet);
            }
        }
        catch (Exception ex)
        {
            CrashLog.Error("SensorPlotService.GetDataPackets", ex);
            throw;
        }
        return packets;
    }

    private void BindPlotGroup(string sensorId, List<SensorPacketField> fields)
    {
        try
        {
            var livePlotGroup = fields.ToDictionary(field => field, field => new LivePlotViewModel(field));
            LivePlotGroups.TryAdd(sensorId, livePlotGroup);
        }
        catch (Exception ex)
        {
            CrashLog.Error("SensorPlotService.BindPlotGroup", ex);
            throw;
        }
    }

    public void Refresh()
    {
        try
        {
            foreach (var group in LivePlotGroups.Values)
            {
                foreach (var livePlot in group.Values)
                    livePlot.Plot?.Refresh();
            }
        }
        catch (Exception ex)
        {
            CrashLog.Error("SensorPlotService.Refresh", ex);
            throw;
        }
    }
}
