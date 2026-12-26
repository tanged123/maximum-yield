using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace Ka50Fixes;

/// <summary>
/// Keeps the Ka-50 on its wheels in the hangar view. The game puts the aircraft shown there on a layer that collides with
/// nothing, and leaves it to the landing gear's springs to hold it up. The mod only runs its springs in flight, so its
/// aircraft fell through the floor. This runs the mod's own springs there too, with the brakes on, so it stands as it does
/// on an airfield and also stays on the deck of a moving ship.
/// </summary>
internal sealed class HangarStance : MonoBehaviour
{
    private delegate void Springs(Rigidbody body, float gear, float brake, float seconds);

    private static Type structure;
    private static MethodInfo step;
    private static Func<AircraftDefinition> ka50;

    private Springs springs;
    private Rigidbody body;

    /// <summary>Returns what is missing in the mod or the game, or null when the patch is in place.</summary>
    internal static string Install(Harmony harmony, Assembly mod)
    {
        FieldInfo definition = Plugin.DefinitionOf(mod);
        structure = mod.GetType("BlackShark.Structure");
        step = structure == null ? null : AccessTools.DeclaredMethod(structure, "PhysicsStep",
            new[] { typeof(Rigidbody), typeof(float), typeof(float), typeof(float) });
        MethodInfo preview = AccessTools.DeclaredMethod(typeof(AircraftSelectionMenu), "SpawnPreview");
        if (definition == null) return "no aircraft definition";
        if (step == null || step.IsStatic || step.ReturnType != typeof(void)) return "no landing gear springs";
        if (preview == null) return "no hangar view";

        ka50 = () => (AircraftDefinition)definition.GetValue(null);
        harmony.Patch(preview, postfix: new HarmonyMethod(typeof(HangarStance), nameof(AfterSpawnPreview)));
        return null;
    }

    private static void AfterSpawnPreview(Aircraft ___previewAircraft)
    {
        // The game leaves the previous aircraft in the field, already destroyed, when it finds no ground to put one on.
        if (___previewAircraft == null || !IsKa50(___previewAircraft.definition)) return;
        ___previewAircraft.gameObject.AddComponent<HangarStance>();
    }

    internal static bool IsKa50(UnitDefinition definition) => definition is not null && ReferenceEquals(definition, ka50());

    /// <summary>Ties this to the springs of one aircraft.</summary>
    internal void Hold(Component airframe, Rigidbody rigidbody)
    {
        springs = (Springs)Delegate.CreateDelegate(typeof(Springs), airframe, step);
        body = rigidbody;
    }

    private void Awake()
    {
        Component airframe = GetComponent(structure);
        if (airframe != null) Hold(airframe, GetComponent<Rigidbody>());
        else enabled = false;
    }

    private void FixedUpdate() => springs(body, 1f, 1f, Time.fixedDeltaTime);
}
