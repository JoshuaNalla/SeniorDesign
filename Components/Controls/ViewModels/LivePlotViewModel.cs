using SeniorDesign.Components.Controls.Display;
using SeniorDesign.src.SensorCollection;

namespace SeniorDesign.Components.Controls.ViewModels
{
    public class LivePlotViewModel : IdentifiableControl
    {
        public LivePlot Plot { get; set; }
        public SensorPacketField Field { get; }
        public string PlotName { get; set; }

        /// <summary>Fixed y-axis range for this plot, or null to auto-scale.</summary>
        public AxisRange? YRange { get; set; }

        public LivePlotViewModel(SensorPacketField field) : base()
        {
            Field = field;
            PlotName = field.ToString();
            YRange = SensorFieldRanges.For(field);
        }
    }
}
