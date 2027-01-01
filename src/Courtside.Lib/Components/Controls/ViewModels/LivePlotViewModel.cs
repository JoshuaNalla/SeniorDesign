using SeniorDesign.Components.Controls.Display;
using SeniorDesign.Sensors;

namespace SeniorDesign.Components.Controls.ViewModels;

public class LivePlotViewModel
{
    public LivePlot? Plot { get; set; }
    public SensorPacketField Field { get; }
    public string PlotName { get; set; }
    public AxisRange? YRange { get; set; }

    public LivePlotViewModel(SensorPacketField field)
    {
        Field = field;
        PlotName = field.ToString();
        YRange = SensorFieldRanges.For(field);
    }
}
