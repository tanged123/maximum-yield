using UnityEngine;

namespace MissionWeather;

/// <summary>
/// The weather on its way from what it was to what the mission wants, as fast as the game's own weather changes. It says when it has
/// moved far enough to be worth a new sky, because the weather mod draws its sky in steps.
/// </summary>
internal sealed class Sky
{
    private const float ConditionsStep = 0.05f, HeightStep = 100f, WindStep = 0.1f;

    private float conditions, height;

    internal Sky(float conditions, float height, Vector3 wind)
    {
        Conditions = this.conditions = conditions;
        CloudHeight = this.height = height;
        Wind = wind;
    }

    /// <summary>The conditions (0 to 1) and cloud height (m) of the last step.</summary>
    internal float Conditions { get; private set; }
    internal float CloudHeight { get; private set; }
    internal Vector3 Wind { get; private set; }

    /// <summary>True when it is time for the next step.</summary>
    internal bool ChangeTowards(float wantedConditions, float wantedHeight, float delay, float seconds)
    {
        if (wantedConditions == Conditions && wantedHeight == CloudHeight) return false;
        float part = Part(delay, seconds);
        conditions = Near(Mathf.Lerp(conditions, wantedConditions, part), wantedConditions, 0.01f);
        height = Near(Mathf.Lerp(height, wantedHeight, part), wantedHeight, 20f);
        bool there = conditions == wantedConditions && height == wantedHeight;
        if (!there && Mathf.Abs(conditions - Conditions) < ConditionsStep && Mathf.Abs(height - CloudHeight) < HeightStep) return false;
        Conditions = conditions;
        CloudHeight = height;
        return true;
    }

    /// <summary>True when the wind changed.</summary>
    internal bool BlowTowards(Vector3 wanted, float delay, float seconds)
    {
        if (wanted == Wind) return false;
        Vector3 next = Vector3.Lerp(Wind, wanted, Part(delay, seconds));
        Wind = (wanted - next).magnitude < WindStep ? wanted : next;
        return true;
    }

    // The game moves its weather by this part of what is left.
    private static float Part(float delay, float seconds) => 2f * seconds / Mathf.Max(delay, 0.1f);

    private static float Near(float value, float wanted, float distance) => Mathf.Abs(value - wanted) < distance ? wanted : value;
}
