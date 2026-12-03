using System;
using System.Collections.Generic;
using System.Text;

namespace SeniorDesign.src
{
    internal class Settings
    {
        public static SensorType SensorType { get; set; } = SensorType.MovellaDot;      //Hardcoded, but this should be changed in the future.
    }

    public enum SensorType
    {
        MovellaDot
    }
}
