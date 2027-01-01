using BepInEx;
using BepInEx.Logging;
using HarmonyLib;

namespace MacmillanCompat;

/// <summary>
/// Lets the Macmillan-Albastru-Electrice aircraft load next to SB-150 Praetor.
///
/// Both rewrite the single line-of-fire check and the single damage call in
/// <c>Laser.FixedUpdate</c>, and the line-of-fire check in <c>Turret.FixedUpdate</c>.
/// Each refuses to load when the other has already replaced the call it looks for, so with
/// Praetor installed most Macmillan plugins stop halfway through loading. The Jp.T Ground Units
/// Pack looks for the same line-of-fire checks and fails the same way, and so do Gunmageddon
/// and the Aerial Fleet after it.
///
/// This plugin loads after Praetor and before the Macmillan aircraft, takes Praetor's rewrites
/// out, and applies the same Praetor rules after everyone else's. See <see cref="LaserSites"/>.
/// <see cref="BulletPath"/> does the same for Gunmageddon's and the Macmillan aircraft's bullets.
/// It also applies the Poeing Pack's YAL-1 laser rules, which that pack skips when it finds the
/// damage call already replaced. See <see cref="YalRules"/>.
/// <see cref="ReceiverKey"/> takes a hotkey off the Su-47.
/// </summary>
[BepInPlugin(Guid, "Macmillan Compat", "1.6.0")]
[BepInDependency(PraetorGuid, BepInDependency.DependencyFlags.SoftDependency)]
public sealed class Plugin : BaseUnityPlugin
{
    // BepInEx loads plugins in GUID order. This one has to come right after Praetor, because the Macmillan
    // aircraft ("local.*") and the Jp.T Ground Units Pack ("br.jpt.*", before 0.1.8 "br.japensou.*") stop
    // loading, and break every later patch of the same method, when they find the game's own line-of-fire
    // check already replaced.
    public const string Guid = "baanish.praetor.compat";
    private const string PraetorGuid = "baanish.praetor";

    internal static ManualLogSource Log = null!;

    private bool ready;

    private void Awake()
    {
        Log = Logger;
        if (!BepInEx.Bootstrap.Chainloader.PluginInfos.ContainsKey(PraetorGuid))
        {
            Log.LogInfo("Praetor is not installed, nothing to do.");
            return;
        }
        if (!PraetorRules.TryBind(out var missing))
        {
            Log.LogError($"This Praetor version has no {missing}. Macmillan aircraft may fail to load.");
            return;
        }
        LaserSites.TakeOver(new Harmony(Guid));
        BulletPath.Install(new Harmony(Guid));
        ready = true;
    }

    // Unity calls this once every plugin has loaded.
    private void Start()
    {
        ReceiverKey.Remove(new Harmony(Guid));
        if (!ready) return;
        try
        {
            BulletPath.AddRailgun(new Harmony(Guid));
        }
        catch (System.Exception e)
        {
            Log.LogError($"Gunmageddon's largest railgun fires like an ordinary gun: {e}");
        }
    }
}
