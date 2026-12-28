using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using UniversalTrackIR.Models;
using UniversalTrackIR.Output;
using UniversalTrackIR.Services;

namespace UniversalTrackIR.Tracking;

/// <summary>What the UI shows, copied out of the tracking thread.</summary>
public sealed class EngineSnapshot
{
    public PoseOutput Pose { get; init; }
    public string TrackerStatus { get; init; } = string.Empty;
    public string GameStatus { get; init; } = string.Empty;
    public string MouseStatus { get; init; } = string.Empty;
    public string VJoyStatus { get; init; } = string.Empty;
    public bool TrackerConnected { get; init; }
    public bool Paused { get; init; }
    public double Rate { get; init; }

    /// <summary>True when the pose comes from Game Hub's OpenTrack feed, which has no gaze.</summary>
    public bool HeadOnly { get; init; }

    /// <summary>Head samples per second actually coming from the Tobii. 0 when none.</summary>
    public double SampleRate { get; init; }
}

/// <summary>
/// The tracking loop. Runs on its own thread at about 250 Hz: reads the Tobii, shapes the pose,
/// and writes every enabled output. Settings objects are read live, so slider moves apply on the next frame.
/// </summary>
public sealed class TrackingEngine : IDisposable
{
    private readonly TobiiTracker _tobii = new();

    // Tracker 6: its own Stream Engine instance, loaded from Tobii Game Hub's newer DLL. A separate object so the
    // Eye Tracker 5's bundled DLL and this one never mix.
    private readonly TobiiTracker _tobii6 = new()
    {
        MissingDllMessage = "Tobii Game Hub's tobii_stream_engine.dll wasn't found. Is Tobii Game Hub 5 or later installed?",
    };

    // Tracker 6 fallback: Game Hub's OpenTrack feed (head only). Game Hub only sends it when OpenTrack is installed.
    private readonly GameHubFeed _gameHub = new();
    private readonly PoseProcessor _processor = new();
    private readonly FreeTrackOutput _freeTrack = new();
    private readonly MouseOutput _mouse = new();
    private readonly VJoyOutput _vjoy = new();

    private Thread? _thread;
    private volatile bool _stop;
    private volatile bool _paused;
    private volatile bool _eyesOn = true;
    private volatile int _recenter;

    private volatile TrackingProfile _profile;
    private volatile OutputSettings _outputs;
    private volatile TrackerSettings _tracker;
    private volatile EngineSnapshot _snapshot = new();

    public TrackingEngine(TrackingProfile profile, OutputSettings outputs, TrackerSettings tracker)
    {
        _profile = profile;
        _outputs = outputs;
        _tracker = tracker;
    }

    public TrackingProfile Profile
    {
        get => _profile;
        set => _profile = value;
    }

    public OutputSettings Outputs
    {
        get => _outputs;
        set => _outputs = value;
    }

    public TrackerSettings Tracker
    {
        get => _tracker;
        set => _tracker = value;
    }

    public bool IsRunning => _thread != null;

    public bool Paused
    {
        get => _paused;
        set => _paused = value;
    }

    public bool EyesOn
    {
        get => _eyesOn;
        set => _eyesOn = value;
    }

    public EngineSnapshot Snapshot => _snapshot;

    public void Recenter() => Interlocked.Exchange(ref _recenter, 1);

    public void Start()
    {
        if (_thread != null) return;
        _stop = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "Tracking", Priority = ThreadPriority.AboveNormal };
        _thread.Start();
    }

    public void Stop()
    {
        if (_thread == null) return;
        _stop = true;
        _thread.Join(2000);
        _thread = null;
        _snapshot = new EngineSnapshot
        {
            TrackerStatus = "Tracking off",
            GameStatus = "TrackIR / FreeTrack: off",
            MouseStatus = "Mouse: off",
            VJoyStatus = "vJoy: off",
        };
    }

    private void Run()
    {
        timeBeginPeriod(1);
        try
        {
            Loop();
        }
        catch (Exception ex)
        {
            _snapshot = new EngineSnapshot { TrackerStatus = $"Tracking stopped: {ex.Message}" };
        }
        finally
        {
            _freeTrack.Close();
            _vjoy.Close();
            _mouse.Reset();
            _tobii.Dispose();
            _tobii6.Dispose();
            _gameHub.Dispose();
            timeEndPeriod(1);
        }
    }

    private void Loop()
    {
        var clock = Stopwatch.StartNew();
        double last = clock.Elapsed.TotalSeconds;
        double nextConnect = 0;
        double nextSnapshot = 0;
        int frames = 0;
        double rateStart = last;
        double rate = 0;
        bool wasConnected = false;
        var lastMount = _tracker.ActiveMount;
        double sampleRate = 0;

        while (!_stop)
        {
            double now = clock.Elapsed.TotalSeconds;
            double dt = Math.Clamp(now - last, 0.0005, 0.1);
            last = now;

            var profile = _profile;
            var outputs = _outputs;
            var tracker = _tracker;
            var device = DeviceTuning.For(tracker.Model);

            // Eye Tracker 5: Stream Engine (bundled). Tracker 6: Stream Engine from Tobii Game Hub, and Game Hub's
            // OpenTrack feed as a fallback while that doesn't connect.
            bool isTracker6 = tracker.Model == Models.TrackerModel.Tracker6;
            TobiiTracker? se = null; // the Stream Engine connection in use, if any
            bool useFeed = false;
            bool connected;
            string status;
            if (isTracker6)
            {
                if (_tobii.IsConnected) _tobii.Dispose();
                if (!_tobii6.IsConnected && now >= nextConnect)
                {
                    _tobii6.Connect(NativeFiles.GameHubStreamEngineCandidates(), device.Software);
                    if (!_tobii6.IsConnected && !_gameHub.IsOpen) _gameHub.Open(tracker.GameHubPort);
                    nextConnect = now + 3;
                }

                if (_tobii6.IsConnected && _tobii6.Poll())
                {
                    se = _tobii6;
                    if (_gameHub.IsOpen) _gameHub.Close();
                    connected = true;
                    status = _tobii6.Status;
                }
                else
                {
                    _gameHub.Poll();
                    useFeed = _gameHub.IsReceiving;
                    connected = useFeed;
                    status = useFeed ? _gameHub.Status : _tobii6.Status;
                }
            }
            else
            {
                if (_tobii6.IsConnected) _tobii6.Dispose();
                if (_gameHub.IsOpen) _gameHub.Close();
                if (!_tobii.IsConnected && now >= nextConnect)
                {
                    _tobii.Connect(NativeFiles.StreamEngineCandidates(), device.Software);
                    nextConnect = now + 3;
                }
                connected = _tobii.IsConnected && _tobii.Poll();
                if (connected) se = _tobii;
                status = _tobii.Status;
            }
            if (connected && !wasConnected) _processor.RequestRecenter();
            wasConnected = connected;

            if (Interlocked.Exchange(ref _recenter, 0) == 1) _processor.RequestRecenter();

            // Moving the tracker (or switching models) flips the axes, so the old center means nothing any more.
            if (tracker.ActiveMount != lastMount)
            {
                lastMount = tracker.ActiveMount;
                _processor.RequestRecenter();
            }

            var head = se != null ? se.Head : useFeed ? _gameHub.Head : default;
            var gaze = se != null ? se.Gaze : default;
            MountCorrection.Apply(ref head, ref gaze, tracker);
            var pose = _processor.Process(head, gaze, profile, device, _paused, _eyesOn, dt);

            // Outputs
            if (outputs.GameProtocolEnabled)
            {
                if (!_freeTrack.IsOpen) _freeTrack.Open(NativeFiles.ClientFolder, outputs.RunTrackIrStandIn, NativeFiles.StandInPath);
                _freeTrack.Write(pose);
            }
            else if (_freeTrack.IsOpen)
            {
                _freeTrack.Close();
            }

            if (outputs.MouseEnabled) _mouse.Update(pose, outputs);
            else _mouse.Reset();

            if (outputs.VJoyEnabled)
            {
                if (_vjoy.Open(outputs.VJoyDevice)) _vjoy.Write(pose, profile);
            }
            else if (_vjoy.IsActive || _vjoy.Status != "vJoy: off")
            {
                _vjoy.Close();
            }

            frames++;
            if (now - rateStart >= 1)
            {
                rate = frames / (now - rateStart);
                sampleRate = (_tobii.TakeHeadSampleCount() + _tobii6.TakeHeadSampleCount() + _gameHub.TakeSampleCount()) / (now - rateStart);
                frames = 0;
                rateStart = now;
            }

            if (now >= nextSnapshot)
            {
                nextSnapshot = now + 1.0 / 60;
                string game = _freeTrack.IsOpen
                    ? string.IsNullOrEmpty(_freeTrack.GameName) ? _freeTrack.Status : $"Game connected: {_freeTrack.GameName}"
                    : _freeTrack.Status;
                _snapshot = new EngineSnapshot
                {
                    Pose = pose,
                    TrackerStatus = status,
                    HeadOnly = useFeed,
                    TrackerConnected = connected,
                    GameStatus = game,
                    MouseStatus = _mouse.Status,
                    VJoyStatus = _vjoy.Status,
                    Paused = _paused,
                    Rate = rate,
                    SampleRate = connected ? sampleRate : 0,
                };
            }

            // ~250 Hz, at least twice the Tracker 6's 120 Hz, so no sample waits long. The Tobii delivers at its own
            // rate; we keep outputs fresh and smooth in between.
            Thread.Sleep(4);
        }
    }

    public void Dispose() => Stop();

    [DllImport("winmm.dll")]
    private static extern uint timeBeginPeriod(uint period);

    [DllImport("winmm.dll")]
    private static extern uint timeEndPeriod(uint period);
}
