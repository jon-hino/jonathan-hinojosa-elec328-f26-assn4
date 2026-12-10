using UnityEngine;

public class AudioController : MonoBehaviour
{
    [Tooltip("How many seconds it takes to fade out an audio source when switching phases.")]
    public float fadeOutDuration = 0.5f;

    public AudioSource forestAmbience;
    public AudioSource stormAmbience;
    public AudioSource thunderOneShot;
    public AudioClip[] thunderClips;

    private float targetForestVol;
    private float targetStormVol;

    void OnEnable()
    {
        TimelineController.OnPhaseChanged += HandlePhaseChanged;
        LightingController.OnLightningStrike += PlayThunder;
    }

    void OnDisable()
    {
        TimelineController.OnPhaseChanged -= HandlePhaseChanged;
        LightingController.OnLightningStrike -= PlayThunder;
    }

    void Update()
    {
        UpdateSource(forestAmbience, targetForestVol);
        UpdateSource(stormAmbience, targetStormVol);
    }

    void UpdateSource(AudioSource source, float targetVol)
    {
        if (source == null) return;

        float step = fadeOutDuration > 0f ? Time.deltaTime / fadeOutDuration : 1f;

        if (targetVol > 0f)
        {
            if (!source.isPlaying)
            {
                source.volume = targetVol;
                source.Play();
            }
            else
            {
                source.volume = Mathf.MoveTowards(source.volume, targetVol, step);
            }
        }
        else if (source.isPlaying)
        {
            source.volume = Mathf.MoveTowards(source.volume, 0f, step);
            if (source.volume <= 0.001f)
            {
                source.volume = 0f;
                source.Stop();
            }
        }
    }

    void HandlePhaseChanged(WeatherPhase phase)
    {
        switch (phase)
        {
            case WeatherPhase.DayOvercast:
            case WeatherPhase.DayClear:
                targetForestVol = 1f;
                targetStormVol = 0f;
                break;

            case WeatherPhase.NightStorm:
                targetForestVol = 0.1f;
                targetStormVol = 1f;
                break;
        }
    }

    void PlayThunder()
    {
        if (thunderOneShot && thunderClips.Length > 0)
            thunderOneShot.PlayOneShot(thunderClips[Random.Range(0, thunderClips.Length)]);
    }
}
