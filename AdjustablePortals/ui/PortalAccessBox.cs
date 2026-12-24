using AdjustablePortals.modules;
using HarmonyLib;
using Jotunn.Managers;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace AdjustablePortals.ui {

    /// <summary>
    /// The box beside a portal's naming window that sets who can use the portal. The choice is saved
    /// with the name, and dropped when the window is cancelled.
    /// </summary>
    internal class PortalAccessBox : MonoBehaviour {

        private const float Width = 190f;
        private const float Margin = 16f;
        private const float Gap = 8f;
        private const float RowHeight = 32f;
        private const float CheckboxSize = 24f;

        private static PortalAccessBox current = null;

        private readonly List<Toggle> toggles = new List<Toggle>();
        private ZDOID portalId;
        private PortalAccess before;
        private PortalAccess chosen;

        /// <summary>
        /// Whether the open naming window is this portal's and the player has picked another access
        /// for it.
        /// </summary>
        internal static bool Changed(ZDO portal, out PortalAccess access) {
            access = current != null ? current.chosen : PortalAccess.Public;
            return current != null && current.portalId == portal.m_uid && current.chosen != current.before;
        }

        private static void Open(TextInput window, ZDO portal, List<PortalAccess> choices) {
            float rowsTop = Margin + PickerUI.TitleHeight;
            float hintTop = rowsTop + choices.Count * RowHeight;
            bool gamepad = ZInput.IsGamepadActive();
            GameObject panel = GUIManager.Instance.CreateWoodpanel(
                parent: window.m_panel.transform,
                anchorMin: Vector2.one, anchorMax: Vector2.one,
                position: Vector2.zero, width: Width, height: hintTop + (gamepad ? RowHeight : 0f) + Margin, draggable: false);
            RectTransform rt = (RectTransform)panel.transform;
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(Gap, 0f);

            current = panel.AddComponent<PortalAccessBox>();
            current.portalId = portal.m_uid;
            current.before = current.chosen = PrivatePortals.AccessOf(portal);
            PickerUI.AddText(rt, 0f, Margin, Width, PickerUI.TitleHeight, "Who can use it", 18, TextAnchor.UpperCenter, GUIManager.Instance.ValheimOrange);
            ToggleGroup group = panel.AddComponent<ToggleGroup>();
            for (int i = 0; i < choices.Count; i++) {
                current.AddChoice(group, choices[i], rowsTop + i * RowHeight);
            }
            if (gamepad) {
                current.AddGamepadHint(window.m_topic, hintTop);
            }
        }

        private void AddChoice(ToggleGroup group, PortalAccess access, float y) {
            Toggle toggle = PickerUI.AddToggle(transform, Margin * 2f, y, CheckboxSize, Width - Margin * 3f, access.ToString(), PickerUI.AccessColour(access));
            toggle.isOn = access == before;
            toggle.group = group;
            toggle.onValueChanged.AddListener(on => {
                if (on) {
                    chosen = access;
                }
            });
            toggles.Add(toggle);
        }

        // A copy of the window's own label, as only TextMeshPro can draw the gamepad's button icons.
        private void AddGamepadHint(TMP_Text label, float y) {
            TMP_Text hint = Instantiate(label, transform);
            PickerUI.PlaceTopLeft(hint.rectTransform, Width / 2f, y, Width, RowHeight);
            // Auga's label shrinks to its text, so it is held by its middle.
            hint.rectTransform.pivot = new Vector2(0.5f, 1f);
            hint.alignment = TextAlignmentOptions.Center;
            hint.fontSize = 20f;
            hint.text = ZInput.instance.GetBoundKeyString("JoyLBumper") + "  " + ZInput.instance.GetBoundKeyString("JoyRBumper");
        }

        private void Update() {
            if (Console.IsVisible()) {
                return;
            }
            if (ZInput.GetButtonDown("JoyLBumper")) {
                Step(-1);
            } else if (ZInput.GetButtonDown("JoyRBumper")) {
                Step(1);
            }
            // The name field confirms on Enter by itself, but loses focus to a click in this box.
            if ((ZInput.GetKeyDown(KeyCode.Return) || ZInput.GetKeyDown(KeyCode.KeypadEnter)) && TextInput.instance.m_inputField.isFocused == false) {
                TextInput.instance.OnEnter();
            }
        }

        private void Step(int by) {
            int index = toggles.FindIndex(toggle => toggle.isOn) + by;
            toggles[(index + toggles.Count) % toggles.Count].isOn = true;
        }

        // The window is hidden, not destroyed, and signs and tames use the same one.
        private void OnDisable() {
            if (current == this) {
                current = null;
            }
            Destroy(gameObject);
        }

        [HarmonyPatch(typeof(TextInput), nameof(TextInput.RequestText))]
        private static class OpenWithNamingWindow {
            private static void Postfix(TextInput __instance, TextReceiver sign) {
                if (current != null) {
                    current.gameObject.SetActive(false);
                }
                ZDO portal = PrivatePortals.ZdoOf(sign as TeleportWorld);
                if (portal == null) {
                    return;
                }
                List<PortalAccess> choices = PrivatePortals.ChoicesFor(portal);
                if (choices.Count > 1) {
                    Open(__instance, portal, choices);
                }
            }
        }
    }
}
