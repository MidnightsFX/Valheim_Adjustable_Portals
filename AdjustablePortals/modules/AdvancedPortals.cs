using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace AdjustablePortals.modules {

    /// <summary>
    /// The portals of RandyKnapp's Advanced Portals, each of which lets its own list of items through.
    /// Without that mod no portal is one of them.
    /// </summary>
    /// <remarks>
    /// Advanced Portals only knows which portal is being asked about while TeleportWorld.Teleport or
    /// UpdatePortal runs, and allows an inventory only when its list covers everything in it. This
    /// covers the checks made outside those two, and items split between its list and boss progression.
    /// </remarks>
    internal static class AdvancedPortals {

        internal const string AdvancedPortalsGUID = "randyknapp.mods.advancedportals";

        private static Type portalType = null;
        private static FieldInfo allowedItems = null;
        private static FieldInfo allowEverything = null;
        private static FieldInfo currentPortal = null;
        private static bool available = false;

        internal static void Bind(BepInEx.BaseUnityPlugin plugin) {
            Assembly assembly = plugin.GetType().Assembly;
            portalType = assembly.GetType("AdvancedPortals.AdvancedPortal");
            Type patches = assembly.GetType("AdvancedPortals.Teleport_Patch");
            allowedItems = portalType != null ? AccessTools.Field(portalType, "AllowedItems") : null;
            allowEverything = portalType != null ? AccessTools.Field(portalType, "AllowEverything") : null;
            currentPortal = patches != null ? AccessTools.Field(patches, "CurrentAdvancedPortal") : null;
            available = allowedItems?.FieldType == typeof(List<string>) && allowEverything?.FieldType == typeof(bool) &&
                currentPortal != null && currentPortal.IsStatic && currentPortal.FieldType == portalType;
            if (available) {
                Logger.LogInfo("Advanced Portals detected, its portals' allowed items are supported.");
            } else {
                Logger.LogWarning("This version of Advanced Portals is not supported - its portals' allowed items may not apply to carts, portal fuel or chosen destinations.");
            }
        }

        /// <summary>
        /// The advanced portal Advanced Portals is judging items for right now, or null.
        /// </summary>
        internal static Component Current {
            get { return available ? (Component)currentPortal.GetValue(null) : null; }
        }

        /// <summary>
        /// The advanced half of <paramref name="portal"/>, or null for any other portal.
        /// </summary>
        internal static Component Of(TeleportWorld portal) {
            return available ? portal.GetComponent(portalType) : null;
        }

        /// <summary>
        /// Whether <paramref name="advancedPortal"/>, which may be null, lets the item through by its
        /// own rules.
        /// </summary>
        internal static bool Allows(Component advancedPortal, ItemDrop.ItemData item) {
            if (advancedPortal == null || TeleportItems.IsItemBlocked(item)) {
                return false;
            }
            if ((bool)allowEverything.GetValue(advancedPortal)) {
                return true;
            }
            return item.m_dropPrefab != null && ((List<string>)allowedItems.GetValue(advancedPortal)).Contains(item.m_dropPrefab.name);
        }

        /// <summary>
        /// Player.IsTeleportable as it would answer inside <paramref name="portal"/>'s own Teleport.
        /// </summary>
        internal static bool IsTeleportable(Player player, TeleportWorld portal) {
            if (available == false) {
                return player.IsTeleportable(portal.m_allowAllItems);
            }
            object previous = currentPortal.GetValue(null);
            currentPortal.SetValue(null, Of(portal));
            try {
                return player.IsTeleportable(portal.m_allowAllItems);
            } finally {
                currentPortal.SetValue(null, previous);
            }
        }
    }
}
