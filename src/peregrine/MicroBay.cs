using System;
using UnityEngine;

namespace Peregrine;

/// <summary>
/// The micromissile launcher on top of one engine. Its doors lie flush over the noses. When the first one of this side is fired they
/// open one pair after the other, and they close again some time after the last one.
/// </summary>
public sealed class MicroBay : MonoBehaviour
{
    private const float OpenAngle = 112f, OpenTime = .22f, CloseTime = .7f, Ripple = .06f, StayOpen = 1.6f;
    /// <summary>Below this the noses would stick out through the doors.</summary>
    private const float NosesShow = .3f;

    [SerializeField] private UnitPart engine;
    [SerializeField] private GameObject contents;
    [SerializeField] private Transform[] noses, doors;
    [SerializeField] private Quaternion[] rest;
    [SerializeField] private float side;

    private MountedMissile[] loaded = Array.Empty<MountedMissile>();
    private readonly float[] open = new float[4];
    private float firedAt = -100f, startedAt;
    private bool wasLost;

    internal void Set(UnitPart part, GameObject inside, Transform[] caps, Transform[] lids, float sign)
    {
        engine = part;
        contents = inside;
        noses = caps;
        doors = lids;
        rest = Array.ConvertAll(lids, door => door.localRotation);
        side = sign;
        inside.SetActive(false);
    }

    /// <summary>Tells it which missile sits in which cell.</summary>
    internal void Load(MountedMissile[] missiles) => loaded = missiles;

    /// <summary>One of its missiles has been fired.</summary>
    internal void Fired()
    {
        if (Time.time - firedAt > StayOpen && open[0] <= 0f) startedAt = Time.time;
        firedAt = Time.time;
        contents.SetActive(true);
    }

    private void Update()
    {
        // A side that is shot off takes its missiles with it.
        if (!wasLost && engine != null && engine.IsDetached())
        {
            wasLost = true;
            foreach (MountedMissile missile in loaded)
                if (missile != null) missile.ForceRemoval();
        }
        if (!contents.activeSelf) return;
        bool opening = Time.time - firedAt < StayOpen, any = false;
        for (int pair = 0; pair < open.Length; pair++)
        {
            bool may = opening && Time.time - startedAt >= pair * Ripple;
            open[pair] = Mathf.MoveTowards(open[pair], may ? 1f : 0f, Time.deltaTime / (may ? OpenTime : CloseTime));
            any |= open[pair] > 0f || opening;
            float angle = OpenAngle * Mathf.SmoothStep(0f, 1f, open[pair]);
            // The first door of a pair is hinged on the inside, the second on the outside.
            for (int leaf = 0; leaf < 2; leaf++)
                doors[2 * pair + leaf].localRotation = rest[2 * pair + leaf] * Quaternion.Euler(0f, 0f, (leaf == 0 ? -angle : angle) * side);
        }
        for (int i = 0; i < noses.Length; i++)
            noses[i].gameObject.SetActive(open[i / 4] > NosesShow && i < loaded.Length && loaded[i] != null && loaded[i].GetAmmoLoaded() > 0);
        if (!any) contents.SetActive(false);
    }
}
