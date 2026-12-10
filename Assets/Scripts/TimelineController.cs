using System;
using System.Collections;
using UnityEngine;

public enum WeatherPhase { DayOvercast, NightStorm, DayClear }

public class TimelineController : MonoBehaviour
{
    public static event Action<WeatherPhase> OnPhaseChanged;

    [Header("Phase Durations (Seconds)")]
    public float overcastDuration = 50f;
    public float stormDuration = 60f;
    public float clearDuration = 50f;

    void Start()
    {
        StartCoroutine(RunTimeline());
    }

    IEnumerator RunTimeline()
    {
        OnPhaseChanged?.Invoke(WeatherPhase.DayOvercast);
        yield return new WaitForSeconds(overcastDuration);

        OnPhaseChanged?.Invoke(WeatherPhase.NightStorm);
        yield return new WaitForSeconds(stormDuration);

        OnPhaseChanged?.Invoke(WeatherPhase.DayClear);
        yield return new WaitForSeconds(clearDuration);
    }
}
