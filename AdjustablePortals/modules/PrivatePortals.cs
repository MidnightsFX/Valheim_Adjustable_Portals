using AdjustablePortals.ui;
using HarmonyLib;
using Splatform;
using System.Collections.Generic;
using UnityEngine;

namespace AdjustablePortals.modules {

    /// <summary>
    /// Who a portal lets through. Numbered as sent between players.
    /// </summary>
    internal enum PortalAccess {
        Public = 0,
        // Clans' own (ClansPortals).
        Guild = 1,
        Private = 2,
    }

    /// <summary>
    /// Lets a portal's builder keep it to themselves: only they can go through it, name it, change
    /// who can use it or take it down. Also the change between public, private and, with Clans, guild
    /// portals, which PortalAccessBox offers in the naming window.
    /// </summary>
    /// <remarks>
    /// Each client turns away its own player, and the server decides every change. A private portal
    /// is remembered by its builder's account as well as the character that built it, so all of one
    /// person's characters can use it.
    /// </remarks>
    internal static class PrivatePortals {

        /// <summary>
        /// Someone at a portal, as a client knows its own player or as the server knows a sender.
        /// </summary>
        internal class PortalUser {
            public long PlayerId;
            public string Name = "";
            public string Account = "";
            // Clans has its own account ids.
            public string ClansAccount = "";
        }

        private const string SetAccessRPC = "AJP_SetPortalAccess";
        private const string AccessSetRPC = "AJP_PortalAccessSet";
        // How far from the portal the sender may stand, with some room for a lagging position.
        private const float ChangeRange = 30f;

        private static readonly int PrivateHash = "AJP_Private".GetStableHashCode();
        private static readonly int OwnerHash = "AJP_PrivateOwner".GetStableHashCode();
        private static readonly int OwnerNameHash = "AJP_PrivateOwnerName".GetStableHashCode();

        internal static bool Enabled {
            get { return ValConfig.EnablePrivatePortals.Value; }
        }

        // A guild can claim a private portal while private portals are turned off. It stays the guild's
        // when they are turned back on.
        private static bool IsPrivate(ZDO portal) {
            return Enabled && portal.GetBool(PrivateHash) && ClansPortals.IsGuilds(portal) == false;
        }

        internal static PortalAccess AccessOf(ZDO portal) {
            if (IsPrivate(portal)) {
                return PortalAccess.Private;
            }
            return ClansPortals.IsGuilds(portal) ? PortalAccess.Guild : PortalAccess.Public;
        }

        private static bool IsBuilder(ZDO portal, PortalUser user) {
            long builder = portal.GetLong(ZDOVars.s_creator);
            if (builder != 0L && builder == user.PlayerId) {
                return true;
            }
            return IsPrivate(portal) && user.Account.Length > 0 && portal.GetString(OwnerHash) == user.Account;
        }

        internal static bool MayUse(ZDO portal, PortalUser user) {
            return (IsPrivate(portal) == false || IsBuilder(portal, user)) && ClansPortals.MayUse(portal, user.ClansAccount);
        }

        private static bool MaySwitch(ZDO portal, PortalUser user, PortalAccess access) {
            if ((IsPrivate(portal) && IsBuilder(portal, user) == false) || ClansPortals.MayChange(portal, user.ClansAccount) == false) {
                return false;
            }
            switch (access) {
                case PortalAccess.Public:
                    return true;
                case PortalAccess.Guild:
                    return ClansPortals.MayClaim(portal, user.ClansAccount);
                case PortalAccess.Private:
                    // Nobody else, or a stranger could shut the builder out of their own portal.
                    return IsBuilder(portal, user);
                default:
                    return false;
            }
        }

        /// <summary>
        /// What the local player may make of the portal, what it already is included.
        /// </summary>
        internal static List<PortalAccess> ChoicesFor(ZDO portal) {
            List<PortalAccess> choices = new List<PortalAccess>();
            if (Enabled && Player.m_localPlayer != null) {
                PortalUser user = LocalUser();
                PortalAccess now = AccessOf(portal);
                foreach (PortalAccess access in new[] { PortalAccess.Public, PortalAccess.Guild, PortalAccess.Private }) {
                    if (access == now || MaySwitch(portal, user, access)) {
                        choices.Add(access);
                    }
                }
            }
            return choices;
        }

        private static string LocalAccount() {
            return PlatformManager.DistributionPlatform.LocalUser.PlatformUserID.ToString();
        }

        private static PortalUser LocalUser() {
            return new PortalUser {
                PlayerId = Player.m_localPlayer.GetPlayerID(),
                Account = LocalAccount(),
                ClansAccount = ClansPortals.LocalAccount(),
            };
        }

        // The server fills its player list from the connections themselves, so the account is not the
        // client's word for it.
        private static string AccountOf(ZNet.PlayerInfo info) {
            return info.m_userInfo.m_id.IsValid ? info.m_userInfo.m_id.ToString() : "";
        }

        /// <summary>
        /// The player who sent a request, for the server. Someone without a character in the world yet
        /// comes back as nobody in particular.
        /// </summary>
        internal static PortalUser UserOf(long sender, out Vector3 position) {
            PortalUser user = new PortalUser { ClansAccount = ClansPortals.AccountOfPeer(sender) };
            position = Vector3.zero;
            foreach (ZNet.PlayerInfo info in ZNet.instance.GetPlayerList()) {
                ZDO character = info.m_characterID.UserID == sender ? ZDOMan.instance.GetZDO(info.m_characterID) : null;
                if (character != null) {
                    user.PlayerId = character.GetLong(ZDOVars.s_playerID);
                    user.Name = info.m_name;
                    user.Account = AccountOf(info);
                    position = character.GetPosition();
                    break;
                }
            }
            return user;
        }

        /// <summary>
        /// Whether the local player is turned away from the portal, by this mod or by Clans.
        /// </summary>
        internal static bool Refuses(ZDO portal, out string reason) {
            reason = IsPrivate(portal) && IsBuilder(portal, LocalUser()) == false ? Refusal(portal) : ClansPortals.Refusal(portal);
            return reason.Length > 0;
        }

        private static string Refusal(ZDO portal) {
            return $"Only {portal.GetString(OwnerNameHash)} can use this portal.";
        }

        // Turned away by this mod. Clans does the same for its own portals.
        private static bool ShutOut(ZDO portal) {
            return portal != null && Player.m_localPlayer != null && IsPrivate(portal) && IsBuilder(portal, LocalUser()) == false;
        }

        internal static ZDO ZdoOf(TeleportWorld portal) {
            return portal != null && portal.m_nview != null && portal.m_nview.IsValid() ? portal.m_nview.GetZDO() : null;
        }

        /// <summary>
        /// The end of the trip that is somebody else's private portal, or null. When the player picks
        /// the destination the linked portal is not where they are going, so only this end counts.
        /// </summary>
        private static ZDO Barrier(TeleportWorld portal) {
            ZDO near = ZdoOf(portal);
            if (near == null || ShutOut(near)) {
                return near;
            }
            if (PortalTargeting.IsActive) {
                return null;
            }
            ZDO far = ZDOMan.instance.GetZDO(near.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal));
            return ShutOut(far) ? far : null;
        }

        private static bool TurnAway(Humanoid player, ZDO portal) {
            player.Message(MessageHud.MessageType.Center, Refusal(portal));
            return false;
        }

        // Vanilla links any two portals with one name, so a stranger's "home" could take the place of
        // the builder's own.
        private static bool MayLink(ZDO a, ZDO b) {
            if (IsPrivate(a) == false && IsPrivate(b) == false) {
                return true;
            }
            long builder = a.GetLong(ZDOVars.s_creator);
            if (builder != 0L && builder == b.GetLong(ZDOVars.s_creator)) {
                return true;
            }
            string owner = a.GetString(OwnerHash);
            return IsPrivate(a) && IsPrivate(b) && owner.Length > 0 && owner == b.GetString(OwnerHash);
        }

        private static void RPC_SetAccess(long sender, ZDOID id, int wanted, string name) {
            if (ZNet.instance == null || ZNet.instance.IsServer() == false) {
                return;
            }
            PortalAccess access = (PortalAccess)wanted;
            ZDO portal = ZDOMan.instance.GetZDO(id);
            GameObject prefab = portal != null ? ZNetScene.instance.GetPrefab(portal.GetPrefab()) : null;
            PortalUser user = UserOf(sender, out Vector3 position);
            bool allowed = Enabled && prefab != null && prefab.GetComponent<TeleportWorld>() != null &&
                Vector3.Distance(position, portal.GetPosition()) <= ChangeRange && MaySwitch(portal, user, access);
            bool unlinked = allowed && SetAccess(portal, user, access);
            if (allowed && portal.GetString(ZDOVars.s_tag) != name) {
                Rename(portal, user, name);
            }
            ZRoutedRpc.instance.InvokeRoutedRPC(sender, AccessSetRPC, wanted, allowed, unlinked);
        }

        /// <summary>
        /// Returns whether that cost the portal its link. Vanilla finds both ends another within five
        /// seconds, when there is one.
        /// </summary>
        private static bool SetAccess(ZDO portal, PortalUser user, PortalAccess access) {
            bool linked = portal.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal) != ZDOID.None;
            ClansPortals.SetGuild(portal, access == PortalAccess.Guild, user.ClansAccount);
            portal.SetOwner(ZDOMan.GetSessionID());
            portal.Set(PrivateHash, access == PortalAccess.Private);
            if (access == PortalAccess.Private) {
                portal.Set(OwnerHash, user.Account);
                portal.Set(OwnerNameHash, user.Name.RemoveRichTextTags());
            }
            // Portals are saved apart from the rest of the world, and only a changed link marks them
            // for saving.
            ZDOMan.instance.SetDirtyPortals();
            ZDOMan.instance.ForceSendZDO(portal.m_uid);

            ZDO other = ZDOMan.instance.GetZDO(portal.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal));
            if (other != null && MayLink(portal, other) == false) {
                Unlink(portal, other);
            }
            Logger.LogInfo($"{user.Name} made the portal at {portal.GetPosition()} {access}.");
            return linked && portal.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal) == ZDOID.None;
        }

        // The name comes along with the access. Sent to the portal's owner on its own, as vanilla does,
        // it would be lost when the server takes the portal over to change the access.
        private static void Rename(ZDO portal, PortalUser user, string name) {
            ZDO other = ZDOMan.instance.GetZDO(portal.GetConnectionZDOID(ZDOExtraData.ConnectionType.Portal));
            if (other != null) {
                Unlink(portal, other);
            }
            portal.Set(ZDOVars.s_tag, name);
            portal.Set(ZDOVars.s_tagauthor, user.Account);
        }

        private static void Unlink(ZDO portal, ZDO other) {
            // A pair vanilla has only just made would be linked again on its next pass.
            Game.instance.ClearCurrentlyConnectingPortals();
            Game.instance.SetConnection(portal, ZDOID.None, true);
            Game.instance.SetConnection(other, ZDOID.None, true);
        }

        private static void RPC_AccessSet(long sender, int access, bool allowed, bool unlinked) {
            if (Player.m_localPlayer == null) {
                return;
            }
            string text = "You cannot change this portal.";
            if (allowed) {
                switch ((PortalAccess)access) {
                    case PortalAccess.Private:
                        text = "Only you can use this portal now.";
                        break;
                    case PortalAccess.Guild:
                        text = "Only your guild can use this portal now.";
                        break;
                    default:
                        text = "Anyone can use this portal now.";
                        break;
                }
            }
            if (unlinked) {
                text += "\nIt no longer links to the portal it led to, which someone else built.";
            }
            Player.m_localPlayer.Message(MessageHud.MessageType.Center, text);
        }

        [HarmonyPatch(typeof(Game), nameof(Game.Start))]
        private static class RegisterRPCs {
            private static void Postfix() {
                ZRoutedRpc.instance.Register<ZDOID, int, string>(SetAccessRPC, RPC_SetAccess);
                ZRoutedRpc.instance.Register<int, bool, bool>(AccessSetRPC, RPC_AccessSet);
            }
        }

        [HarmonyPatch(typeof(Game), nameof(Game.FindRandomUnconnectedPortal))]
        private static class LinkOnlyWithin {
            private static void Prefix(ref List<ZDO> portals, ZDO skip) {
                if (Enabled) {
                    portals = portals.FindAll(portal => MayLink(skip, portal));
                }
            }
        }

        [HarmonyPatch(typeof(TeleportWorld))]
        private static class PortalPatches {

            [HarmonyPatch(nameof(TeleportWorld.GetHoverText))]
            [HarmonyPostfix]
            private static void Describe(TeleportWorld __instance, ref string __result) {
                ZDO portal = ZdoOf(__instance);
                if (Enabled == false || portal == null || Player.m_localPlayer == null) {
                    return;
                }
                PortalAccess access = AccessOf(portal);
                if (access == PortalAccess.Private) {
                    bool mine = IsBuilder(portal, LocalUser());
                    if (mine == false) {
                        string rename = "\n" + Localization.instance.Localize("[<color=yellow><b>$KEY_Use</b></color>] $piece_portal_settag");
                        __result = __result.Replace(rename, "");
                    }
                    __result += $"\n<color=#B4B4B4>Private: only {(mine ? "you" : portal.GetString(OwnerNameHash))} can use it</color>";
                } else if (access == PortalAccess.Public) {
                    __result += "\n<color=#B4B4B4>Public: anyone can use and change it</color>";
                }
            }

            [HarmonyPatch(nameof(TeleportWorld.Interact))]
            [HarmonyPrefix]
            private static bool KeepShut(TeleportWorld __instance, Humanoid human, bool hold, ref bool __result) {
                ZDO portal = ZdoOf(__instance);
                // A ward turns strangers away first, with vanilla's own message.
                if (hold || human != Player.m_localPlayer || ShutOut(portal) == false ||
                    PrivateArea.CheckAccess(__instance.transform.position, 0f, false) == false) {
                    return true;
                }
                __result = true;
                return TurnAway(human, portal);
            }

            // After Clans, which refuses names for guild portals itself.
            [HarmonyPatch(nameof(TeleportWorld.SetText))]
            [HarmonyPrefix]
            [HarmonyPriority(Priority.Low)]
            private static bool SaveAccess(TeleportWorld __instance, string text, bool __runOriginal) {
                ZDO portal = ZdoOf(__instance);
                if (__runOriginal == false || portal == null) {
                    return true;
                }
                // The portal can be made private while the name is being typed.
                if (ShutOut(portal)) {
                    return TurnAway(Player.m_localPlayer, portal);
                }
                if (Enabled == false || PortalAccessBox.Changed(portal, out PortalAccess access) == false) {
                    return true;
                }
                ZRoutedRpc.instance.InvokeRoutedRPC(SetAccessRPC, portal.m_uid, (int)access, text);
                return false;
            }

            [HarmonyPatch(nameof(TeleportWorld.Teleport))]
            [HarmonyPrefix]
            private static bool StopAtPrivate(TeleportWorld __instance, Player player) {
                ZDO barrier = player == Player.m_localPlayer ? Barrier(__instance) : null;
                return barrier == null || TurnAway(player, barrier);
            }

            // Keeps the portal dark for a player it will not take. PortalFuel and TeleportCompanions
            // also ask this before a trip, so neither charges for one that is refused.
            [HarmonyPatch(nameof(TeleportWorld.TargetFound))]
            [HarmonyPostfix]
            private static void DarkWhenRefused(TeleportWorld __instance, ref bool __result) {
                if (__result && Barrier(__instance) != null) {
                    __result = false;
                }
            }
        }

        // Otherwise a stranger could take the portal down and build their own in its place.
        [HarmonyPatch(typeof(Player), nameof(Player.CheckCanRemovePiece))]
        private static class KeepStanding {
            private static bool Prefix(Player __instance, Piece piece, ref bool __result) {
                ZDO portal = piece != null && __instance == Player.m_localPlayer ? ZdoOf(piece.GetComponent<TeleportWorld>()) : null;
                if (ShutOut(portal) == false) {
                    return true;
                }
                __result = false;
                return TurnAway(__instance, portal);
            }
        }
    }
}
