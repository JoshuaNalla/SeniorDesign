using SeniorDesign.Components.Controls.ViewModels;
using SeniorDesign.src.SensorCollection;
using SeniorDesign.src.SensorCollection.XSens;
using SeniorDesign.src.SensorProcessing;
using System.Collections.Concurrent;

namespace SeniorDesign.Controllers
{
    public class SensorController
    {
        public static SensorController Instance { get; } = new();
        // Sensor ID -> (field -> plot). One plot per field the sensor sends.
        public ConcurrentDictionary<string, Dictionary<SensorPacketField, LivePlotViewModel>> LivePlotGroups = new();

        private ISensorProcessor SensorProcessor { get; set; } = SensorProcessorFactory.GetSensorProcessor();
        private PeriodicTimer Timer { get; set; } = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        private Action PageRefresh { get; set; }
        private int isBound = 0;

        public void Init(Action PageRefresh)
        {
            CrashLog.Write("SensorController.Init", "Registering PageRefresh");
            this.PageRefresh -= PageRefresh;
            this.PageRefresh += PageRefresh;
        }

        public void Release(Action PageRefresh)
        {
            CrashLog.Write("SensorController.Release", "Unregistering PageRefresh");
            this.PageRefresh -= PageRefresh;
        }

        public async Task Bind()
        {
            if (Interlocked.Exchange(ref isBound, 1) == 1)
            {
                CrashLog.Write("SensorController.Bind", "Already bound; skipping duplicate Bind()");
                return;
            }

            CrashLog.Write("SensorController.Bind", "Bind loop starting");
            try
            {
                await Update();
                while (await Timer.WaitForNextTickAsync())
                {
                    await Update();
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("SensorController.Bind", ex);
                throw;
            }
            finally
            {
                CrashLog.Write("SensorController.Bind", "Bind loop exited");
                Interlocked.Exchange(ref isBound, 0);
            }
        }

        private async Task Update()
        {
            try
            {
                AddNewValues();
                Refresh();
            }
            catch (Exception ex)
            {
                CrashLog.Error("SensorController.Update", ex);
                throw;
            }
        }

        private void AddNewValues()
        {
            try
            {
                List<SensorDataPacket> packets = GetDataPackets();
                foreach (var packet in packets)
                {
                    if (!LivePlotGroups.TryGetValue(packet.SensorID, out Dictionary<SensorPacketField, LivePlotViewModel>? livePlotGroup))
                    {
                        CrashLog.Write("SensorController.AddNewValues", $"Binding new plot group for SensorID={packet.SensorID}");
                        BindPlotGroup(packet.SensorID, packet.Data.Keys.ToList());
                        livePlotGroup = LivePlotGroups[packet.SensorID];
                    }

                    PageRefresh?.Invoke();

                    foreach (var point in packet.Data)
                        livePlotGroup[point.Key].Plot?.AddValue(point.Value);
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("SensorController.AddNewValues", ex);
                throw;
            }
        }

        private List<SensorDataPacket> GetDataPackets()
        {
            List<SensorDataPacket> packets = [];
            try
            {
                while (true)
                {
                    SensorDataPacket? packet = SensorProcessor.GetNextPacket();
                    if (packet == null) break;
                    packets.Add(packet);
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("SensorController.GetDataPackets", ex);
                throw;
            }
            return packets;
        }

        private void BindPlotGroup(string dataId, List<SensorPacketField> dataFields)
        {
            try
            {
                Dictionary<SensorPacketField, LivePlotViewModel> livePlotGroup = [];
                foreach (var field in dataFields)
                {
                    livePlotGroup.Add(field, new LivePlotViewModel(field));
                }
                LivePlotGroups.TryAdd(dataId, livePlotGroup);
            }
            catch (Exception ex)
            {
                CrashLog.Error("SensorController.BindPlotGroup", ex);
                throw;
            }
        }

        public void Refresh()
        {
            try
            {
                foreach (var LivePlotCollection in LivePlotGroups.Values)
                    foreach (var LivePlot in LivePlotCollection.Values)
                        LivePlot.Plot?.Refresh();
            }
            catch (Exception ex)
            {
                CrashLog.Error("SensorController.Refresh", ex);
                throw;
            }
        }
    }
}
