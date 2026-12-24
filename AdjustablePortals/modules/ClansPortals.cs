using System;
using System.Reflection;

namespace AdjustablePortals.modules {

    /// <summary>
    /// Guild portals, which belong to the Clans mod, reached through its Clans.API. Without Clans, or
    /// with one too old to have them, no portal is a guild's.
    /// </summary>
    /// <remarks>
    /// Clans enforces its own portals everywhere but on the trips PortalTargeting makes, which never
    /// reach TeleportWorld.Teleport. What it hands over is the switch: while private portals are on,
    /// PortalAccessBox offers all three kinds in the naming window.
    /// </remarks>
    internal static class ClansPortals {

        internal const string ClansGUID = "MidnightsFX.Clans";

        private static Func<string> getLocalAccountId = null;
        private static Func<long, string> getAccountIdOfPeer = null;
        private static Func<string, long> getClanIdOf = null;
        private static Func<ZDO, long> getPortalClanId = null;
        private static Func<ZDO, string, bool> canUsePortal = null;
        private static Func<ZDO, string, bool> canChangePortal = null;
        private static Func<ZDO, string, bool> canClaimPortal = null;
        private static Func<ZDO, string, string> getPortalRefusal = null;
        private static Func<ZDO, long, bool> setPortalClan = null;
        private static bool available = false;

        internal static void Bind(BepInEx.BaseUnityPlugin clansPlugin) {
            Type api = clansPlugin.GetType().Assembly.GetType("Clans.API");
            Action<Func<bool>> handlePortalSwitch = null;
            available = Endpoint(api, "GetLocalAccountId", ref getLocalAccountId) &&
                Endpoint(api, "GetAccountIdOfPeer", ref getAccountIdOfPeer) &&
                Endpoint(api, "GetClanIdOf", ref getClanIdOf) &&
                Endpoint(api, "GetPortalClanId", ref getPortalClanId) &&
                Endpoint(api, "CanUsePortal", ref canUsePortal) &&
                Endpoint(api, "CanChangePortal", ref canChangePortal) &&
                Endpoint(api, "CanClaimPortal", ref canClaimPortal) &&
                Endpoint(api, "GetPortalRefusal", ref getPortalRefusal) &&
                Endpoint(api, "SetPortalClan", ref setPortalClan) &&
                Endpoint(api, "HandlePortalSwitch", ref handlePortalSwitch);
            if (available) {
                handlePortalSwitch(() => PrivatePortals.Enabled);
                Logger.LogInfo("Clans detected, its guild portals are supported.");
            }
        }

        private static bool Endpoint<T>(Type api, string name, ref T endpoint) where T : Delegate {
            Type[] parameters = Array.ConvertAll(typeof(T).GetMethod("Invoke").GetParameters(), p => p.ParameterType);
            MethodInfo method = api?.GetMethod(name, parameters);
            endpoint = method != null ? (T)Delegate.CreateDelegate(typeof(T), method, throwOnBindFailure: false) : null;
            return endpoint != null;
        }

        internal static string LocalAccount() {
            return available ? getLocalAccountId() : "";
        }

        internal static string AccountOfPeer(long peerId) {
            return available ? getAccountIdOfPeer(peerId) : "";
        }

        internal static bool IsGuilds(ZDO portal) {
            return available && getPortalClanId(portal) != 0L;
        }

        internal static bool MayUse(ZDO portal, string account) {
            return available == false || canUsePortal(portal, account);
        }

        internal static bool MayChange(ZDO portal, string account) {
            return available == false || canChangePortal(portal, account);
        }

        /// <summary>
        /// Whether the account may make the portal its own clan's.
        /// </summary>
        internal static bool MayClaim(ZDO portal, string account) {
            return available && canClaimPortal(portal, account);
        }

        /// <summary>
        /// What Clans tells the local player when it turns them away from the portal, or "".
        /// </summary>
        internal static string Refusal(ZDO portal) {
            return available ? getPortalRefusal(portal, getLocalAccountId()) : "";
        }

        /// <summary>
        /// Makes the portal the account's clan's, or no clan's. Server only.
        /// </summary>
        internal static void SetGuild(ZDO portal, bool guild, string account) {
            if (available) {
                setPortalClan(portal, guild ? getClanIdOf(account) : 0L);
            }
        }
    }
}
