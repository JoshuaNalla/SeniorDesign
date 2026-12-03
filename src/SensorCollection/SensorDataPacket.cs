namespace SeniorDesign.src.SensorCollection
{
    internal class SensorDataPacket
    {
        public string SensorID { get; set; } = string.Empty;
        public DateTime? SampleTime { get; set; }
        public DateTime? ArrivalTime { get; set; }
        public Dictionary<string, double> Data { get; set; } = [];
    }

    //unused for now. The idea is to replace string key in the Data dictionary with
    //an enum key so that we can still iterate through fields, but we have a concrete
    //way to access specific bits of information for analysis.
    public enum SensorPacketField
    {
        XPosition,
        YPosition,
        ZPosition,
        XVelocity,
        YVelocity,
        ZVelocity,
        XAcceleration,
        YAcceleration,
        ZAcceleration,
        Roll,
        Pitch,
        Yaw
    }
}
