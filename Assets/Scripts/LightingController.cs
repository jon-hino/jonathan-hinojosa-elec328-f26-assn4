using System;
using System.Collections;
using UnityEngine;

public class LightingController : MonoBehaviour
{
    public static event Action OnLightningStrike;

    public float transitionSpeed = 0.5f;
    public Light sunLight;
    public Light lightningLight;

    [Header("Sun Colors")]
    public Color overcastSunColor = new Color(0.75f, 0.8f, 0.85f);
    public Color stormSunColor = new Color(0.1f, 0.15f, 0.25f);
    public Color clearSunColor = new Color(1f, 0.95f, 0.85f);

    [Header("Skybox Tints & Exposure")]
    public Color overcastSkyTint = new Color(0.55f, 0.58f, 0.62f);
    public float overcastExposure = 0.85f;
    public Color stormSkyTint = new Color(0.05f, 0.07f, 0.12f);
    public float stormExposure = 0.2f;
    public Color clearSkyTint = new Color(0.5f, 0.72f, 0.95f);
    public float clearExposure = 1.3f;

    private Material runtimeSkybox;
    private Color targetSunColor;
    private float targetSunIntensity;
    private Color targetSkyTint;
    private float targetSkyExposure;
    private Coroutine lightningRoutine;

    void OnEnable() => TimelineController.OnPhaseChanged += HandlePhaseChanged;
    void OnDisable() => TimelineController.OnPhaseChanged -= HandlePhaseChanged;

    void Start()
    {
        if (RenderSettings.skybox != null)
        {
            runtimeSkybox = new Material(RenderSettings.skybox);
            RenderSettings.skybox = runtimeSkybox;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime * transitionSpeed;

        if (sunLight != null)
        {
            sunLight.color = Color.Lerp(sunLight.color, targetSunColor, dt);
            sunLight.intensity = Mathf.Lerp(sunLight.intensity, targetSunIntensity, dt);
        }

        if (runtimeSkybox != null)
        {
            runtimeSkybox.SetColor("_SkyTint", Color.Lerp(runtimeSkybox.GetColor("_SkyTint"), targetSkyTint, dt));
            runtimeSkybox.SetFloat("_Exposure", Mathf.Lerp(runtimeSkybox.GetFloat("_Exposure"), targetSkyExposure, dt));
        }
    }

    void HandlePhaseChanged(WeatherPhase phase)
    {
        if (lightningRoutine != null)
        {
            StopCoroutine(lightningRoutine);
            lightningRoutine = null;
            if (lightningLight) lightningLight.intensity = 0f;
        }

        switch (phase)
        {
            case WeatherPhase.DayOvercast:
                targetSunColor = overcastSunColor;
                targetSunIntensity = 0.8f;
                targetSkyTint = overcastSkyTint;
                targetSkyExposure = overcastExposure;
                break;
            case WeatherPhase.NightStorm:
                targetSunColor = stormSunColor;
                targetSunIntensity = 0.2f;
                targetSkyTint = stormSkyTint;
                targetSkyExposure = stormExposure;
                lightningRoutine = StartCoroutine(LightningLoop());
                break;
            case WeatherPhase.DayClear:
                targetSunColor = clearSunColor;
                targetSunIntensity = 1.3f;
                targetSkyTint = clearSkyTint;
                targetSkyExposure = clearExposure;
                break;
        }
    }

    IEnumerator LightningLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(UnityEngine.Random.Range(10f, 20f));
            if (lightningLight == null) continue;

            OnLightningStrike?.Invoke();
            lightningLight.intensity = UnityEngine.Random.Range(3f, 6f);
            yield return new WaitForSeconds(0.1f);
            lightningLight.intensity = 0f;
            yield return new WaitForSeconds(0.08f);
            lightningLight.intensity = UnityEngine.Random.Range(1.5f, 3f);
            yield return new WaitForSeconds(0.15f);
            lightningLight.intensity = 0f;
        }
    }
}