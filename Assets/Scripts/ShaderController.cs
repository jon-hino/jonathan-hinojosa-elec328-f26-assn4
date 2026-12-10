using UnityEngine;

public class ShaderController : MonoBehaviour
{
    public float transitionSpeed = 0.5f;

    [Header("Overcast Wind")]
    public Vector3 overcastWindDir = new Vector3(1f, 0f, 0.2f);
    public float overcastWindStrength = 0.25f;
    public float overcastWindSpeed = 1.0f;

    [Header("Storm Wind")]
    public Vector3 stormWindDir = new Vector3(-0.8f, 0f, 0.6f);
    public float stormWindStrength = 1.0f;
    public float stormWindSpeed = 3.5f;

    [Header("Clear Wind")]
    public Vector3 clearWindDir = new Vector3(0.5f, 0f, -0.5f);
    public float clearWindStrength = 0.15f;
    public float clearWindSpeed = 0.6f;

    private float targetWetness;
    private float targetStrength;
    private float targetSpeed;
    private Vector3 targetDir;

    private float currentSpeed;
    private Vector3 currentDir = Vector3.right;
    private float windPhase;

    void OnEnable() => TimelineController.OnPhaseChanged += HandlePhaseChanged;
    void OnDisable() => TimelineController.OnPhaseChanged -= HandlePhaseChanged;

    void Update()
    {
        float dt = Time.deltaTime * transitionSpeed;

        // Wetness
        float wetness = Mathf.Lerp(Shader.GetGlobalFloat("_GlobalWetness"), targetWetness, dt);
        Shader.SetGlobalFloat("_GlobalWetness", wetness);

        // Wind Strength
        float strength = Mathf.Lerp(Shader.GetGlobalFloat("_WindStrength"), targetStrength, dt);
        Shader.SetGlobalFloat("_WindStrength", strength);

        // Wind Speed -> accumulated into WindPhase so speed transitions never jitter
        currentSpeed = Mathf.Lerp(currentSpeed, targetSpeed, dt);
        windPhase += Time.deltaTime * currentSpeed;
        Shader.SetGlobalFloat("_WindPhase", windPhase);

        // Wind Direction (normalized world-space vector)
        currentDir = Vector3.Slerp(currentDir, targetDir.normalized, dt);
        Shader.SetGlobalVector("_WindDirection", currentDir);
    }

    void HandlePhaseChanged(WeatherPhase phase)
    {
        switch (phase)
        {
            case WeatherPhase.DayOvercast:
                targetWetness = 0f;
                targetStrength = overcastWindStrength;
                targetSpeed = overcastWindSpeed;
                targetDir = overcastWindDir;
                break;

            case WeatherPhase.NightStorm:
                targetWetness = 0.6f;
                targetStrength = stormWindStrength;
                targetSpeed = stormWindSpeed;
                targetDir = stormWindDir;
                break;

            case WeatherPhase.DayClear:
                targetWetness = 1.0f;
                targetStrength = clearWindStrength;
                targetSpeed = clearWindSpeed;
                targetDir = clearWindDir;
                break;
        }
    }
}