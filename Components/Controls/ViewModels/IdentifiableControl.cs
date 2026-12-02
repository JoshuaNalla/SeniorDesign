using System;
using System.Collections.Generic;
using System.Text;

namespace SeniorDesign.Components.Controls.Display
{
    public class IdentifiableControl
    {
        private int IncrementID { get; set; } = 0;
        public string ID { get; set; }

        public IdentifiableControl()
        {
            this.ID = IncrementID++.ToString();
        }
    }
}
