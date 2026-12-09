namespace SeniorDesign.src.VideoCollection.Livestream.Ble;

/// <summary>
/// The GoPro BLE characteristics this app writes to. Each one has a matching notify
/// characteristic that carries the camera's responses.
/// </summary>
public enum GoProChannel
{
    Command,            // GP-0072, responses on GP-0073
    Settings,           // GP-0074, responses on GP-0075
    Query,              // GP-0076, responses on GP-0077
    NetworkManagement,  // GP-0091, responses on GP-0092
}

/// <summary>
/// UUIDs and message IDs from the Open GoPro BLE spec. Checked against the official Python SDK
/// (open_gopro/models/constants) and the .proto files in Protos/OpenGoPro.
/// </summary>
public static class GoProBleIds
{
    /// <summary>The Control and Query service. GoPro cameras advertise this 16-bit UUID (0xFEA6).</summary>
    public static readonly Guid ControlAndQueryService = Guid.Parse("0000fea6-0000-1000-8000-00805f9b34fb");
    public static readonly Guid CameraManagementService = GoProUuid("0090");

    public static Guid GoProUuid(string shortId) => Guid.Parse($"b5f9{shortId}-aa8d-11e3-9046-0002a5d5c51b");

    public static Guid WriteCharacteristic(GoProChannel channel) => channel switch
    {
        GoProChannel.Command => GoProUuid("0072"),
        GoProChannel.Settings => GoProUuid("0074"),
        GoProChannel.Query => GoProUuid("0076"),
        GoProChannel.NetworkManagement => GoProUuid("0091"),
        _ => throw new ArgumentOutOfRangeException(nameof(channel)),
    };

    public static Guid ResponseCharacteristic(GoProChannel channel) => channel switch
    {
        GoProChannel.Command => GoProUuid("0073"),
        GoProChannel.Settings => GoProUuid("0075"),
        GoProChannel.Query => GoProUuid("0077"),
        GoProChannel.NetworkManagement => GoProUuid("0092"),
        _ => throw new ArgumentOutOfRangeException(nameof(channel)),
    };

    public static Guid ServiceFor(GoProChannel channel) =>
        channel == GoProChannel.NetworkManagement ? CameraManagementService : ControlAndQueryService;

    /// <summary>TLV command IDs, written to <see cref="GoProChannel.Command"/>.</summary>
    public static class CommandIds
    {
        public const byte SetShutter = 0x01;
    }

    /// <summary>Setting IDs, written to <see cref="GoProChannel.Settings"/>.</summary>
    public static class SettingIds
    {
        /// <summary>Setting 91 (LED). Writing 66 to it is the keep-alive the camera expects every few seconds.</summary>
        public const byte Led = 0x5B;
        public const byte KeepAliveValue = 0x42;
    }

    /// <summary>Feature IDs: the first byte of a protobuf message.</summary>
    public static class FeatureIds
    {
        public const byte NetworkManagement = 0x02;
        public const byte Command = 0xF1;
        public const byte Query = 0xF5;
    }

    /// <summary>Action IDs: the second byte of a protobuf message.</summary>
    public static class ActionIds
    {
        // Network management (feature 0x02)
        public const byte ScanWifiNetworks = 0x02;
        public const byte ScanWifiNetworksResponse = 0x82;
        public const byte GetApEntries = 0x03;
        public const byte GetApEntriesResponse = 0x83;
        public const byte RequestWifiConnect = 0x04;
        public const byte RequestWifiConnectResponse = 0x84;
        public const byte RequestWifiConnectNew = 0x05;
        public const byte RequestWifiConnectNewResponse = 0x85;
        public const byte NotifStartScan = 0x0B;
        public const byte NotifProvisioningState = 0x0C;

        // Command (feature 0xF1)
        public const byte SetLivestreamMode = 0x79;
        public const byte SetLivestreamModeResponse = 0xF9;

        // Query (feature 0xF5)
        public const byte GetLivestreamStatus = 0x74;
        public const byte GetLivestreamStatusResponse = 0xF4;
        public const byte LivestreamStatusNotification = 0xF5;
    }
}
