using System;
using UnityEngine;

namespace Mantis.Family;

/// <summary>Adds the game's own radar to a part of a template.</summary>
internal static class Radars
{
    /// <param name="aircraft">Null for a radar that is equipment: the game ties it to the aircraft that it hangs on.</param>
    internal static void Fit(GameObject scanner, Transform parent, Vector3 at, Aircraft aircraft, RadarParams sees, float cone, float interval, float jamTolerance, float power)
    {
        scanner.transform.SetParent(parent, false);
        scanner.transform.localPosition = at;
        var radar = scanner.AddComponent<Radar>();
        void Set(string field, object value) => Methods.Field(typeof(Radar), field).SetValue(radar, value);
        Set("attachedUnit", aircraft);
        Set("scanner", scanner.transform);
        Set("checkInterval", interval);
        Set("radarCone", cone);
        Set("jamTolerance", jamTolerance);
        Set("powerDraw", power);
        radar.RadarParameters = sees;
        System.Reflection.FieldInfo rotators = Methods.Field(typeof(TargetDetector), "rotators");
        rotators.SetValue(radar, Array.CreateInstance(rotators.FieldType.GetElementType(), 0));
    }
}
