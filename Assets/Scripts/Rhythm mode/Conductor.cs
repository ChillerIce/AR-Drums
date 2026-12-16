using UnityEngine;

/// <summary>
/// The single source of truth for song time. Everything (spawning, judging) reads SongTime.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class Conductor : MonoBehaviour
{
    public ChartObject chart;
    public float leadInSeconds = 2f;

    [Tooltip("Positive = notes should appear later. Set from your calibration screen.")]
    public float userLatencySec;

    AudioSource source;
    double startDsp;

    public bool IsPlaying { get; private set; }

    /// <summary>Seconds since the audio's start. Negative during the lead-in.</summary>
    public double SongTime => IsPlaying ? AudioSettings.dspTime - startDsp - userLatencySec : 0;

    void Awake() => source = GetComponent<AudioSource>();

    public void Play()
    {
        chart.Prepare();
        source.clip = chart.clip;
        startDsp = AudioSettings.dspTime + leadInSeconds;
        source.PlayScheduled(startDsp);
        IsPlaying = true;
    }

    public void Stop()
    {
        source.Stop();
        IsPlaying = false;
    }
}