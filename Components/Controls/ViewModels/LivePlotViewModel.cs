using SeniorDesign.Components.Controls.Display;

namespace SeniorDesign.Components.Controls.ViewModels
{
    public class LivePlotViewModel : IdentifiableControl
    {
        public LivePlot Plot { get; set; }
        public string PlotName { get; set; }

        public LivePlotViewModel(string plotName) : base()
        {
            PlotName = plotName;
        }
    }
}
