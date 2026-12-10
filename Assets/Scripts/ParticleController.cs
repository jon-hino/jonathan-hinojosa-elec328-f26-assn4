using UnityEngine;

public class ParticlesController : MonoBehaviour
{
    [Tooltip("How many seconds it takes for rain to ramp up to full intensity.")]
    public float rainFadeInDuration = 3f;

    [Tooltip("How many seconds it takes to fade out emission when switching phases.")]
    public float fadeOutDuration = 0.5f;

    public ParticleSystem leavesParticles;
    public ParticleSystem rainParticles;

    private float defaultLeavesRate;
    private float defaultRainRate;

    private bool leavesActive;
    private bool rainActive;

    void Awake()
    {
        if (leavesParticles) defaultLeavesRate = leavesParticles.emission.rateOverTime.constant;
        if (rainParticles) defaultRainRate = rainParticles.emission.rateOverTime.constant;
    }

    void OnEnable() => TimelineController.OnPhaseChanged += HandlePhaseChanged;
    void OnDisable() => TimelineController.OnPhaseChanged -= HandlePhaseChanged;

    void Update()
    {
        UpdateSystem(leavesParticles, leavesActive, defaultLeavesRate, 0f);
        UpdateSystem(rainParticles, rainActive, defaultRainRate, rainFadeInDuration);
    }

    void HandlePhaseChanged(WeatherPhase phase)
    {
        switch (phase)
        {
            case WeatherPhase.DayOvercast:
                leavesActive = true;
                rainActive = false;
                break;
            case WeatherPhase.NightStorm:
                leavesActive = true;
                rainActive = true;
                break;
            case WeatherPhase.DayClear:
                leavesActive = false;
                rainActive = false;
                break;
        }
    }

    void UpdateSystem(ParticleSystem ps, bool active, float defaultRate, float fadeInDuration)
    {
        if (ps == null) return;

        var em = ps.emission;
        float currentRate = em.rateOverTime.constant;

        if (active)
        {
            em.enabled = true;

            if (!ps.isPlaying)
            {
                em.rateOverTime = fadeInDuration > 0f ? 0f : defaultRate;
                ps.Play();
            }
            else if (fadeInDuration > 0f)
            {
                float step = (defaultRate / fadeInDuration) * Time.deltaTime;
                em.rateOverTime = Mathf.MoveTowards(currentRate, defaultRate, step);
            }
            else
            {
                em.rateOverTime = defaultRate;
            }
        }
        else if (ps.isPlaying)
        {
            float step = fadeOutDuration > 0f ? (defaultRate / fadeOutDuration) * Time.deltaTime : defaultRate;
            float nextRate = Mathf.MoveTowards(currentRate, 0f, step);
            em.rateOverTime = nextRate;

            if (nextRate <= 0.01f)
            {
                em.rateOverTime = 0f;
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
        }
    }
}