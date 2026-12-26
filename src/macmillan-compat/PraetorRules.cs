using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace MacmillanCompat;

/// <summary>Praetor's own laser pod rules, called through reflection because they are internal.</summary>
internal static class PraetorRules
{
    internal delegate bool Cast(Vector3 start, Vector3 end, out RaycastHit hit, int mask, Component source);

    internal delegate void Damage(IDamageable hit, float pierce, float blast, float amount, float fire,
        float impact, PersistentID dealer, Laser laser);

    internal static Cast BeamCast = null!;
    internal static Damage ApplyDamage = null!;
    private static Func<Component, Transform?> mount = null!;

    internal static MethodInfo CastTranspiler = null!;
    internal static MethodInfo DamageTranspiler = null!;

    /// <summary>True when the laser or turret is one of a Praetor's defensive pods.</summary>
    internal static bool Owns(Component source) => mount(source) is not null;

    internal static bool TryBind(out string missing)
    {
        missing = "";
        var pods = AccessTools.TypeByName("Praetor.LaserPods");
        var ownPod = AccessTools.TypeByName("Praetor.LaserPodPatches+OwnPod");
        var damage = AccessTools.TypeByName("Praetor.LaserPodPatches+Damage");
        if (pods == null || ownPod == null || damage == null)
        {
            missing = "laser pod patches";
            return false;
        }
        try
        {
            BeamCast = Bind<Cast>(pods, "BeamCast");
            mount = Bind<Func<Component, Transform?>>(pods, "Mount");
            ApplyDamage = Bind<Damage>(damage, "Apply");
            CastTranspiler = Find(ownPod, "Transpiler");
            DamageTranspiler = Find(damage, "Transpiler");
            return true;
        }
        catch (Exception e) when (e is MissingMethodException or ArgumentException)
        {
            missing = e.Message;
            return false;
        }
    }

    private static T Bind<T>(Type type, string name) where T : Delegate =>
        (T)Delegate.CreateDelegate(typeof(T), Find(type, name));

    private static MethodInfo Find(Type type, string name) =>
        AccessTools.DeclaredMethod(type, name) ?? throw new MissingMethodException(type.FullName, name);
}
