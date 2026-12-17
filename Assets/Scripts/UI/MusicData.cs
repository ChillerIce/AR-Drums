using UnityEngine;


public enum MusicDifficulty
{
    Easy,
    Medium,
    Hard
}

[CreateAssetMenu(fileName = "MusicData", menuName = "Rhythm Mode/MusicData")]
public class MusicData : ScriptableObject
{
    public AudioClip audioClip;
    public Sprite coverArt;
    public string musicName;
    public string artistName;
    public float bpm;
    public float duration => audioClip != null ? audioClip.length : 0f;
    public MusicDifficulty difficulty;
    public ChartObject chart;
}
