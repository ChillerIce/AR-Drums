using System;
using System.Collections.Generic;
using UnityEngine;

public enum DrumLane { Kick, Snare, HiHat, Tom1, Tom2, FloorTom, Crash, Ride }
public enum NoteType { Normal, Accent, Ghost }

[Serializable]
public class ChartNote
{
    public int tick;
    public DrumLane lane;
    public NoteType type;

    // Computed at load by ChartAsset.Prepare(); not saved.
    [NonSerialized] public double time;
}

[Serializable]
public class TempoEvent
{
    public int tick;
    public double bpm = 120;

    [NonSerialized] public double startSeconds;
}

[CreateAssetMenu(menuName = "Rhythm Mode/Chart")]
public class ChartObject : ScriptableObject
{
    public string title;
    public AudioClip clip;

    [Tooltip("Seconds of delay between audio start and tick 0. Tweak per song.")]
    public float audioOffsetSec;

    public int ticksPerQuarter = 480;
    public List<TempoEvent> tempos = new List<TempoEvent> { new TempoEvent { tick = 0, bpm = 120 } };
    public List<ChartNote> notes = new List<ChartNote>();

    /// <summary>Sorts data and precomputes seconds for every tempo event and note.</summary>
    public void Prepare()
    {
        tempos.Sort((a, b) => a.tick.CompareTo(b.tick));
        if (tempos.Count == 0 || tempos[0].tick != 0)
            tempos.Insert(0, new TempoEvent { tick = 0, bpm = 120 });

        tempos[0].startSeconds = 0;
        for (int i = 1; i < tempos.Count; i++)
        {
            var prev = tempos[i - 1];
            tempos[i].startSeconds = prev.startSeconds +
                (tempos[i].tick - prev.tick) * 60.0 / (prev.bpm * ticksPerQuarter);
        }

        notes.Sort((a, b) => a.tick.CompareTo(b.tick));
        foreach (var n in notes)
            n.time = TickToSeconds(n.tick) + audioOffsetSec;
    }

    public double TickToSeconds(int tick)
    {
        int i = tempos.Count - 1;
        while (i > 0 && tempos[i].tick > tick) i--;
        var t = tempos[i];
        return t.startSeconds + (tick - t.tick) * 60.0 / (t.bpm * ticksPerQuarter);
    }
}