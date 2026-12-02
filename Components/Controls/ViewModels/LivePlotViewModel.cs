using SeniorDesign.Components.Controls.Display;
using System;
using System.Collections.Generic;
using System.Text;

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
