using UnityEngine;
using UnityEngine.UI;

public class MusicObject : MonoBehaviour
{
    [SerializeField] Image coverImage;

    public MusicData Data { get; private set; }

    public void Setup(MusicData data)
    {
        Data = data;
        coverImage.sprite = data.coverArt;
        name = data.musicName; // handy for hierarchy debugging
    }
}
