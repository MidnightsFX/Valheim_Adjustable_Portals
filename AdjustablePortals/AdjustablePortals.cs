using AdjustablePortals.modules;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using Jotunn.Entities;
using Jotunn.Managers;
using Jotunn.Utils;
using System.Reflection;

namespace AdjustablePortals
{
    [BepInPlugin(PluginGUID, PluginName, PluginVersion)]
    [BepInDependency(Jotunn.Main.ModGuid)]
    [NetworkCompatibility(CompatibilityLevel.EveryoneMustHaveMod, VersionStrictness.Minor)]
    // Chooses portal destinations itself, and both would take over the same portal trigger.
    [BepInIncompatibility("org.bepinex.plugins.targetportal")]
    [BepInDependency(Compatibility.BackpacksGUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(ClansPortals.ClansGUID, BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency(AdvancedPortals.AdvancedPortalsGUID, BepInDependency.DependencyFlags.SoftDependency)]
    internal class AdjustablePortals : BaseUnityPlugin
    {
        public const string PluginGUID = "MidnightsFX.AdjustablePortals";
        public const string PluginName = "AdjustablePortals";
        public const string PluginVersion = "0.10.0";
        internal static Harmony Harmony = new Harmony(PluginGUID);

        // Set in Awake, not here: a static initialiser can run before BepInEx has registered this plugin, and Jotunn
        // then attributes the whole mod - its RPC names included - to Jotunn itself for the rest of the session.
        public static CustomLocalization Localization;
        internal static ManualLogSource Log;
        // Held so modules without a MonoBehaviour of their own have somewhere to run a
        // coroutine that has to outlive the frame it was started on.
        internal static AdjustablePortals Instance;

        public void Awake() {
            Localization = LocalizationManager.Instance.GetLocalization();
            Log = this.Logger;
            Instance = this;
            new ValConfig(Config);
            TeleportItems.SetupTeleportLists();
            Compatibility.CheckModCompat();
            Assembly assembly = Assembly.GetExecutingAssembly();
            Harmony.PatchAll(assembly);
            Compatibility.BackpacksCompat();
        }

        public void Update() {
            Compatibility.RefreshStaleBackpacks();
            PortalTargeting.Update();
            ActivationRequirements.NearbyPieceCounts.Update();
            ActivationRequirements.PortalFuel.Update();
        }
    }
}