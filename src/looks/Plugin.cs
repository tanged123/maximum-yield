using System;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Bootstrap;
using BepInEx.Logging;
using HarmonyLib;
using Looks.B52j;
using Looks.Bombers;
using Looks.ErogeWeapons;
using Looks.F4e;
using Looks.F4j;
using Looks.Fq20an;
using Looks.J36;
using Looks.Jets;
using Looks.Kr44;
using Looks.Models;
using Looks.P220;
using Looks.Pilot;
using Looks.Poeing;
using Looks.Su25;
using Looks.Undertow;
using Looks.Variants;
using Looks.Varun;
using MaximumYield.Shared;

namespace Looks;

/// <summary>New shapes and paint for the pack's modded aircraft, weapons and vehicles. The mods' own files are not touched.</summary>
[BepInPlugin(Guid, "Looks", "1.5.16")]
[BepInDependency("com.nikkorap.blueprinter")]
// Looks load after the mods they change, and after the earlier plugins that they replace, to notice them.
[BepInDependency(StratofortressLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(JetLook.LancerId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(JetLook.AdlerId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(JetLook.ScarfaceId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(RevenantLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(PoeingLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(ErogeWeaponsLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(UndertowLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(FrogfootLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(HotAirLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(FlatNozzleLook.FelonId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(JammerLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(JumpJetLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(TwinSeatLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(DroneNoseLook.ModId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Superplanes.WyvernId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Superplanes.NosferatuId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(Superplanes.MorganId, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(StratofortressLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(BomberLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(JetLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(RevenantLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(YulongLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(PoeingLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(ErogeWeaponsLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(ModelsLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(UndertowLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(PrimroseLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency(FrogfootLook.Before, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    internal const string Guid = "tanged123.looks";

    internal static ManualLogSource Log;

    /// <summary>For the patches that several looks use together. They stay when one of these looks can't start.</summary>
    internal static readonly Harmony Shared = new Harmony(Guid);

    /// <summary>Every look there is. A new one needs a class, a line here, and its folder in data/.</summary>
    internal static Look[] All() => new Look[]
    {
        new StratofortressLook(),
        BomberLook.Centurion(), BomberLook.Praetor(), BomberLook.Trident(),
        JetLook.Lancer(), JetLook.Adler(), JetLook.Scarface(),
        new RevenantLook(),
        new YulongLook(),
        new DroneNoseLook(),
        new PoeingLook(),
        new PrimroseLook(),
        new FrogfootLook(),
        new VarunLook(),
        new ErogeWeaponsLook(),
        new ModelsLook(),
        new UndertowLook(),
        new PilotLook(),
        new HotAirLook(),
        new SeaFulcrumLook(), new SubHunterLook(), new NavyPhantomLook(), FlatNozzleLook.Felon(), FlatNozzleLook.Lancer(), new JammerLook(), new GunshipLook(), new JumpJetLook(), new TwinSeatLook(),
    };

    private void Awake()
    {
        Log = Logger;
        Look[] all = All();
        FreeViewedLiveries();
        Switch.Read(Config, all.SelectMany(look => look.Switches));
        string data = Path.Combine(Path.GetDirectoryName(Info.Location), "data");
        Look[] started = all.Where(look => Starter.Begin(look, data, CodeOf)).ToArray();
        Logger.LogInfo($"New looks for: {string.Join(", ", started.Select(look => look.Name))}");
        Starter.Follow(started, () => MissionLoading.Prepare(Shared, Starter.Steps(started), line => Logger.LogInfo("Looks " + line),
            problem => Logger.LogWarning($"The first aircraft take longer: {problem}")));
    }

    private static void FreeViewedLiveries()
    {
        void Stay(Exception problem) => Log.LogWarning($"The liveries seen in the encyclopedia stay in memory: {problem}");
        try
        {
            EncyclopediaVisit.Install(Shared, Pictures.Remember, () =>
            {
                LiveryPaint.LetGo();
                int gone = Pictures.LetGo();
                Log.LogInfo($"Left the encyclopedia: let go of {gone} pictures, {Pictures.Count} stay");
            }, Stay);
        }
        catch (Exception problem)
        {
            Stay(problem);
        }
    }

    internal static Assembly CodeOf(string plugin) =>
        Chainloader.PluginInfos.TryGetValue(plugin, out PluginInfo info) && info.Instance != null ? info.Instance.GetType().Assembly : null;
}
