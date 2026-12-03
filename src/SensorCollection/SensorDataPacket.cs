namespace SeniorDesign.src.SensorCollection
{
    internal class SensorDataPacket
    {
        public string SensorID { get; set; } = string.Empty;
        public DateTime? SampleTime { get; set; }
        public DateTime? ArrivalTime { get; set; }
        // Only the fields this sensor actually sent are in here, so the UI can loop over
        // Data and build one plot per field without knowing the fields in advance.
        public Dictionary<SensorPacketField, double> Data { get; set; } = [];
    }

    // The fields a sensor packet can carry. Keys for SensorDataPacket.Data, so a typo is a
    // compile error instead of a silently missing value, and analysis code can ask for a
    // specific field (packet.Data[SensorPacketField.Roll]).
    //
    // The numbers are fixed on purpose: if a field is ever saved as a number (database, file),
    // renumbering would change what old data means. Add new fields with a new number at the
    // end; never reuse or reorder numbers.
    public enum SensorPacketField
    {
        XPosition = 0,
        YPosition = 1,
        ZPosition = 2,
        XVelocity = 3,
        YVelocity = 4,
        ZVelocity = 5,
        XAcceleration = 6,
        YAcceleration = 7,
        ZAcceleration = 8,
        Roll = 9,
        Pitch = 10,
        Yaw = 11,
    }
}
