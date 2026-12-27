using System.Linq;
using UnityEngine;

namespace Peregrine;

/// <summary>Sits on a loaded set of micromissiles and tells the aircraft about it.</summary>
public sealed class MicroLoad : MonoBehaviour
{
    private void Start()
    {
        MicroRack rack = GetComponentInParent<MicroRack>();
        if (rack != null) rack.Load(GetComponentsInChildren<MountedMissile>(true).OrderBy(missile => missile.priority).ToArray());
    }
}
