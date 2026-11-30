using MovellaDotPcSdk;
using System;
using System.Collections.Generic;
using System.Text;

namespace SeniorDesign.src.SensorCollection.XSens
{
    internal class XSensSensorUtils
    {
        public static SensorDataPacket TransmutePacket(XsDataPacket? packet)
        {
            XsEuler? orientation = packet?.orientationEuler();
            XsVector? acceleration = packet?.freeAcceleration();
            Utils.ErrorIfNull(packet, orientation, acceleration);

            Dictionary<string, double> data = [];
            data.Add("Roll", orientation.roll());
            data.Add("Pitch", orientation.pitch());
            data.Add("Yaw", orientation.yaw());
            data.Add("AccelerationX", acceleration.value(0));
            data.Add("AccelerationY", acceleration.value(1));
            data.Add("AccelerationZ", acceleration.value(2));

            return new SensorDataPacket
            {
                SensorID = packet.deviceId()?.ToString() ?? string.Empty,
                SampleTime = XSensSensorUtils.DateTimeFromSensorTime(packet.estimatedTimeOfSampling().toTimeInfo()),
                ArrivalTime = XSensSensorUtils.DateTimeFromSensorTime(packet.timeOfArrival().toTimeInfo()),
                Data = data
            };
        }

        private static DateTime DateTimeFromSensorTime(XsTimeInfo timeinfo)
        {
            DateTime time = new DateTime(
                year: timeinfo.m_year,
                month: timeinfo.m_month,
                day: timeinfo.m_day,
                hour: timeinfo.m_hour,
                minute: timeinfo.m_minute,
                second: timeinfo.m_second,
                kind: DateTimeKind.Utc
                );

            long ticks = timeinfo.m_nano / 100;
            return time.AddTicks( ticks );
        }
    }
}
