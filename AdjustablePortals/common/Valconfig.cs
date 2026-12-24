using AdjustablePortals.modules;
using BepInEx;
using BepInEx.Configuration;
using Jotunn.Entities;
using Jotunn.Managers;
using Jotunn.Utils;
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AdjustablePortals {
    internal class ValConfig {
        public static ConfigFile cfg;
        public static ConfigEntry<bool> EnableDebugMode;

        public static ConfigEntry<float> PortalPieceActivationDistance;
        public static ConfigEntry<int> PortalNearbyPiecesForActivation;
        public static ConfigEntry<string> DefeatedEikthyrAllowedItems;
        public static ConfigEntry<string> DefeatedElderAllowedItems;
        public static ConfigEntry<string> DefeatedBonemassAllowedItems;
        public static ConfigEntry<string> DefeatedModerAllowItems;
        public static ConfigEntry<string> DefeatedYagluthAllowItems;
        public static ConfigEntry<string> DefeatedQueenAllowItems;
        public static ConfigEntry<string> DefeatedFaderAllowItems;
        public static ConfigEntry<string> DefeatedFrozenKingAllowItems;
        public static ConfigEntry<string> NonTeleportableItems;
        public static ConfigEntry<bool> EnablePortalProgression;
        public static ConfigEntry<bool> UsePrivateKeys;
        public static ConfigEntry<bool> EnablePortalPieceRequirements;
        public static ConfigEntry<bool> EnablePortalRequireFuel;
        public static ConfigEntry<int> PortalFuelUsagesPerBatch;
        public static ConfigEntry<int> PortalFuelBatchSize;
        public static ConfigEntry<string> PortalFuelPrefab;
        public static ConfigEntry<bool> BossFightsElsewhereBlockPortals;
        public static ConfigEntry<bool> EnableTeleportMounts;
        public static ConfigEntry<bool> EnableTeleportTames;
        public static ConfigEntry<float> TeleportTamesRadius;
        public static ConfigEntry<int> TeleportTamesMaxCount;
        public static ConfigEntry<bool> TeleportTamesRequireFollowing;
        public static ConfigEntry<bool> EnableTeleportCarts;
        public static ConfigEntry<bool> ReattachCartAfterTeleport;
        public static ConfigEntry<PortalTargeting.TargetingMode> PortalTargetingMode;
        public static ConfigEntry<bool> EnablePrivatePortals;


        public ValConfig(ConfigFile cf) {
            // ensure all the config values are created
            cfg = cf;
            cfg.SaveOnConfigSet = true;
            CreateConfigValues(cf);
            Logger.setDebugLogging(EnableDebugMode.Value);
            SetupMainFileWatcher();
            SynchronizationManager.OnConfigurationSynchronized += OnConfigurationSynchronized;
        }

        // Jotunn puts every server-controlled setting back to its default the moment a client joins,
        // and only the server's values arriving undoes that. Nothing else in the log says at Info
        // whether they did, which is exactly the question when a client is found running on defaults.
        // Also fires on the server and on an admin's client when the admin pushes a change.
        private static void OnConfigurationSynchronized(object sender, ConfigurationSynchronizationEventArgs e) {
            if (e.UpdatedPluginGUIDs == null || e.UpdatedPluginGUIDs.Contains(AdjustablePortals.PluginGUID) == false) {
                return;
            }
            Logger.LogInfo($"Server configuration applied ({(e.InitialSynchronization ? "on join" : "update")}). " +
                $"Nearby pieces required: {(EnablePortalPieceRequirements.Value ? PortalNearbyPiecesForActivation.Value.ToString() : "off")}, " +
                $"fuel required: {EnablePortalRequireFuel.Value}, item progression: {EnablePortalProgression.Value}, private keys: {UsePrivateKeys.Value}, " +
                $"portal targeting: {PortalTargetingMode.Value}, private portals: {EnablePrivatePortals.Value}, boss fights elsewhere block portals: {BossFightsElsewhereBlockPortals.Value}.");
        }

        private void CreateConfigValues(ConfigFile Config) {
            // Debugmode
            EnableDebugMode = Config.Bind("Client config", "EnableDebugMode", false,
                new ConfigDescription("Enables Debug logging.",
                null,
                new ConfigurationManagerAttributes { IsAdvanced = true }));
            EnableDebugMode.SettingChanged += Logger.enableDebugLogging;

            EnablePortalPieceRequirements = BindServerConfig("PortalActivation", "EnablePortalPieceRequirements", true, "When enabled, portals require a set number of building pieces around them in order to activate");
            PortalNearbyPiecesForActivation = BindServerConfig("PortalActivation", "PortalNearbyPiecesForActivation", 300, "The number of building pieces required nearby in order for a portal to be activated.", false, 0, 10000);
            PortalPieceActivationDistance = BindServerConfig("PortalActivation", "PortalPieceActivationDistance", 100f, "The distance that will be checked for nearby building pieces to meet the required structures nearby.");
            PortalPieceActivationDistance.SettingChanged += ActivationRequirements.NearbyPieceCounts.RadiusChanged;

            EnablePortalRequireFuel = BindServerConfig("PortalActivation", "EnablePortalRequireFuel", false, "When enabled, portals require a fuel item to teleport users");
            PortalFuelUsagesPerBatch = BindServerConfig("PortalActivation", "PortalFuelUsagesPerBatch", 20, "The number of usages that one batch of the fuel type provides");
            PortalFuelBatchSize = BindServerConfig("PortalActivation", "PortalFuelBatchSize", 1, "The number of the portal fuel required for activation.");
            PortalFuelPrefab = BindServerConfig("PortalActivation", "PortalFuelPrefab", "SurtlingCore", "The prefab name that will be used for the portal costs.");

            BossFightsElsewhereBlockPortals = BindServerConfig("PortalActivation", "BossFightsElsewhereBlockPortals", false,
                "Only matters in worlds with the world modifier that turns off portals during boss fights. Players near a boss that is fighting can never use a portal there. " +
                "When enabled, a boss fighting anywhere in the world also blocks every other portal, for every player, as the game does. " +
                "When disabled, players away from the fight can still travel.");

            EnableTeleportMounts = BindServerConfig("PortalCompanions", "EnableTeleportMounts", true, "When enabled, a player riding a mount into a portal takes the mount with them and is put back in the saddle on arrival.");
            EnableTeleportTames = BindServerConfig("PortalCompanions", "EnableTeleportTames", true, "When enabled, tamed creatures near the portal travel with the player to the destination.");
            TeleportTamesRadius = BindServerConfig("PortalCompanions", "TeleportTamesRadius", 5f, "The distance around the portal that tamed creatures are collected from.", false, 0f, 50f);
            TeleportTamesMaxCount = BindServerConfig("PortalCompanions", "TeleportTamesMaxCount", 5, "The most tamed creatures that one teleport will take along. The closest to the portal go first.", false, 0, 50);
            TeleportTamesRequireFollowing = BindServerConfig("PortalCompanions", "TeleportTamesRequireFollowing", true, "When enabled, only tames that have been told to follow the teleporting player travel with them. Turn this off to take every tame standing near the portal, penned livestock included.");
            EnableTeleportCarts = BindServerConfig("PortalCompanions", "EnableTeleportCarts", true, "When enabled, a cart the player is pulling travels with them. The cart may only hold items that the player themselves could teleport with, and blocks the teleport otherwise.");
            ReattachCartAfterTeleport = BindServerConfig("PortalCompanions", "ReattachCartAfterTeleport", true, "When enabled, a cart that travelled through a portal is hitched back up on arrival instead of being left loose at the destination.", null, true);

            PortalTargetingMode = BindServerConfig("PortalTargeting", "PortalTargetingMode", PortalTargeting.TargetingMode.Vanilla,
                "How a player chooses where a portal sends them. Vanilla: portals connect to the portal with the same name. " +
                "SelectFromList: stepping into a portal opens a list of every other portal to pick from. " +
                "SelectOnMap: stepping into a portal opens the map with every other portal marked on it - when the map is disabled this uses SelectInSpace instead. " +
                "SelectInSpace: stepping into a portal shows every other portal at its rough position against a starfield rather than the map, so it works without a map. " +
                "In every mode but Vanilla, a portal is only offered as a destination once it has the nearby building pieces it needs to activate itself.");
            PortalTargetingMode.SettingChanged += PortalTargeting.TargetingModeChanged;

            EnablePrivatePortals = BindServerConfig("PrivatePortals", "EnablePrivatePortals", false, "When enabled, players can make a portal they built private in its naming window, so that only they can use, rename or take it down. When disabled, private portals are open to everyone, and stay marked for when this is turned back on.");


            EnablePortalProgression = BindServerConfig("PortalProgression", "EnablePortalProgression", true, "When enabled, the items listed below may be taken through portals once their boss is defeated. Turn this off to keep the game's usual item restrictions. NonTeleportableItems applies either way.");
            EnablePortalProgression.SettingChanged += TeleportItems.ProgressionSettingChanged;
            UsePrivateKeys = BindServerConfig("PortalProgression", "UsePrivateKeys", false, "When enabled, the items below unlock for each player by the bosses that player has helped defeat, instead of by the bosses defeated anywhere in the world. Every player who landed a hit on a boss is credited with it when it dies.");
            UsePrivateKeys.SettingChanged += TeleportItems.ProgressionSettingChanged;
            DefeatedEikthyrAllowedItems = BindServerConfig("PortalProgression", "DefeatedEikthyrAllowedItems", "", "Comma seperated list of prefab items that will be allowed to teleported once Eikthyr is defeated.");
            DefeatedEikthyrAllowedItems.SettingChanged += TeleportItems.EikthyrAllowedTeleportsChanged;
            DefeatedElderAllowedItems = BindServerConfig("PortalProgression", "DefeatedElderAllowedItems", "", "Comma seperated list of prefab items that will be allowed to be teleported once The Elder is defeated.");
            DefeatedElderAllowedItems.SettingChanged += TeleportItems.ElderAllowedTeleportsChanged;
            DefeatedBonemassAllowedItems = BindServerConfig("PortalProgression", "DefeatedBonemassAllowedItems", "Bronze,Copper,Tin,CopperOre,TinOre,BronzeScrap,CopperScrap", "Comma seperated list of prefab items that will be allowed to be teleported once Bonemass is defeated.");
            DefeatedBonemassAllowedItems.SettingChanged += TeleportItems.BonemassAllowedTeleportsChanged;
            DefeatedModerAllowItems = BindServerConfig("PortalProgression", "DefeatedModerAllowItems", "Iron,IronOre,Ironpit,IronScrap,chest_hildir1,chest_hildir2,chest_hildir3", "Comma seperated list of prefab items that will be allowed to be teleported once Moder is defeated.");
            DefeatedModerAllowItems.SettingChanged += TeleportItems.ModerAllowedTeleportsChanged;
            DefeatedYagluthAllowItems = BindServerConfig("PortalProgression", "DefeatedYagluthAllowItems", "Silver,SilverOre,DragonEgg", "Comma seperated list of prefab items that will be allowed to be teleported once Yagluth is defeated.");
            DefeatedYagluthAllowItems.SettingChanged += TeleportItems.YagluthAllowedTeleportsChanged;
            DefeatedQueenAllowItems = BindServerConfig("PortalProgression", "DefeatedQueenAllowItems", "MechanicalSpring,BlackMetal,BlackMetalScrap", "Comma seperated list of prefab items that will be allowed to be teleported once The Seeker Queen is defeated.");
            DefeatedQueenAllowItems.SettingChanged += TeleportItems.QueenAllowedTeleportsChanged;
            DefeatedFaderAllowItems = BindServerConfig("PortalProgression", "DefeatedFaderAllowItems", "DvergrNeedle", "Comma seperated list of prefab items that will be allowed to be teleported once Fader is defeated.");
            DefeatedFaderAllowItems.SettingChanged += TeleportItems.FaderAllowedTeleportsChanged;
            DefeatedFrozenKingAllowItems = BindServerConfig("PortalProgression", "DefeatedFrozenKingAllowItems", "GoldOre", "Comma seperated list of prefab items that will be allowed to be teleported once the Deep North's final boss is defeated, in its last phase.");
            DefeatedFrozenKingAllowItems.SettingChanged += TeleportItems.FrozenKingAllowedTeleportsChanged;
            NonTeleportableItems = BindServerConfig("PortalProgression", "NonTeleportableItems", "", "Comma seperated list of prefab items that may never be teleported, whatever bosses have been defeated. This applies everywhere, including portals and world settings that would otherwise let every item through.");
            NonTeleportableItems.SettingChanged += TeleportItems.NonTeleportableItemsChanged;
        }





        // Held statically so the watcher is not collected while the game is running.
        private static FileSystemWatcher configWatcher;

        internal static void SetupMainFileWatcher() {
            // Setup a file watcher to detect changes to the config file
            configWatcher = new FileSystemWatcher();
            configWatcher.NotifyFilter = NotifyFilters.LastWrite;
            configWatcher.Path = Path.GetDirectoryName(cfg.ConfigFilePath);
            // Ignore changes to other files
            configWatcher.Filter = Path.GetFileName(cfg.ConfigFilePath);
            configWatcher.Changed += OnConfigFileChanged;
            configWatcher.SynchronizingObject = ThreadingHelper.SynchronizingObject;
            configWatcher.EnableRaisingEvents = true;
        }

        private static void OnConfigFileChanged(object sender, FileSystemEventArgs e) {
            // We only want the config changes being allowed if this is a server (ie in game in a hosted world or dedicated ideally)
            // ZNet does not exist at the main menu, where the file can still be edited.
            if (ZNet.instance == null || ZNet.instance.IsServer() == false) {
                return;
            }
            // Handle the config file change event
            Logger.LogInfo("Configuration file has been changed, reloading settings.");
            cfg.Reload();
        }

        /// <summary>
        /// Binds a server configuration entry for a list of strings with the specified category, key, default value,
        /// and description. This config will be server authoratative, editable by admins.
        /// </summary>
        /// <param name="catagory">The category under which the configuration entry is grouped. Cannot be null or empty.</param>
        /// <param name="key">The unique key identifying the configuration entry within the specified category. Cannot be null or empty.</param>
        /// <param name="value">The default list of strings to use for the configuration entry if no value is set.</param>
        /// <param name="description">A description of the configuration entry, used for documentation and display purposes.</param>
        /// <param name="advanced">Indicates whether the configuration entry is considered advanced. If <see langword="true"/>, the entry may
        /// be hidden from standard configuration views.</param>
        /// <returns>A <see cref="ConfigEntry{List{string}}"/> representing the bound server configuration entry.</returns>
        public static ConfigEntry<List<string>> BindServerConfig(string catagory, string key, List<string> value, string description, bool advanced = false) {
            return cfg.Bind(catagory, key, value,
                new ConfigDescription(description,
                null,
                new ConfigurationManagerAttributes { IsAdminOnly = true, IsAdvanced = advanced })
                );
        }

        /// <summary>
        /// Helper to bind configs for float types
        /// </summary>
        /// <param name="config_file"></param>
        /// <param name="catagory"></param>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <param name="description"></param>
        /// <param name="advanced"></param>
        /// <param name="valmin"></param>
        /// <param name="valmax"></param>
        /// <returns></returns>
        public static ConfigEntry<float[]> BindServerConfig(string catagory, string key, float[] value, string description, bool advanced = false, float valmin = 0, float valmax = 150) {
            return cfg.Bind(catagory, key, value,
                new ConfigDescription(description,
                new AcceptableValueRange<float>(valmin, valmax),
                new ConfigurationManagerAttributes { IsAdminOnly = true, IsAdvanced = advanced })
                );
        }

        /// <summary>
        ///  Helper to bind configs for bool types
        /// </summary>
        /// <param name="config_file"></param>
        /// <param name="catagory"></param>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <param name="description"></param>
        /// <param name="acceptableValues"></param>>
        /// <param name="advanced"></param>
        /// <returns></returns>
        public static ConfigEntry<bool> BindServerConfig(string catagory, string key, bool value, string description, AcceptableValueBase acceptableValues = null, bool advanced = false) {
            return cfg.Bind(catagory, key, value,
                new ConfigDescription(description,
                    acceptableValues,
                new ConfigurationManagerAttributes { IsAdminOnly = true, IsAdvanced = advanced })
                );
        }

        /// <summary>
        /// Helper to bind configs for int types
        /// </summary>
        /// <param name="config_file"></param>
        /// <param name="catagory"></param>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <param name="description"></param>
        /// <param name="advanced"></param>
        /// <param name="valmin"></param>
        /// <param name="valmax"></param>
        /// <returns></returns>
        public static ConfigEntry<int> BindServerConfig(string catagory, string key, int value, string description, bool advanced = false, int valmin = 0, int valmax = 150) {
            return cfg.Bind(catagory, key, value,
                new ConfigDescription(description,
                new AcceptableValueRange<int>(valmin, valmax),
                new ConfigurationManagerAttributes { IsAdminOnly = true, IsAdvanced = advanced })
                );
        }

        /// <summary>
        /// Helper to bind configs for float types
        /// </summary>
        /// <param name="config_file"></param>
        /// <param name="catagory"></param>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <param name="description"></param>
        /// <param name="advanced"></param>
        /// <param name="valmin"></param>
        /// <param name="valmax"></param>
        /// <returns></returns>
        public static ConfigEntry<float> BindServerConfig(string catagory, string key, float value, string description, bool advanced = false, float valmin = 0, float valmax = 150) {
            return cfg.Bind(catagory, key, value,
                new ConfigDescription(description,
                new AcceptableValueRange<float>(valmin, valmax),
                new ConfigurationManagerAttributes { IsAdminOnly = true, IsAdvanced = advanced })
                );
        }

        /// <summary>
        /// Helper to bind configs for enum types. ConfigurationManager shows these as a dropdown of the enum's names.
        /// </summary>
        public static ConfigEntry<T> BindServerConfig<T>(string catagory, string key, T value, string description, bool advanced = false) where T : struct, Enum {
            return cfg.Bind(catagory, key, value,
                new ConfigDescription(description,
                null,
                new ConfigurationManagerAttributes { IsAdminOnly = true, IsAdvanced = advanced })
                );
        }

        /// <summary>
        /// Helper to bind configs for strings
        /// </summary>
        /// <param name="config_file"></param>
        /// <param name="catagory"></param>
        /// <param name="key"></param>
        /// <param name="value"></param>
        /// <param name="description"></param>
        /// <param name="advanced"></param>
        /// <returns></returns>
        public static ConfigEntry<string> BindServerConfig(string catagory, string key, string value, string description, AcceptableValueList<string> acceptableValues = null, bool advanced = false) {
            return cfg.Bind(catagory, key, value,
                new ConfigDescription(
                    description,
                    acceptableValues,
                new ConfigurationManagerAttributes { IsAdminOnly = true, IsAdvanced = advanced })
                );
        }
    }
}
