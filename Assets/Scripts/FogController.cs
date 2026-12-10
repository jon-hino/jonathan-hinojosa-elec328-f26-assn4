using UnityEngine;

public class FogController : MonoBehaviour
{
    public float transitionSpeed = 0.5f;

    [Header("Overcast Fog")]
    public Color overcastColor = new Color(0.65f, 0.7f, 0.72f);
    public float overcastDensity = 0.04f;

    [Header("Storm Fog")]
    public Color stormColor = new Color(0.08f, 0.1f, 0.14f);
    public float stormDensity = 0.07f;

    private Color targetColor;
    private float targetDensity;

    void OnEnable() => TimelineController.OnPhaseChanged += HandlePhaseChanged;
    void OnDisable() => TimelineController.OnPhaseChanged -= HandlePhaseChanged;

    void Start()
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
    }

    void Update()
    {
        float dt = Time.deltaTime * transitionSpeed;
        RenderSettings.fogDensity = Mathf.Lerp(RenderSettings.fogDensity, targetDensity, dt);
        RenderSettings.fogColor = Color.Lerp(RenderSettings.fogColor, targetColor, dt);
    }

    void HandlePhaseChanged(WeatherPhase phase)
    {
        switch (phase)
        {
            case WeatherPhase.DayOvercast:
                targetColor = overcastColor;
                targetDensity = overcastDensity;
                break;
            case WeatherPhase.NightStorm:
                targetColor = stormColor;
                targetDensity = stormDensity;
                break;
            case WeatherPhase.DayClear:
                targetDensity = 0f; // Clears fog completely
                break;
        }
    }
}
