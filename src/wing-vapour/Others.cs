using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;

namespace WingVapour;

/// <summary>
/// Stops the wing vapour and shock cones that the game, the aircraft mods and Dawn draw themselves. Trails from the wingtips stay: they
/// come from the game's own emitters on nearly every aircraft, so they are alike already. Any mod that isn't as expected is left alone.
/// </summary>
internal sealed class Others : IDisposable
{
    /// <summary>A mod that needs more than hiding, because it draws from code that no component's switch reaches.</summary>
    private sealed class Case
    {
        internal string Type, Method, What;
        internal HarmonyMethod Prefix, Postfix;
        internal bool Done;
    }

    /// <summary>Components of mods that draw vapour are called like this, such as JF17AceCombatAirflowFX or J16AirflowVortexController.</summary>
    private static readonly Regex DrawsVapour = new("vapou?r|airflow|condensation", RegexOptions.IgnoreCase);

    /// <summary>Also has other duties, so the component goes on working.</summary>
    private static readonly Regex DoesMore = new("light|network|presentation", RegexOptions.IgnoreCase);

    private static float? humidity;

    private readonly Harmony harmony;
    private readonly List<Case> cases;
    private readonly HashSet<string> said = new();

    /// <summary>The game's own emitters of each aircraft, also the ones taken out, so that a mod which moves them isn't mistaken for one that draws.</summary>
    private readonly ConditionalWeakTable<Aircraft, HashSet<Component>> natives = new();

    private volatile bool look = true;

    internal Others(Harmony harmony)
    {
        this.harmony = harmony;
        HarmonyMethod skip = Mine(nameof(Skip));
        cases = new List<Case>
        {
            new() { What = "Dawn's shock cone", Type = "DawnVisualPack.VapourCones", Method = "Tick", Prefix = Mine(nameof(Cones)) },
            new() { What = "the KR-67's vapour", Type = "JpT.NuclearOption.Kr67Family.Kr67Vapor", Method = "Activate", Prefix = skip },
            new() { What = "the FS-42's vapour", Type = "Japensou.NuclearOption.Fs42.Fs42Vapor", Method = "Start", Prefix = Mine(nameof(NeverStart)) },
            new() { What = "the FS-20's vapour", Type = "JpT.NuclearOption.VortexConventional.Fs20TVapor", Method = "RenderTick", Prefix = skip },
            new() { What = "the FS-20's vapour in turns", Type = "JpT.NuclearOption.VortexConventional.Fs20ManeuverVapor", Method = "LateUpdate", Prefix = skip },
            new() { What = "the J-20A's vapour", Type = "Reasonix.J20.WingVapor.EnhancementSet", Method = ".ctor", Postfix = Mine(nameof(HideTargets)) },
            new() { What = "the J-20A's vapour when it ends", Type = "Reasonix.J20.WingVapor.EnhancementSet", Method = "Dispose", Prefix = Mine(nameof(ShowTargets)) }
        };
        AppDomain.CurrentDomain.AssemblyLoad += Loaded;
    }

    /// <summary>How damp the air is by Dawn's weather, 0 to 1; nothing without Dawn.</summary>
    internal float? Humidity => humidity;

    public void Dispose() => AppDomain.CurrentDomain.AssemblyLoad -= Loaded;

    private void Loaded(object sender, AssemblyLoadEventArgs loaded) => look = true;

    private static HarmonyMethod Mine(string name) => new(typeof(Others), name);

    /// <summary>Takes care of mods whose code has just been loaded. The J-20A unpacks a part of its own only after the start.</summary>
    internal void Look()
    {
        if (!look) return;
        look = false;
        Assembly[] all = AppDomain.CurrentDomain.GetAssemblies();
        foreach (Case one in cases)
        {
            if (one.Done) continue;
            foreach (Assembly assembly in all)
            {
                if (assembly.IsDynamic || assembly.GetType(one.Type, false) is not { } type) continue;
                one.Done = true;
                Stop(one, type);
            }
        }
    }

    private void Stop(Case one, Type type)
    {
        try
        {
            const BindingFlags any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            MethodBase[] found = one.Method == ".ctor"
                ? type.GetConstructors(any & ~BindingFlags.Static).Cast<MethodBase>().ToArray()
                : type.GetMethods(any).Where(m => m.Name == one.Method).Cast<MethodBase>().ToArray();
            if (found.Length != 1) throw new MissingMethodException(type.FullName, one.Method);
            harmony.Patch(found[0], one.Prefix, one.Postfix);
            Plugin.Log.LogInfo($"Replaced: {one.What}");
        }
        catch (Exception problem)
        {
            Plugin.Log.LogWarning($"Left as it is, drawn beside ours: {one.What}. {problem.Message}");
        }
    }

    // What runs instead of, before or after the mods' code.
    private static bool Skip() => false;

    private static void Cones(ref bool enabled, float humidity)
    {
        enabled = false;
        Others.humidity = humidity;
    }

    // Before its first step this component changes the game's emitters, also those at the wingtips. Switched off, it leaves them.
    private static bool NeverStart(MonoBehaviour __instance)
    {
        __instance.enabled = false;
        return false;
    }

    private static void HideTargets(object __instance) => Targets(__instance, false);
    private static void ShowTargets(object __instance) => Targets(__instance, true);

    // The J-20A's plugin checks that its renderers are on before it takes them over, so they are hidden after that and given back at the end.
    private static void Targets(object set, bool shown)
    {
        if (AccessTools.Property(set.GetType(), "Targets")?.GetValue(set) is not IEnumerable targets) return;
        foreach (object target in targets)
            if (target != null && AccessTools.Field(target.GetType(), "renderer")?.GetValue(target) is Renderer drawn && drawn != null)
                drawn.enabled = shown;
    }

    /// <summary>Stops what the game and unknown mods draw on one aircraft. May be called again for what a mod adds later.</summary>
    internal void Silence(Aircraft aircraft)
    {
        HashSet<Component> native = natives.GetOrCreateValue(aircraft);
        foreach (VaporEffect effect in aircraft.GetComponentsInChildren<VaporEffect>(true))
        {
            if (effect.emitters == null) continue;
            foreach (VaporEmitter emitter in effect.emitters)
                if (emitter?.particles != null) native.Add(emitter.particles);
            effect.emitters = effect.emitters.Where(Keep).ToArray();
        }

        foreach (MonoBehaviour part in aircraft.GetComponentsInChildren<MonoBehaviour>(true))
        {
            if (part == null) continue;
            Type type = part.GetType();
            if (type == typeof(VaporEffect) || type.Assembly == typeof(Others).Assembly) continue;
            if (type.FullName == "Eroge.J36.J36Presentation") Hide(Owned(part, "dorsal"), native);
            else if (DrawsVapour.IsMatch(type.Name) && !DoesMore.IsMatch(type.Name) && !IsCase(type)) Quiet(part, native);
        }
    }

    private bool IsCase(Type type) => cases.Any(one => one.Type == type.FullName);

    /// <summary>Trails that stay in the air are kept; what moves with the aircraft is the wing vapour and the shock cone.</summary>
    private static bool Keep(VaporEmitter emitter)
    {
        if (emitter?.particles == null || emitter.contrail || !(emitter.transonic || emitter.localSpace)) return true;
        emitter.particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        return false;
    }

    // A component that only moves the game's own emitters owns nothing to hide and goes on.
    private void Quiet(MonoBehaviour part, HashSet<Component> native)
    {
        if (!part.enabled || Hide(Owned(part, null), native) == 0) return;
        part.enabled = false;
        if (said.Add(part.GetType().FullName)) Plugin.Log.LogInfo($"Replaced: what {part.GetType().Name} draws");
    }

    private static int Hide(IEnumerable<Component> owned, HashSet<Component> native)
    {
        int hidden = 0;
        foreach (Component one in owned)
        {
            if (one == null || native.Contains(one)) continue;
            if (one is ParticleSystem particles)
            {
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                if (particles.GetComponent<ParticleSystemRenderer>() is { } drawn && drawn != null) drawn.enabled = false;
            }
            else ((Renderer)one).enabled = false;
            hidden++;
        }
        return hidden;
    }

    /// <summary>The particle systems and renderers that a component keeps in its fields, or in the one field named.</summary>
    private static IEnumerable<Component> Owned(MonoBehaviour owner, string only)
    {
        for (Type type = owner.GetType(); type != null && type != typeof(MonoBehaviour); type = type.BaseType)
            foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            {
                if (only != null && field.Name != only) continue;
                object value = field.GetValue(owner);
                if (Drawn(value)) yield return (Component)value;
                else if (value is IEnumerable many and not string and not Transform)
                    foreach (object one in many)
                        if (Drawn(one)) yield return (Component)one;
            }
    }

    private static bool Drawn(object value) => value is ParticleSystem or TrailRenderer or LineRenderer or MeshRenderer or ParticleSystemRenderer;
}
