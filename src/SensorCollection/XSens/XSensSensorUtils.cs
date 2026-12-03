using MovellaDotPcSdk;

namespace SeniorDesign.src.SensorCollection.XSens
{
    internal class XSensSensorUtils
    {
        public static SensorDataPacket TransmutePacket(XsDataPacket? packet)
        {
            try
            {
            XsEuler? orientation = packet?.orientationEuler();
            XsVector? acceleration = packet?.freeAcceleration();
            Utils.ErrorIfNull(packet, orientation, acceleration);

                Dictionary<SensorPacketField, double> data = [];
                data.Add(SensorPacketField.Roll, orientation.roll());
                data.Add(SensorPacketField.Pitch, orientation.pitch());
                data.Add(SensorPacketField.Yaw, orientation.yaw());

                data.Add(SensorPacketField.XAcceleration, acceleration.value(0));
                data.Add(SensorPacketField.YAcceleration, acceleration.value(1));
                data.Add(SensorPacketField.ZAcceleration, acceleration.value(2));

            return new SensorDataPacket
            {
                SensorID = packet.deviceId()?.toInt().ToString("X") ?? string.Empty,
                SampleTime = XSensSensorUtils.DateTimeFromSensorTime(packet.estimatedTimeOfSampling().toTimeInfo()),
                ArrivalTime = XSensSensorUtils.DateTimeFromSensorTime(packet.timeOfArrival().toTimeInfo()),
                Data = data
            };
        }
            catch (Exception ex)
            {
                CrashLog.Error("XSensSensorUtils.TransmutePacket", ex);
                throw;
            }
        }

        private static DateTime DateTimeFromSensorTime(XsTimeInfo timeinfo)
        {
            try
            {
            if (timeinfo.m_year < 1 || timeinfo.m_month < 1 || timeinfo.m_month > 12 || timeinfo.m_day < 1 || timeinfo.m_day > 31)
                return DateTime.UtcNow;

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
            return time.AddTicks(ticks);
        }
            catch (Exception ex)
            {
                CrashLog.Error("XSensSensorUtils.DateTimeFromSensorTime", ex);
                return DateTime.UtcNow;
            }
        }
    }
}
