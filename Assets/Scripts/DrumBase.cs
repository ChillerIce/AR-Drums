using UnityEngine;

public class DrumBase : MonoBehaviour
{
    [SerializeField] private AudioSource audioSource;
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {

    }

    // Update is called once per frame
    void Update()
    {

    }

    public void Hit(float velocity)
    {
        if (audioSource != null)
        {
            audioSource.volume = Mathf.Pow(velocity, 0.7f);
            audioSource.pitch = Random.Range(0.9f, 1.1f);
            audioSource.Play();
        }
    }
}
