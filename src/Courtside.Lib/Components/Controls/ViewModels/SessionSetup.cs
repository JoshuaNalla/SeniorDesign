namespace SeniorDesign.Components.Controls.ViewModels;

/// <summary>
/// The steps of starting a session, in order. Each one is a dot on the progress bar. Connect comes first:
/// the sensors that connect decide how many there are to place.
/// </summary>
public enum SetupStep { Connect, Placement, Calibrate, Live }

/// <summary>Where a step is: not reached, in progress, finished, or failed.</summary>
public enum StepStatus { Off, Active, Done, Failed }

/// <summary>A spot on the body chart where a sensor can go. X and Y are in the chart's 200 x 400 SVG space.</summary>
public sealed record BodySpot(string Id, string Label, double X, double Y);

/// <summary>A sensor the user placed. <see cref="Number"/> is its order of placement (1-based), matching the sticker on the sensor.</summary>
public sealed record PlacedSensor(int Number, BodySpot Spot);

/// <summary>
/// State shared by the Observation page's setup panels: how many sensors connected, where they go, and which
/// step of starting the session we're on. The page owns one instance and passes it to each panel; every change
/// raises <see cref="Changed"/> so they all redraw.
/// </summary>
public sealed class SessionSetup
{
    public const int MaxSensors = 5;

    /// <summary>Front view, so the player's right side is on the viewer's left.</summary>
    public static readonly IReadOnlyList<BodySpot> Spots =
    [
        new("r-wrist",     "Right wrist",     41, 210),
        new("l-wrist",     "Left wrist",     159, 210),
        new("r-forearm",   "Right forearm",   46, 180),
        new("l-forearm",   "Left forearm",   154, 180),
        new("r-upper-arm", "Right upper arm", 59, 117),
        new("l-upper-arm", "Left upper arm", 141, 117),
        new("chest",       "Chest",          100, 112),
        new("pelvis",      "Pelvis",         100, 192),
        new("r-thigh",     "Right thigh",     86, 250),
        new("l-thigh",     "Left thigh",     114, 250),
    ];

    public static readonly SetupStep[] Steps = Enum.GetValues<SetupStep>();

    private readonly List<PlacedSensor> _placed = new();
    private readonly Dictionary<SetupStep, StepStatus> _status = Steps.ToDictionary(s => s, _ => StepStatus.Off);

    public event Action? Changed;

    /// <summary>False until Begin Session is pressed, and again after End Session or Cancel.</summary>
    public bool IsStarted { get; private set; }

    public SetupStep Step { get; private set; } = SetupStep.Connect;

    /// <summary>How many sensors connected (0 to <see cref="MaxSensors"/>). This is how many must be placed.</summary>
    public int SensorCount { get; private set; }

    public IReadOnlyList<PlacedSensor> Placed => _placed;

    public bool CanEditPlacement => IsStarted && Step == SetupStep.Placement;

    public bool PlacementComplete => SensorCount > 0 && _placed.Count == SensorCount;

    /// <summary>Calibrated and waiting for Start Recording: on the Live step, but not recording yet.</summary>
    public bool IsReadyToRecord => IsStarted && Step == SetupStep.Live && _status[SetupStep.Live] == StepStatus.Active;

    /// <summary>Recording: Start Recording was pressed on the Live step.</summary>
    public bool IsLive => IsStarted && Step == SetupStep.Live && _status[SetupStep.Live] == StepStatus.Done;

    public StepStatus StatusOf(SetupStep step) => _status[step];

    public bool IsPlaced(string spotId) => _placed.Any(p => p.Spot.Id == spotId);

    public PlacedSensor? SensorAt(string spotId) => _placed.FirstOrDefault(p => p.Spot.Id == spotId);

    /// <summary>The placed sensor with this sticker number, if any.</summary>
    public PlacedSensor? SensorNumbered(int number) => _placed.FirstOrDefault(p => p.Number == number);

    /// <summary>Starts setup at the Connect step. Placements from an earlier session are kept, as far as the new count allows.</summary>
    public void Begin()
    {
        IsStarted = true;
        ResetStatuses();
        GoTo(SetupStep.Connect);
    }

    /// <summary>
    /// Sets how many sensors are connected, while on the Connect step (clamped to 0 to <see cref="MaxSensors"/>).
    /// It may go up as a scan finds sensors. When Connect completes, placements beyond the count are dropped,
    /// most recent first.
    /// </summary>
    public void SetConnectedSensors(int count)
    {
        if (!IsStarted || Step != SetupStep.Connect) return;
        SensorCount = Math.Clamp(count, 0, MaxSensors);
        Notify();
    }

    /// <summary>Places a sensor on a spot, or removes the one already there. Ignored once all sensors are placed.</summary>
    public void ToggleSpot(string spotId)
    {
        if (!CanEditPlacement) return;

        var existing = _placed.FindIndex(p => p.Spot.Id == spotId);
        if (existing >= 0)
        {
            _placed.RemoveAt(existing);
            Renumber();
        }
        else if (_placed.Count < SensorCount && Spots.FirstOrDefault(s => s.Id == spotId) is { } spot)
        {
            _placed.Add(new PlacedSensor(_placed.Count + 1, spot));
        }
        Notify();
    }

    /// <summary>Marks the current step done and moves to the next one. Completing Live means recording has started.</summary>
    public void CompleteStep()
    {
        _status[Step] = StepStatus.Done;
        if (Step == SetupStep.Connect)
            while (_placed.Count > SensorCount) _placed.RemoveAt(_placed.Count - 1);
        if (Step == SetupStep.Live) { Notify(); return; }
        GoTo(Step + 1);
    }

    public void FailStep()
    {
        _status[Step] = StepStatus.Failed;
        Notify();
    }

    /// <summary>Goes back to Connect to scan for sensors again, undoing every step.</summary>
    public void BackToConnect()
    {
        ResetStatuses();
        GoTo(SetupStep.Connect);
    }

    /// <summary>Goes back from Calibrate (or later) to Placement, keeping the connection.</summary>
    public void BackToPlacement()
    {
        if (Step <= SetupStep.Placement) return;
        _status[SetupStep.Placement] = StepStatus.Off;
        _status[SetupStep.Calibrate] = StepStatus.Off;
        _status[SetupStep.Live] = StepStatus.Off;
        GoTo(SetupStep.Placement);
    }

    /// <summary>Goes back from waiting-to-record to Calibrate, to calibrate again.</summary>
    public void BackToCalibrate()
    {
        if (!IsReadyToRecord) return;
        _status[SetupStep.Live] = StepStatus.Off;
        _status[SetupStep.Calibrate] = StepStatus.Off;
        GoTo(SetupStep.Calibrate);
    }

    /// <summary>Ends the session (or cancels setup). Placements are kept for next time.</summary>
    public void End()
    {
        IsStarted = false;
        ResetStatuses();
        Step = SetupStep.Connect;
        Notify();
    }

    private void GoTo(SetupStep step)
    {
        Step = step;
        // Each dot pulses while its step is in progress. Live pulses until Start Recording is pressed.
        _status[step] = StepStatus.Active;
        Notify();
    }

    private void ResetStatuses()
    {
        foreach (var s in Steps) _status[s] = StepStatus.Off;
    }

    private void Renumber()
    {
        for (var i = 0; i < _placed.Count; i++) _placed[i] = _placed[i] with { Number = i + 1 };
    }

    private void Notify() => Changed?.Invoke();
}
