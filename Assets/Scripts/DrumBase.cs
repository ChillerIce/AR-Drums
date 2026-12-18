using System.Collections;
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
            audioSource.pitch = Random.Range(0.95f, 1.05f);
            audioSource.Play();
            StartCoroutine(HitSizeVFX());
        }
    }

    IEnumerator HitSizeVFX()
    {
        gameObject.transform.localScale = Vector3.one * 0.9f;
        yield return new WaitForSeconds(0.05f);
        gameObject.transform.localScale = Vector3.one;
    }
}
