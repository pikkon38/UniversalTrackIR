using UniversalTrackIR.Models;

namespace UniversalTrackIR.Tracking;

/// <summary>
/// What differs between Tobii models, as far as this app cares: how often samples arrive and so how hard the
/// filters can work and how quickly a missing sample means tracking was really lost.
///
/// Eye Tracker 5: gaze at 33 Hz (camera at 133 Hz), per Tobii's spec sheet. Head pose comes at about the same rate.
/// Tracker 6: head pose and gaze both at 120 Hz, per Tobii's launch announcement (December 2026). This app gets its
/// head pose through Tobii Game Hub's OpenTrack feed, see <see cref="GameHubFeed"/>.
/// </summary>
public sealed record DeviceTuning(
    string Name,
    string Software,
    double SampleRateHz,
    double HeadCutoffLight,
    double HeadCutoffHeavy,
    double EyeCutoffLight,
    double EyeCutoffHeavy,
    double LostGraceSeconds,
    double PositionCutoffScale)
{
    /// <summary>
    /// 33 Hz samples. Cutoffs stay well under the 16 Hz the sample rate can carry, and a quarter second
    /// (about 8 missed samples) passes before a gap counts as lost tracking.
    /// </summary>
    public static readonly DeviceTuning EyeTracker5 = new(
        Name: "Tobii Eye Tracker 5",
        Software: "Tobii Experience",
        SampleRateHz: 33,
        HeadCutoffLight: 8,
        HeadCutoffHeavy: 0.25,
        EyeCutoffLight: 6,
        EyeCutoffHeavy: 0.15,
        LostGraceSeconds: 0.25,
        PositionCutoffScale: 1.0);

    /// <summary>
    /// 120 Hz samples, so the same smoothing slider can let more through for less lag: the filter sees four times
    /// as many samples to average jitter over. Lost tracking is noticed sooner (about 18 missed samples).
    /// Its head position (lean) wobbles by a few mm while rotation is steady (measured on a real one), and racing
    /// games move the camera with your lean, so position is filtered four times harder than rotation.
    /// </summary>
    public static readonly DeviceTuning Tracker6 = new(
        Name: "Tobii Tracker 6",
        Software: "Tobii Game Hub",
        SampleRateHz: 120,
        HeadCutoffLight: 14,
        HeadCutoffHeavy: 0.35,
        EyeCutoffLight: 10,
        EyeCutoffHeavy: 0.2,
        LostGraceSeconds: 0.15,
        PositionCutoffScale: 0.25);

    public static DeviceTuning For(TrackerModel model) => model == TrackerModel.Tracker6 ? Tracker6 : EyeTracker5;
}
