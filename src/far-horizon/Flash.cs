using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarHorizon;

/// <summary>
/// One flash of lightning inside the clouds: a channel several kilometres long, and a few spots along it that flicker one after the
/// other. Heights count from the cloud base, the rest from the middle of the flash. Only numbers, nothing is drawn here.
/// </summary>
internal sealed class Flash
{
    /// <summary>How long a flash lasts, in seconds, and how many spots light up.</summary>
    internal const float Length = 1.1f;
    internal const int Spots = 4;

    /// <summary>
    /// How high above the cloud base the spots are. Lower ones would show as round balls, because the clouds are thin there and a light in
    /// the haze below them shines in every direction.
    /// </summary>
    internal const float Lowest = 1300f, Highest = 2800f;

    /// <summary>The brightest spot, in the game's unit for lights, and how far it reaches. The game's own flash has 20,000,000.</summary>
    internal const float Strength = 9e6f, Reach = 5000f;

    private const int PointsBetween = 8, Forks = 3, ForkPoints = 9;

    private readonly struct Pulse
    {
        internal readonly float Start, Size, Fade;
        internal Pulse(float start, float size, float fade) { Start = start; Size = size; Fade = fade; }
    }

    private readonly Pulse[][] pulses = new Pulse[Spots][];

    internal Vector3[] Lights { get; } = new Vector3[Spots];

    /// <summary>The bolts that run along the underside of the clouds: the channel first, then its forks. Empty for most flashes.</summary>
    internal List<Vector3[]> Bolts { get; } = new List<Vector3[]>();

    internal Flash(System.Random random, bool withBolts)
    {
        float Between(float low, float high) => low + (high - low) * (float)random.NextDouble();

        float direction = Between(0f, 2f * Mathf.PI), length = Between(3000f, 7000f);
        var along = new Vector3(Mathf.Cos(direction), 0f, Mathf.Sin(direction));
        var across = new Vector3(-along.z, 0f, along.x);
        int first = random.Next(Spots);
        for (int i = 0; i < Spots; i++)
        {
            Lights[i] = along * (length * (i / (Spots - 1f) - .5f)) + across * Between(-700f, 700f) + Vector3.up * Between(Lowest, Highest);
            // The flash runs outwards from the spot where it starts, and comes back to each spot a few times, weaker and at odd moments.
            float size = i == first ? 1f : Between(.3f, .8f), start = Math.Abs(i - first) * Between(.05f, .1f);
            var own = new Pulse[random.Next(2, 5)];
            for (int p = 0; p < own.Length; p++)
            {
                own[p] = new Pulse(start, size, Between(.04f, .09f));
                start += Between(.07f, .2f);
                size *= Between(.45f, .95f);
            }
            pulses[i] = own;
        }
        if (withBolts) AddBolts(random, Between);
    }

    /// <summary>How bright a spot is at this moment, from 0 to 1.</summary>
    internal float Brightness(int spot, float time)
    {
        float sum = 0f;
        foreach (Pulse pulse in pulses[spot])
            if (time >= pulse.Start) sum += pulse.Size * Mathf.Exp((pulse.Start - time) / pulse.Fade);
        float end = Mathf.Clamp01((Length - time) / .2f);
        return Mathf.Min(sum, 1f) * end;
    }

    internal float Brightest(float time)
    {
        float most = 0f;
        for (int i = 0; i < Spots; i++) most = Mathf.Max(most, Brightness(i, time));
        return most;
    }

    /// <summary>Less light from spots near the camera, so that flying through a storm never turns the whole view white.</summary>
    internal static float NearCamera(float distance) => Mathf.Min(1f, distance * distance / (2000f * 2000f));

    private void AddBolts(System.Random random, Func<float, float, float> between)
    {
        var channel = new Vector3[(Spots - 1) * PointsBetween + 1];
        for (int i = 0; i < channel.Length; i++)
        {
            int spot = Math.Min(i / PointsBetween, Spots - 2);
            channel[i] = Vector3.Lerp(Lights[spot], Lights[spot + 1], i / (float)PointsBetween - spot);
            bool end = i == 0 || i == channel.Length - 1;
            channel[i] += new Vector3(between(-130f, 130f), 0f, between(-130f, 130f));
            // Both ends go up into the clouds, the rest hangs just under them.
            channel[i].y = end ? 300f : between(-230f, -40f);
        }
        Bolts.Add(channel);
        for (int f = 0; f < Forks; f++)
        {
            var fork = new Vector3[ForkPoints];
            fork[0] = channel[random.Next(3, channel.Length - 3)];
            float turn = between(0f, 2f * Mathf.PI), step = between(60f, 170f);
            for (int i = 1; i < ForkPoints; i++)
            {
                turn += between(-.5f, .5f);
                fork[i] = fork[i - 1] + new Vector3(Mathf.Cos(turn) * step, between(-70f, 15f), Mathf.Sin(turn) * step);
            }
            Bolts.Add(fork);
        }
    }
}
