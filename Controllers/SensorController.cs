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
        public ConcurrentDictionary<string, Dictionary<string, LivePlotViewModel>> LivePlotGroups = new();

        private ISensorProcessor SensorProcessor { get; set; } = SensorProcessorFactory.GetSensorProcessor();
        private PeriodicTimer Timer { get; set; } = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        private Action PageRefresh { get; set; }
        private int isBound = 0;
        /// <summary>
        /// Initializes the controller.
        /// </summary>
        /// <param name="PageRefresh"></param>
        /// <returns></returns>
        public void Init(Action PageRefresh)
        {
            this.PageRefresh -= PageRefresh;
            this.PageRefresh += PageRefresh;
        }

        /// <summary>
        /// Unregisters a page refresh callback (call when the page is disposed).
        /// </summary>
        /// <param name="PageRefresh"></param>
        public void Release(Action PageRefresh)
        {
            this.PageRefresh -= PageRefresh;
        }

        /// <summary>
        /// Starts sensor data refreshing. Only one refresh loop runs at a time.
        /// </summary>
        public async Task Bind()
        {
           if (Interlocked.Exchange(ref isBound, 1) == 1) return;

            try
            {
                await Update();
                while (await Timer.WaitForNextTickAsync())
                {
                    await Update();
                }
            }
            finally
            {
                Interlocked.Exchange(ref isBound, 0);
            }
        }

        /// <summary>
        /// Method called by timer to add all new values and refreshing the plots.
        /// </summary>
        /// <returns></returns>
        private async Task Update()
        {
            AddNewValues();
            Refresh();
        }

        /// <summary>
        /// Collects all new sensor packets, adds new collections if needed, and adds data to plot collections.
        /// </summary>
        private void AddNewValues()
        {
            List<SensorDataPacket> packets = GetDataPackets();
            foreach (var packet in packets)
            {
                //If there is not a group with this SensorID, create a new one.
                if (!LivePlotGroups.TryGetValue(packet.SensorID, out Dictionary<string, LivePlotViewModel> livePlotGroup))
                {
                    BindPlotGroup(packet.SensorID, packet.Data.Keys.ToList());
                    livePlotGroup = LivePlotGroups[packet.SensorID];
                }

                PageRefresh?.Invoke();

                //Add the data.
                foreach (var point in packet.Data)
                    livePlotGroup[point.Key].Plot?.AddValue(point.Value);
            }
        }

        /// <summary>
        /// Gets a list of all incoming sensor data packets.
        /// </summary>
        /// <returns></returns>
        private List<SensorDataPacket> GetDataPackets()
        {
            List<SensorDataPacket> packets = [];
            while (true)
            {
                SensorDataPacket? packet = SensorProcessor.GetNextPacket();
                if (packet == null) break;
                packets.Add(packet);
            }
            return packets;
        }

        /// <summary>
        /// Creates a new collection for live plots.
        /// </summary>
        /// <param name="dataId"></param>
        /// <param name="dataFields"></param>
        private void BindPlotGroup(string dataId, List<string> dataFields)
        {
            Dictionary<string, LivePlotViewModel> livePlotGroup = [];
            foreach (var field in dataFields)
            {
                livePlotGroup.Add(field, new LivePlotViewModel(field));
            }
            LivePlotGroups.TryAdd(dataId, livePlotGroup);
        }

        /// <summary>
        /// Refreshes all live plots.
        /// </summary>
        public void Refresh()
        {
            foreach (var LivePlotCollection in LivePlotGroups.Values)
                foreach (var LivePlot in LivePlotCollection.Values)
                    LivePlot.Plot?.Refresh();
            //PageRefresh?.Invoke();
        }
    }
}
