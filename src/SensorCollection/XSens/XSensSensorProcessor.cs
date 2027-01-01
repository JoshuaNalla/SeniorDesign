using System.Collections.Concurrent;
using System.Threading.Channels;
using MovellaDotPcSdk;
using SeniorDesign.src.SensorCollection;
using SeniorDesign.src.SensorCollection.XSens;

namespace SeniorDesign.src.SensorProcessing.XSens
{
    internal partial class XSensSensorProcessor : XsDotCallback, ISensorProcessor
    {
        public static ISensorProcessor Instance { get; } = new XSensSensorProcessor();

        private readonly Lock Lock = new();
        private readonly Lock _sdkLock = new();
        private readonly SemaphoreSlim _stateGate = new(1, 1);
        private XsDotConnectionManager Manager { get; } = new();
        private List<XsDotDevice> ConnectedBluetoothSensors { get; } = [];
        private ConcurrentQueue<SensorDataPacket> Packets { get; } = new();
        private ConcurrentDictionary<string, byte> _seenAddresses = new();
        private ConcurrentQueue<(string Key, XsPortInfoArray PortHolder)> _deferredRetryPorts = new();
        private Channel<(string Key, XsPortInfoArray PortHolder)>? _pendingPorts;
        private CancellationTokenSource? _scanCts;
        private Task? _activeScanTask;
        private volatile SensorState _state = SensorState.Idle;
        private int _livePacketLogCount = 0;

        public SensorState State => _state;

        public int ConnectedCount
        {
            get
            {
                lock (Lock)
                {
                    return ConnectedBluetoothSensors.Count;
                }
            }
        }
        public event Action<string>? SensorConnected;

        #region [ constructor ]

        private XSensSensorProcessor()
        {
            try
            {
                CrashLog.Write("XSens.ctor", "Adding XsDotCallbackHandler");
                Manager.addXsDotCallbackHandler(this);
                CrashLog.Write("XSens.ctor", "Added XsDotCallbackHandler successfully");
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.ctor", ex);
                throw;
            }
        }

        #endregion

        #region [ interface methods ]

        public Task<bool> ConnectNearbySensorsAsync(TimeSpan? scanWindow = null, CancellationToken ct = default)
        {
            CrashLog.Write("XSens.Connect", $"ConnectNearbySensorsAsync called (state={_state})");
            var scanTask = RunScanAsync(scanWindow, ct);
            _activeScanTask = scanTask;
            return scanTask;
        }

        private async Task<bool> RunScanAsync(TimeSpan? scanWindow, CancellationToken ct)
        {
            CrashLog.Write("XSens.RunScan", "Waiting for _stateGate (enter)");
            await _stateGate.WaitAsync(ct);
            Channel<(string Key, XsPortInfoArray PortHolder)> channel;
            Task workerTask;
            CancellationTokenSource linkedCts;

            try
            {
                if (_state == SensorState.Streaming)
                {
                    CrashLog.Write("XSens.RunScan", "Rejected: already Streaming");
                    return false;
                }

                _state = SensorState.Scanning;
                _seenAddresses.Clear();

                while (_deferredRetryPorts.TryDequeue(out var stale))
                    stale.PortHolder.Dispose();

                lock (Lock)
                {
                    foreach (var existing in ConnectedBluetoothSensors)
                    {
                        try
                        {
                            var addr = existing.bluetoothAddress()?.toString();
                            if (!string.IsNullOrEmpty(addr))
                                _seenAddresses.TryAdd(addr, 0);
                        }
                        catch (Exception ex)
                        {
                            CrashLog.Error("XSens.RunScan.ExistingAddr", ex);
                        }
                    }
                }

                channel = Channel.CreateUnbounded<(string Key, XsPortInfoArray PortHolder)>(
                    new UnboundedChannelOptions { SingleReader = true });
                _pendingPorts = channel;

                _scanCts?.Dispose();
                _scanCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                linkedCts = _scanCts;

                workerTask = Task.Run(() => ConnectWorkerAsync(channel.Reader, ct), CancellationToken.None);

                // Call enableDeviceDetection() ONCE per scan; calling it again destroys already-connected devices.
                CrashLog.Write("XSens.RunScan", "Calling Manager.enableDeviceDetection()");
                lock (_sdkLock)
                {
                    bool enabled = Manager.enableDeviceDetection();
                    CrashLog.Write("XSens.RunScan", $"Manager.enableDeviceDetection() returned {enabled}");
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.RunScan.Setup", ex);
                _state = HasConnectedSensors() ? SensorState.Ready : SensorState.Idle;
                _stateGate.Release();
                throw;
            }

            _stateGate.Release();

            try
            {
                var window = scanWindow ?? TimeSpan.FromMilliseconds(ISensorProcessor.CONNECTION_TIME);
                CrashLog.Write("XSens.RunScan", $"Waiting scan window {window.TotalMilliseconds}ms");
                await Task.Delay(window, linkedCts.Token);
                CrashLog.Write("XSens.RunScan", "Scan window elapsed");
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                CrashLog.Write("XSens.RunScan", "Scan window stopped early");
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.RunScan.Delay", ex);
            }

            CrashLog.Write("XSens.RunScan", "Waiting for _stateGate (cleanup)");
            await _stateGate.WaitAsync(CancellationToken.None);
            try
            {
                CrashLog.Write("XSens.RunScan", "Calling Manager.disableDeviceDetection()");
                lock (_sdkLock)
                {
                    Manager.disableDeviceDetection();
                }
                CrashLog.Write("XSens.RunScan", "Manager.disableDeviceDetection() returned");

                channel.Writer.TryComplete();

                try
                {
                    CrashLog.Write("XSens.RunScan", "Awaiting ConnectWorkerAsync drain");
                    await workerTask;
                    CrashLog.Write("XSens.RunScan", "ConnectWorkerAsync drained cleanly");
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    CrashLog.Write("XSens.RunScan", "ConnectWorkerAsync canceled");
                }
                catch (Exception ex)
                {
                    CrashLog.Error("XSens.RunScan.WorkerAwait", ex);
                }

                // Retry any sensors whose openPort failed while device detection was still active.
                while (_deferredRetryPorts.TryDequeue(out var retry))
                {
                    using (retry.PortHolder)
                    {
                        if (ct.IsCancellationRequested) break;
                        await TryOpenAndRegisterAsync(retry.Key, retry.PortHolder.at(0), ct);
                    }
                }

                List<XsDotDevice> snapshot;
                lock (Lock)
                {
                    snapshot = [.. ConnectedBluetoothSensors];
                }

                CrashLog.Write("XSens.RunScan", $"Connected sensor count: {snapshot.Count}");

                if (snapshot.Count > 0)
                {
                    if (snapshot.Count > 1)
                    {
                        try
                        {
                            var root = snapshot[0];
                            var rootMac = root.bluetoothAddress();
                            CrashLog.Write("XSens.RunScan", $"Calling Manager.startSync({rootMac?.toString()})");
                            lock (_sdkLock)
                            {
                                bool synced = Manager.startSync(rootMac);
                                CrashLog.Write("XSens.RunScan", $"Manager.startSync returned {synced}");
                            }
                        }
                        catch (Exception ex)
                        {
                            CrashLog.Error("XSens.RunScan.StartSync", ex);
                        }
                    }

                    _state = SensorState.Ready;
                    return true;
                }

                _state = SensorState.Idle;
                return false;
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.RunScan.Cleanup", ex);
                throw;
            }
            finally
            {
                _pendingPorts = null;
                _activeScanTask = null;
                _stateGate.Release();
            }
        }

        private async Task ConnectWorkerAsync(ChannelReader<(string Key, XsPortInfoArray PortHolder)> reader, CancellationToken ct)
        {
            CrashLog.Write("XSens.Worker", "ConnectWorkerAsync started");
            try
            {
                await foreach (var (key, portHolder) in reader.ReadAllAsync(ct))
                {
                    CrashLog.Write("XSens.Worker", $"Dequeued sensor {key}");
                    bool keepForDeferredRetry = false;
                    try
                    {
                        if (_state != SensorState.Scanning || ct.IsCancellationRequested)
                        {
                            CrashLog.Write("XSens.Worker", $"Stopping worker: state={_state}, canceled={ct.IsCancellationRequested}");
                            break;
                        }

                        var port = portHolder.at(0);
                        bool connected = await TryOpenAndRegisterAsync(key, port, ct);
                        if (!connected)
                        {
                            // Keep the owned port copy to retry once disableDeviceDetection() finishes.
                            CrashLog.Write("XSens.Worker", $"Deferring {key} for retry after device detection stops");
                            _deferredRetryPorts.Enqueue((key, portHolder));
                            keepForDeferredRetry = true;
                        }
                    }
                    catch (Exception ex)
                    {
                        CrashLog.Error($"XSens.Worker.Item({key})", ex);
                    }
                    finally
                    {
                        if (!keepForDeferredRetry)
                            portHolder.Dispose();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                CrashLog.Write("XSens.Worker", "ConnectWorkerAsync canceled");
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.Worker.Loop", ex);
                throw;
            }

            CrashLog.Write("XSens.Worker", "ConnectWorkerAsync exited");
        }

        private async Task<bool> TryOpenAndRegisterAsync(string key, XsPortInfo port, CancellationToken ct)
        {
            bool isConnected = false;
            for (int attempt = 0; attempt < ISensorProcessor.CONNECTION_ATTEMPTS; attempt++)
            {
                if (_state != SensorState.Scanning || ct.IsCancellationRequested)
                    break;

                CrashLog.Write("XSens.Worker", $"Calling Manager.openPort({key}) attempt {attempt + 1}");
                lock (_sdkLock)
                {
                    isConnected = Manager.openPort(port);
                }
                CrashLog.Write("XSens.Worker", $"Manager.openPort({key}) attempt {attempt + 1} returned {isConnected}");

                if (isConnected) break;

                try
                {
                    string? errText;
                    lock (_sdkLock)
                    {
                        errText = Manager.lastResultText()?.toString();
                    }
                    CrashLog.Write("XSens.Worker", $"openPort lastResultText: {errText}");
                }
                catch (Exception ex)
                {
                    CrashLog.Error("XSens.Worker.lastResultText", ex);
                }

                await Task.Delay(200, ct);
            }

            if (!isConnected)
                return false;

            XsDotDevice? device;
            CrashLog.Write("XSens.Worker", $"Calling Manager.device for {key}");
            lock (_sdkLock)
            {
                device = Manager.device(port.deviceId());
            }
            CrashLog.Write("XSens.Worker", $"Manager.device for {key} returned {(device == null ? "null" : "device")}");

            if (device == null)
                return false;

            bool added = false;
            var newId = device.deviceId().toInt();
            lock (Lock)
            {
                if (_state == SensorState.Scanning &&
                    !ConnectedBluetoothSensors.Any(d => d.deviceId().toInt() == newId))
                {
                    ConnectedBluetoothSensors.Add(device);
                    added = true;
                }
            }

            if (added)
            {
                CrashLog.Write("XSens.Worker", $"Invoking SensorConnected({key})");
                try
                {
                    SensorConnected?.Invoke(key);
                }
                catch (Exception ex)
                {
                    CrashLog.Error("XSens.Worker.SensorConnectedEvent", ex);
                }
            }

            return true;
        }

        private static string GetPortKey(XsPortInfo portInfo)
        {
            try
            {
                string? key = portInfo.bluetoothAddress()?.toString();
                if (!string.IsNullOrEmpty(key)) return key;

                key = portInfo.portName()?.toString();
                if (!string.IsNullOrEmpty(key)) return key;

                return portInfo.deviceId()?.toInt().ToString("X") ?? string.Empty;
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.GetPortKey", ex);
                return string.Empty;
            }
        }

        public async Task<bool> BeginDataLivestreamAsync()
        {
            CrashLog.Write("XSens.BeginStream", $"BeginDataLivestreamAsync called (state={_state})");
            try
            {
                var activeScan = _activeScanTask;
                if (activeScan != null)
                {
                    CrashLog.Write("XSens.BeginStream", "Stopping active scan before streaming");
                    _scanCts?.Cancel();
                    await activeScan;
                }

                await _stateGate.WaitAsync();
                try
                {
                    List<XsDotDevice> snapshot;
                    lock (Lock)
                    {
                        snapshot = [.. ConnectedBluetoothSensors];
                    }

                    CrashLog.Write("XSens.BeginStream", $"Starting measurement on {snapshot.Count} device(s)");
                    if (snapshot.Count == 0)
                        return false;

                    bool result = true;
                    foreach (var device in snapshot)
                    {
                        CrashLog.Write("XSens.BeginStream", "Calling device.startMeasurement(CompleteEuler)");
                        bool started = device.startMeasurement(XsPayloadMode.CompleteEuler);
                        CrashLog.Write("XSens.BeginStream", $"device.startMeasurement returned {started}");
                        result = result && started;
                    }

                    if (result)
                        _state = SensorState.Streaming;

                    return result;
                }
                finally
                {
                    _stateGate.Release();
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.BeginStream", ex);
                throw;
            }
        }

        public async Task<bool> EndDataLivestreamAsync()
        {
            CrashLog.Write("XSens.EndStream", "EndDataLivestreamAsync called");
            await _stateGate.WaitAsync();
            try
            {
                List<XsDotDevice> snapshot;
                lock (Lock)
                {
                    snapshot = [.. ConnectedBluetoothSensors];
                }

                bool result = true;
                foreach (var device in snapshot)
                {
                    result = result && device.stopMeasurement();
                }

                _state = snapshot.Count > 0 ? SensorState.Ready : SensorState.Idle;
                return result;
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.EndStream", ex);
                throw;
            }
            finally
            {
                _stateGate.Release();
            }
        }

        public async Task<bool> CalibrateAsync()
        {
            CrashLog.Write("XSens.Calibrate", $"CalibrateAsync called (state={_state})");
            await _stateGate.WaitAsync();
            try
            {
                // The heading reset only takes effect while measuring.
                if (_state != SensorState.Streaming)
                    return false;

                List<XsDotDevice> snapshot;
                lock (Lock)
                {
                    snapshot = [.. ConnectedBluetoothSensors];
                }

                if (snapshot.Count == 0)
                    return false;

                bool result = true;
                foreach (var device in snapshot)
                {
                    bool reset;
                    lock (_sdkLock)
                    {
                        reset = device.resetOrientation(XsResetMethod.XRM_Heading);
                    }
                    CrashLog.Write("XSens.Calibrate", $"device.resetOrientation(Heading) returned {reset}");
                    result = result && reset;
                }

                return result;
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.Calibrate", ex);
                throw;
            }
            finally
            {
                _stateGate.Release();
            }
        }

        public async Task<bool> DisconnectSensorsAsync()
        {
            CrashLog.Write("XSens.Disconnect", "DisconnectSensorsAsync called");
            try
            {
                var activeScan = _activeScanTask;
                if (activeScan != null)
                {
                    _scanCts?.Cancel();
                    await activeScan;
                }

                await _stateGate.WaitAsync();
                try
                {
                    List<XsDotDevice> snapshot;
                    lock (Lock)
                    {
                        snapshot = [.. ConnectedBluetoothSensors];
                        ConnectedBluetoothSensors.Clear();
                    }

                    lock (_sdkLock)
                    {
                        Manager.stopSync();
                    }

                    bool result = true;
                    foreach (var device in snapshot)
                    {
                        result = result && device.powerOff();
                    }

                    _seenAddresses.Clear();
                    _state = SensorState.Idle;
                    return result;
                }
                finally
                {
                    _stateGate.Release();
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.Disconnect", ex);
                throw;
            }
        }

        public SensorDataPacket? GetNextPacket()
        {
            return Packets.TryDequeue(out var packet) ? packet : null;
        }

        private bool HasConnectedSensors()
        {
            lock (Lock)
            {
                return ConnectedBluetoothSensors.Count > 0;
            }
        }

        #endregion

        #region [ button ]

        protected override void onButtonClicked(XsDotDevice dev, uint timestamp)
        {
            try
            {
                Utils.ErrorIfNull(dev, timestamp);
                CrashLog.Write("XSens.onButtonClicked", $"timestamp={timestamp}");
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.onButtonClicked", ex);
            }
        }

        #endregion

        #region [ device state ]

        protected override void onDeviceStateChanged(XsDotDevice dev, XsDeviceState newState, XsDeviceState oldState)
        {
            try
            {
                Utils.ErrorIfNull(dev, newState, oldState);
                ulong devId = dev.deviceId().toInt();
                CrashLog.Write("XSens.onDeviceStateChanged", $"dev={devId:X} {oldState} -> {newState}");
                if (newState == XsDeviceState.XDS_Destructing)
                {
                    lock (Lock)
                    {
                        int removed = ConnectedBluetoothSensors.RemoveAll(d => d.deviceId().toInt() == devId);
                        CrashLog.Write("XSens.onDeviceStateChanged", $"Removed {removed} destructing device(s) ({devId:X})");
                    }
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.onDeviceStateChanged", ex);
            }
        }

        protected override void onError(XsResultValue result, XsString error)
        {
            try
            {
                CrashLog.Write("XSens.onError", $"SDK Error ({result}): {error?.toString()}");
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.onError", ex);
            }
        }

        #endregion

        #region [ packets ]

        protected override void onLiveDataAvailable(XsDotDevice device, XsDataPacket packet)
        {
            try
            {
                Utils.ErrorIfNull(device, packet);
                int count = Interlocked.Increment(ref _livePacketLogCount);
                if (count <= 5)
                    CrashLog.Write("XSens.onLiveDataAvailable", $"Packet #{count} received");

                var transmuted = XSensSensorUtils.TransmutePacket(packet);
                Packets.Enqueue(transmuted);

                if (count <= 5)
                    CrashLog.Write("XSens.onLiveDataAvailable", $"Packet #{count} enqueued: SensorID={transmuted.SensorID}, Roll={transmuted.Data.GetValueOrDefault(SensorPacketField.Roll):F2}");
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.onLiveDataAvailable", ex);
            }
        }

        #endregion

        #region [ advertisement ]

        protected override void onAdvertisementFound(XsPortInfo portInfo)
        {
            try
            {
                Utils.ErrorIfNull(portInfo);
                bool isBt = portInfo.isBluetooth();
                if (_state != SensorState.Scanning || !isBt)
                    return;

                string key = GetPortKey(portInfo);
                if (string.IsNullOrEmpty(key))
                    return;

                if (_seenAddresses.TryAdd(key, 0))
                {
                    CrashLog.Write("XSens.onAdvertisementFound", $"New advertisement {key}; copying into XsPortInfoArray");
                    var portHolder = new XsPortInfoArray();
                    portHolder.push_back(portInfo);

                    if (_pendingPorts == null || !_pendingPorts.Writer.TryWrite((key, portHolder)))
                    {
                        CrashLog.Write("XSens.onAdvertisementFound", $"Failed to write {key} to channel");
                        portHolder.Dispose();
                        _seenAddresses.TryRemove(key, out _);
                    }
                    else
                    {
                        CrashLog.Write("XSens.onAdvertisementFound", $"Queued {key} into channel");
                    }
                }
            }
            catch (Exception ex)
            {
                CrashLog.Error("XSens.onAdvertisementFound", ex);
            }
        }

        #endregion
    }
}
