using System;
using System.Net;
using System.Net.Sockets;

namespace UniversalTrackIR.Tracking;

/// <summary>
/// Head pose from Tobii Game Hub's OpenTrack feed, for the Tobii Tracker 6.
///
/// The Tracker 6 doesn't run on the Tobii Experience platform that Stream Engine talks to, so Stream Engine finds
/// no device (opentrack's own Tobii input fails on it too, opentrack issue #2272). Tobii Game Hub 5 or later instead
/// sends the head pose to OpenTrack's "UDP over network" input on 127.0.0.1:4242. This listens there in OpenTrack's
/// place.
///
/// Packet: 48 bytes, six little-endian doubles: X, Y, Z in centimetres, then yaw, pitch, roll in degrees, in
/// OpenTrack's conventions (yaw + right, pitch + up), which are this app's too. Gaze isn't in the feed.
///
/// Not thread safe: call <see cref="Open"/>, <see cref="Poll"/> and <see cref="Dispose"/> from one thread.
/// </summary>
public sealed class GameHubFeed : IDisposable
{
    public const int DefaultPort = 4242;

    /// <summary>No packet for this long and the head counts as lost (blink, looked away, Game Hub stopped).</summary>
    private const double StaleSeconds = 0.3;

    /// <summary>No packet for this long and the status says the feed stopped.</summary>
    private const double SilentSeconds = 2.0;

    private UdpClient? _udp;
    private int _port;
    private readonly byte[] _buffer = new byte[64];
    private EndPoint _from = new IPEndPoint(IPAddress.Any, 0);
    private long _lastPacketTicks;
    private int _samples;
    private HeadSample _head;

    public bool IsOpen => _udp != null;

    /// <summary>True while packets keep arriving.</summary>
    public bool IsReceiving => _lastPacketTicks != 0 && Seconds(Environment.TickCount64 - _lastPacketTicks) < SilentSeconds;

    public string Status { get; private set; } = "Tobii Game Hub: not started";

    public HeadSample Head => _head;

    /// <summary>Starts listening. Returns false with <see cref="Status"/> explaining why when it can't. Safe to call again.</summary>
    public bool Open(int port)
    {
        if (_udp != null && _port == port) return true;
        Close();

        try
        {
            // Loopback only: Game Hub sends from this PC, and it keeps Windows Firewall from asking.
            var udp = new UdpClient(AddressFamily.InterNetwork);
            udp.Client.ExclusiveAddressUse = true;
            udp.Client.Bind(new IPEndPoint(IPAddress.Loopback, port));
            udp.Client.Blocking = false;
            _udp = udp;
            _port = port;
            Status = $"Waiting for Tobii Game Hub on port {port}. Turn on its OpenTrack output and close OpenTrack.";
            return true;
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse || ex.SocketErrorCode == SocketError.AccessDenied)
        {
            Status = $"Port {port} is taken, probably by OpenTrack. Close it so Tobii Game Hub's feed comes here.";
            return false;
        }
        catch (Exception ex)
        {
            Status = $"Tobii Game Hub: couldn't listen on port {port} ({ex.Message}).";
            return false;
        }
    }

    /// <summary>Reads every packet waiting. Call often (every few ms).</summary>
    public void Poll()
    {
        if (_udp == null) return;

        try
        {
            while (_udp.Client.Available > 0)
            {
                int n = _udp.Client.ReceiveFrom(_buffer, ref _from);
                if (n >= 48) Accept(_buffer);
            }
        }
        catch (SocketException)
        {
            // Windows reports ICMP "port unreachable" for an earlier send as an error on the next receive. Harmless.
        }

        long now = Environment.TickCount64;
        if (_lastPacketTicks != 0 && Seconds(now - _lastPacketTicks) > StaleSeconds) _head.RotationValid = _head.PositionValid = false;

        if (_lastPacketTicks == 0) return;
        Status = IsReceiving
            ? "Tobii Game Hub connected (head only)"
            : $"Tobii Game Hub stopped sending. Is it running with the OpenTrack output on?";
    }

    private void Accept(byte[] p)
    {
        double x = BitConverter.ToDouble(p, 0);
        double y = BitConverter.ToDouble(p, 8);
        double z = BitConverter.ToDouble(p, 16);
        double yaw = BitConverter.ToDouble(p, 24);
        double pitch = BitConverter.ToDouble(p, 32);
        double roll = BitConverter.ToDouble(p, 40);

        if (!double.IsFinite(x + y + z + yaw + pitch + roll)) return;

        _head = new HeadSample
        {
            RotationValid = true,
            PositionValid = true,
            Yaw = yaw,
            Pitch = pitch,
            Roll = roll,
            X = x * 10, // cm to mm
            Y = y * 10,
            Z = z * 10,
            TimestampUs = Environment.TickCount64 * 1000,
        };
        _lastPacketTicks = Environment.TickCount64;
        _samples++;
    }

    /// <summary>Packets received since the last call.</summary>
    public int TakeSampleCount()
    {
        int n = _samples;
        _samples = 0;
        return n;
    }

    public void Close()
    {
        _udp?.Dispose();
        _udp = null;
        _head = default;
        _lastPacketTicks = 0;
        Status = "Tobii Game Hub: stopped";
    }

    public void Dispose() => Close();

    private static double Seconds(long ms) => ms / 1000.0;
}
