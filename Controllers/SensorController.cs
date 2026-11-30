using SeniorDesign.Components.Controls;
using SeniorDesign.src.SensorCollection;
using SeniorDesign.src.SensorCollection.XSens;
using SeniorDesign.src.SensorProcessing;

namespace SeniorDesign.Controllers
{
    public class SensorController
    {
        public static SensorController Instance { get; } = new();
        public List<LivePlotCollection> LivePlotCollections = [];

        private ISensorProcessor SensorProcessor { get; set; } = SensorProcessorFactory.GetSensorProcessor();
        private PeriodicTimer Timer { get; set; } = new PeriodicTimer(TimeSpan.FromMilliseconds(100));

        public async Task Bind()
        {
            while (await Timer.WaitForNextTickAsync())
            {
                await Update();
            }
        }

        private async Task Update()
        {
            AddNewValues();
            Refresh();
        }

        private void AddNewValues()
        {
            SensorDataPacket? packet;
            while (true)
            {
                packet = SensorProcessor.GetNextPacket();
                if (packet == null) break;
                if (!LivePlotCollections.Where(x => x.CollectionID != packet.SensorID).Any())
                    BindPlotCollection(packet.SensorID, packet.Data.Keys.ToList());

                LivePlotCollection plotCollection = LivePlotCollections.Where(x => x.CollectionID == packet.SensorID).Single();
                foreach (var point in packet.Data)
                {
                    plotCollection.AddValue(point.Key, point.Value);
                }
            }
        }

        private void BindPlotCollection(string dataId, List<string> dataFields)
        {
            LivePlotCollections.Add(new LivePlotCollection(dataId, dataFields));
        }

        public void Refresh()
        {
            foreach (var livePlotCollection in LivePlotCollections)
            {
                livePlotCollection.Refresh();
            }
        }
    }
}
