#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Melanchall.DryWetMidi.Core;
using Melanchall.DryWetMidi.Interaction;
using UnityEditor;
using UnityEngine;

public static class MidiChartImporter
{
    // General MIDI drum map -> your lanes. Edit to match how you chart in your DAW.
    static readonly Dictionary<int, DrumLane> Map = new Dictionary<int, DrumLane>
    {
        { 36, DrumLane.Kick },
        { 38, DrumLane.Snare }, { 40, DrumLane.Snare },
        { 42, DrumLane.HiHat }, { 44, DrumLane.HiHat }, { 46, DrumLane.HiHat },
        { 48, DrumLane.Tom1 }, { 50, DrumLane.Tom1 },
        { 45, DrumLane.Tom2 }, { 47, DrumLane.Tom2 },
        { 41, DrumLane.FloorTom }, { 43, DrumLane.FloorTom },
        { 49, DrumLane.Crash }, { 57, DrumLane.Crash },
        { 51, DrumLane.Ride }, { 59, DrumLane.Ride },
    };

    [MenuItem("Tools/Rhythm Mode/Import MIDI Chart...")]
    public static void Import()
    {
        string path = EditorUtility.OpenFilePanel("Select MIDI chart", "", "mid,midi");
        if (string.IsNullOrEmpty(path)) return;

        var midi = MidiFile.Read(path);
        var division = midi.TimeDivision as TicksPerQuarterNoteTimeDivision;
        if (division == null)
        {
            Debug.LogError("MIDI uses SMPTE timing. Export with ticks-per-quarter-note instead.");
            return;
        }

        var chart = ScriptableObject.CreateInstance<ChartObject>();
        chart.title = Path.GetFileNameWithoutExtension(path);
        chart.ticksPerQuarter = division.TicksPerQuarterNote;

        // Tempo map
        var tempoMap = midi.GetTempoMap();
        chart.tempos = tempoMap.GetTempoChanges()
            .Select(c => new TempoEvent { tick = (int)c.Time, bpm = c.Value.BeatsPerMinute })
            .ToList();
        if (chart.tempos.Count == 0)
            chart.tempos.Add(new TempoEvent { tick = 0, bpm = 120 });

        // Notes
        int skipped = 0;
        foreach (var n in midi.GetNotes())
        {
            if (!Map.TryGetValue((int)n.NoteNumber, out var lane)) { skipped++; continue; }

            var type = NoteType.Normal;
            if (n.Velocity >= 110) type = NoteType.Accent;
            else if (n.Velocity <= 40) type = NoteType.Ghost;

            chart.notes.Add(new ChartNote { tick = (int)n.Time, lane = lane, type = type });
        }

        chart.Prepare();

        string assetPath = EditorUtility.SaveFilePanelInProject(
            "Save chart", chart.title, "asset", "Choose where to save the chart asset");
        if (string.IsNullOrEmpty(assetPath)) return;

        AssetDatabase.CreateAsset(chart, assetPath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = chart;
        Debug.Log($"Imported {chart.notes.Count} notes ({skipped} unmapped skipped). Assign the AudioClip in the inspector.");
    }
}
#endif