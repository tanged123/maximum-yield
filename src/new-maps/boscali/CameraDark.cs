using UnityEngine;

namespace NewMaps;

/// <summary>Takes the sun, the sky's light, the clouds and the fog away while one camera renders from under ground, and puts them back.</summary>
internal sealed class CameraDark
{
    private bool dimmed, sunOn, clouds;
    private float sun, moon, ambient, reflection, fog;
    private Color sky, equator, ground, fogColour;
    private LightShadows sunCasts, moonCasts;

    internal void Apply(LevelInfo level, float dark, float noSun, bool noClouds, Color skyTo, Color equatorTo, Color groundTo, float reflectionTo, float fogTo, Color fogColourTo)
    {
        dimmed = true;
        clouds = level.useVolumetricClouds;
        if (noClouds) level.useVolumetricClouds = false;
        sunOn = level.sun != null;
        if (sunOn) { sun = level.sun.intensity; sunCasts = level.sun.shadows; level.sun.intensity = sun * (1f - noSun); }
        if (level.moon != null) { moon = level.moon.intensity; moonCasts = level.moon.shadows; level.moon.intensity = moon * (1f - noSun); }
        if (noSun >= 1f)          // no light, no shadows to draw
        {
            if (sunOn) level.sun.shadows = LightShadows.None;
            if (level.moon != null) level.moon.shadows = LightShadows.None;
        }
        sky = RenderSettings.ambientSkyColor; equator = RenderSettings.ambientEquatorColor; ground = RenderSettings.ambientGroundColor;
        ambient = RenderSettings.ambientIntensity; reflection = RenderSettings.reflectionIntensity;
        fog = RenderSettings.fogDensity; fogColour = RenderSettings.fogColor;
        RenderSettings.ambientSkyColor = Color.Lerp(sky, skyTo, dark);
        RenderSettings.ambientEquatorColor = Color.Lerp(equator, equatorTo, dark);
        RenderSettings.ambientGroundColor = Color.Lerp(ground, groundTo, dark);
        RenderSettings.ambientIntensity = Mathf.Lerp(ambient, 1f, dark);
        RenderSettings.reflectionIntensity = Mathf.Lerp(reflection, reflectionTo, dark);
        RenderSettings.fogDensity = Mathf.Lerp(fog, fogTo, dark);
        RenderSettings.fogColor = Color.Lerp(fogColour, fogColourTo, dark);
    }

    internal void Restore()
    {
        if (!dimmed) return;
        dimmed = false;
        LevelInfo level = LevelInfo.i;
        if (level != null) level.useVolumetricClouds = clouds;
        if (level != null && sunOn && level.sun != null) { level.sun.intensity = sun; level.sun.shadows = sunCasts; }
        if (level != null && level.moon != null) { level.moon.intensity = moon; level.moon.shadows = moonCasts; }
        RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = equator; RenderSettings.ambientGroundColor = ground;
        RenderSettings.ambientIntensity = ambient; RenderSettings.reflectionIntensity = reflection;
        RenderSettings.fogDensity = fog; RenderSettings.fogColor = fogColour;
    }
}
