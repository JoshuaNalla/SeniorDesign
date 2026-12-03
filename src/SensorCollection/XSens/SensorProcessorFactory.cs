using SeniorDesign.src.SensorProcessing;
using SeniorDesign.src.SensorProcessing.XSens;
using System;
using System.Collections.Generic;
using System.Text;

namespace SeniorDesign.src.SensorCollection.XSens
{
    internal class SensorProcessorFactory
    {
        public static ISensorProcessor GetSensorProcessor()
        {
            switch (Settings.SensorType)
            {
                case SensorType.MovellaDot:
                    return XSensSensorProcessor.Instance;
                default:
                    throw new Exception("No chosen sensor type.");
            }
        }
    }
}
