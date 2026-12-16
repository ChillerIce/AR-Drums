using System.Collections.Generic;
using UnityEngine;

public class NoteView : MonoBehaviour
{
    [System.NonSerialized] public ChartNote note;
}

/// <summary>
/// Spawns notes ahead of time and positions them from SongTime each frame,
/// so visuals can never drift from the audio clock.
/// Put this (and the lane targets) under your AR anchor so everything scales and tracks together.
/// </summary>
public class NoteSpawner : MonoBehaviour
{
    public Conductor conductor;
    public NoteView notePrefab;

    [Tooltip("One target per DrumLane, in enum order: Kick, Snare, HiHat, Tom1, Tom2, FloorTom, Crash, Ride.")]
    public Transform[] laneTargets;

    [Tooltip("Seconds a note is visible before its hit time.")]
    public float approachTime = 1.5f;

    [Tooltip("Distance (local space) a note travels from spawn to the pad.")]
    public float approachDistance = 1.0f;

    [Tooltip("Direction notes come from, in the anchor's local space (e.g. up = falling onto pads).")]
    public Vector3 spawnDirection = Vector3.up;

    [Tooltip("How long after its time a note stays alive before counting as missed.")]
    public float missWindow = 0.15f;

    public readonly List<NoteView> Active = new List<NoteView>();
    readonly Stack<NoteView> pool = new Stack<NoteView>();
    int nextIndex;

    public System.Action<ChartNote> OnNoteMissed;

    public void ResetSpawner()
    {
        foreach (var v in Active) Recycle(v);
        Active.Clear();
        nextIndex = 0;
    }

    void Update()
    {
        if (!conductor.IsPlaying) return;

        var notes = conductor.chart.notes;
        double t = conductor.SongTime;

        // Spawn everything entering the lookahead window.
        while (nextIndex < notes.Count && notes[nextIndex].time - t <= approachTime)
        {
            Active.Add(Spawn(notes[nextIndex]));
            nextIndex++;
        }

        // Position or expire active notes.
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var v = Active[i];
            double remaining = v.note.time - t;

            if (remaining < -missWindow)
            {
                OnNoteMissed?.Invoke(v.note);
                Release(v);
                continue;
            }

            Transform target = laneTargets[(int)v.note.lane];
            float k = (float)(remaining / approachTime);
            v.transform.localPosition = target.localPosition + spawnDirection.normalized * (k * approachDistance);
        }
    }

    NoteView Spawn(ChartNote n)
    {
        var v = pool.Count > 0 ? pool.Pop() : Instantiate(notePrefab, transform);
        v.note = n;
        v.gameObject.SetActive(true);
        return v;
    }

    /// <summary>Call this from your hit judge when a note is hit.</summary>
    public void Release(NoteView v)
    {
        Active.Remove(v);
        Recycle(v);
    }

    void Recycle(NoteView v)
    {
        v.gameObject.SetActive(false);
        pool.Push(v);
    }
}