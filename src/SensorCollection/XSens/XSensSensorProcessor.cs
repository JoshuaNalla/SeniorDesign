using MovellaDotPcSdk;
using SeniorDesign.src.SensorCollection;
using SeniorDesign.src.SensorCollection.XSens;
using System.Diagnostics;

namespace SeniorDesign.src.SensorProcessing.XSens
{
    internal partial class XSensSensorProcessor : XsDotCallback, ISensorProcessor
    {
        public static ISensorProcessor Instance { get; } = new XSensSensorProcessor();

        private readonly Lock Lock = new();
        private XsDotConnectionManager Manager { get; } = new();
        private List<XsDotDevice> ConnectedBluetoothSensors { get; } = [];
        private Queue<XsDataPacket> Packets { get; } = [];

        #region [ constructor ]

        private XSensSensorProcessor()
        {
            Manager.addXsDotCallbackHandler(this);
        }

        #endregion

        #region [ interface methods ]

        public async Task<bool> ConnectNearbySensorsAsync()
        {
            //Detect available sensors.
            Manager.enableDeviceDetection();
            Thread.Sleep(ISensorProcessor.CONNECTION_TIME);
            Manager.disableDeviceDetection();

            lock (Lock)
            {
                //Connect to all detected sensors.
                foreach (var sensor in DetectedBluetoothSensors)
                {
                    bool isConnected = false;
                    for (int attempt = 0; attempt < ISensorProcessor.CONNECTION_ATTEMPTS; attempt++)
                    {
                        isConnected = Manager.openPort(sensor);
                        if (isConnected) break;
                        Thread.Sleep(200);
                    }
                    if (!isConnected) continue;

                    var device = Manager.device(sensor.deviceId());
                    if (device == null) continue;

                    ConnectedBluetoothSensors.Add(device);
                }

                //Synchronize all sensors.
                var root = ConnectedBluetoothSensors.FirstOrDefault();
                foreach (var device in ConnectedBluetoothSensors.Skip(1))
                {
                    device.startSync(root!.bluetoothAddress());
                }

                return ConnectedBluetoothSensors.Any();
            }
        }

        public async Task<bool> BeginDataLivestreamAsync()
        {
            lock (Lock)
            {
                bool result = true;
                foreach (var device in ConnectedBluetoothSensors)
                {
                    result = result && device.startMeasurement(XsPayloadMode.HighFidelity);
                }
                return result;
            }
        }

        public async Task<bool> EndDataLivestreamAsync()
        {
            lock (Lock)
            {
                bool result = true;
                foreach (XsDotDevice device in ConnectedBluetoothSensors)
                {
                    result = result && device.stopMeasurement();
                }
                return result;
            }
        }

        public async Task<bool> DisconnectSensorsAsync()
        {
            lock (Lock)
            {
                //This not sure if there is actual disconnection logic but I couldn't find it so this works for now
                bool result = true;
                foreach (XsDotDevice device in ConnectedBluetoothSensors)
                {
                    result = result && device.powerOff();
                }
                ConnectedBluetoothSensors.Clear();
                return result;
            }
        }

        public SensorDataPacket? GetNextPacket()
        {
            lock (Lock)
            {
                try
                {
                    return XSensSensorUtils.TransmutePacket(Packets.Dequeue());
                }
                catch (InvalidOperationException e)
                {
                    return null;
                }
            }
        }

        #endregion

        #region [ button ]

        /// <summary>
        /// Callback event for when a sensor button is clicked.
        /// </summary>
        /// <param name="dev"></param>
        /// <param name="timestamp"></param>
        protected override void onButtonClicked(XsDotDevice dev, uint timestamp)
        {
            lock (Lock)
            {
                Utils.ErrorIfNull(dev, timestamp);
            }
        }

        #endregion

        #region [ device state ]

        protected override void onDeviceStateChanged(XsDotDevice dev, XsDeviceState newState, XsDeviceState oldState)
        {
            lock (Lock)
            {
                Utils.ErrorIfNull(dev, newState, oldState);
                if (newState == XsDeviceState.XDS_Destructing)
                    ConnectedBluetoothSensors.Remove(dev);
            }
        }

        #endregion

        #region [ packets ]

        /// <summary>
        /// Callback event for when new live data is available from a sensor.
        /// </summary>
        /// <param name="device"></param>
        /// <param name="packet"></param>
        protected override void onLiveDataAvailable(XsDotDevice device, XsDataPacket packet)
        {
            lock (Lock)
            {
                Utils.ErrorIfNull(device, packet);
                Packets.Enqueue(packet);
            }
        }

        #endregion

        #region [ advertisement ]

        private List<XsPortInfo> DetectedBluetoothSensors { get; } = [];

        protected override void onAdvertisementFound(XsPortInfo portInfo)
        {
            lock (Lock)
            {
                Utils.ErrorIfNull(portInfo);
                if (portInfo.isBluetooth())
                    DetectedBluetoothSensors.Add(portInfo);
            }
        }

        #endregion
    }
}
