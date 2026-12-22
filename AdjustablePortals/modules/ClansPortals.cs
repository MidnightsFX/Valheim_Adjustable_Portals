using System;
using System.Reflection;

namespace AdjustablePortals.modules {

    /// <summary>
    /// Who a portal lets through, for the destination pickers. Numbered as sent in the portal list.
    /// </summary>
    internal enum PortalAccess {
        Public = 0,
        Guild = 1,
        Private = 2,
    }

    /// <summary>
    /// Portal access as the Clans mod keeps it, read through its Clans.API. Without Clans, or with one
    /// too old to have portal access, every portal is public.
    /// </summary>
    /// <remarks>
    /// Clans refuses trips in TeleportWorld.Teleport, which picking a destination never reaches, so
    /// PortalTargeting asks about both ends itself.
    /// </remarks>
    internal static class ClansPortals {

        internal const string ClansGUID = "MidnightsFX.Clans";

        private static Func<string> getLocalAccountId = null;
        private static Func<long, string> getAccountIdOfPeer = null;
        private static Func<ZDO, string> getPortalAccess = null;
        private static Func<ZDO, string, bool> canUsePortal = null;
        private static Func<ZDO, string, string> getPortalRefusal = null;
        private static bool available = false;

        internal static void Bind(BepInEx.BaseUnityPlugin clansPlugin) {
            Type api = clansPlugin.GetType().Assembly.GetType("Clans.API");
            getLocalAccountId = Endpoint<Func<string>>(api, "GetLocalAccountId");
            getAccountIdOfPeer = Endpoint<Func<long, string>>(api, "GetAccountIdOfPeer", typeof(long));
            getPortalAccess = Endpoint<Func<ZDO, string>>(api, "GetPortalAccess", typeof(ZDO));
            canUsePortal = Endpoint<Func<ZDO, string, bool>>(api, "CanUsePortal", typeof(ZDO), typeof(string));
            getPortalRefusal = Endpoint<Func<ZDO, string, string>>(api, "GetPortalRefusal", typeof(ZDO), typeof(string));
            available = getLocalAccountId != null && getAccountIdOfPeer != null && getPortalAccess != null &&
                canUsePortal != null && getPortalRefusal != null;
            if (available) {
                Logger.LogInfo("Clans detected, choosing a destination will follow its portal access.");
            }
        }

        private static T Endpoint<T>(Type api, string name, params Type[] parameters) where T : Delegate {
            MethodInfo method = api != null ? api.GetMethod(name, parameters) : null;
            return method != null ? (T)Delegate.CreateDelegate(typeof(T), method, throwOnBindFailure: false) : null;
        }

        /// <summary>
        /// Whether the player on the other end of <paramref name="peerId"/> may use the portal. For the
        /// server, which knows every portal and every player's clan.
        /// </summary>
        internal static bool MayUse(ZDO portal, long peerId) {
            return available == false || canUsePortal(portal, getAccountIdOfPeer(peerId));
        }

        internal static PortalAccess AccessOf(ZDO portal) {
            return available && Enum.TryParse(getPortalAccess(portal), true, out PortalAccess access) ? access : PortalAccess.Public;
        }

        /// <summary>
        /// Whether the local player is turned away from the portal, and what Clans tells them.
        /// </summary>
        internal static bool Refuses(ZDO portal, out string reason) {
            reason = available ? getPortalRefusal(portal, getLocalAccountId()) : "";
            return reason.Length > 0;
        }
    }
}
