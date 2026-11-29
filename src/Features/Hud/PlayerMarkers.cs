using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using RaftQoL.Core;
using RaftQoL.Ui;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RaftQoL.Features.Hud
{
    // Local-only HUD markers for remote teammates: projects their position onto the screen with name and distance,
    // and pins directional arrows to the screen edge when they are out of view.
    public sealed class PlayerMarkers : Feature
    {
        public override string Id => "PlayerMarkers";
        public override string Module => "HUD";
        public override string Name => "Teammate markers";
        public override string Description => "Shows the name, distance and direction of remote teammates on screen, with edge arrows when they are out of view.";
        public override bool InVanillaPlus => true;

        private const float OnScreenMarginX = 0.04f;
        private const float OnScreenMarginY = 0.06f;
        private const float EdgeMarginX = 0.03f;
        private const float EdgeMarginY = 0.05f;

        private static readonly Color OnScreenColor = new Color(0.75f, 0.96f, 1f, 0.95f);
        private static readonly Color OffScreenColor = new Color(1f, 0.92f, 0.55f, 0.95f);

        private readonly Action refreshAction;
        private readonly List<Text> pool = new List<Text>();

        private ConfigEntry<bool> showDistance;
        private ConfigEntry<bool> showOffscreenArrows;
        private ConfigEntry<float> minDistance;
        private ConfigEntry<int> fontSize;

        public PlayerMarkers()
        {
            refreshAction = RefreshMarkers;
        }

        protected override void BindSettings()
        {
            showDistance = Bind("Show distance", true, "Show distance to each teammate in metres.");
            showOffscreenArrows = Bind("Show off-screen arrows", true, "Pin a directional marker to the screen edge when a teammate is outside your view.");
            minDistance = Bind("Minimum distance", 12f, "Hide markers for teammates closer than this distance (metres). Set to 0 to always show.", new AcceptableValueRange<float>(0f, 100f));
            fontSize = Bind("Font size", 20, "Font size for teammate markers.", new AcceptableValueRange<int>(12, 40));
        }

        protected override void OnEnable()
        {
            Ui.Hud.RegisterOverlay(refreshAction);
        }

        protected override void OnDisable()
        {
            Ui.Hud.UnregisterOverlay(refreshAction);
            ClearPool();
        }

        public override void OnWorldUnloaded()
        {
            HideUnused(0);
        }

        private void RefreshMarkers()
        {
            if (!Game.InWorld)
            {
                HideUnused(0);
                return;
            }

            Camera camera = Camera.main;
            Network_Player local = Game.LocalPlayer;
            if (camera == null || local == null)
            {
                HideUnused(0);
                return;
            }

            Raft_Network network = local.Network ?? ComponentManager<Raft_Network>.Value;
            if (network == null || network.remoteUsers == null || network.remoteUsers.Count == 0)
            {
                HideUnused(0);
                return;
            }

            int used = 0;
            Font targetFont = Locale.EnsureCjkFont(Ui.Hud.Font);
            int size = fontSize.Value;
            float minDist = minDistance.Value;
            bool includeDist = showDistance.Value;
            bool allowOffscreen = showOffscreenArrows.Value;

            foreach (Network_Player player in network.remoteUsers.Values)
            {
                if (player == null || player == local || player.IsLocalPlayer) continue;

                Vector3 worldPos = player.PlayerHeadBone != null
                    ? player.PlayerHeadBone.position + Vector3.up * 0.45f
                    : player.transform.position + Vector3.up * 2.0f;

                float dist = Vector3.Distance(camera.transform.position, worldPos);
                if (dist < minDist) continue;

                string playerName = GetPlayerName(player);
                string baseText = includeDist
                    ? Locale.F("markers.label_dist", "{0}  {1} m", playerName, Mathf.RoundToInt(dist))
                    : playerName;

                Vector3 vp = camera.WorldToViewportPoint(worldPos);
                bool behind = vp.z < 0f;
                bool onScreen = !behind
                    && vp.x >= OnScreenMarginX && vp.x <= 1f - OnScreenMarginX
                    && vp.y >= OnScreenMarginY && vp.y <= 1f - OnScreenMarginY;

                Vector2 anchor;
                Vector2 pivot;
                TextAnchor alignment;
                string displayText;
                Color color;

                if (onScreen)
                {
                    anchor = new Vector2(vp.x, vp.y);
                    pivot = new Vector2(0.5f, 0.5f);
                    alignment = TextAnchor.MiddleCenter;
                    displayText = baseText;
                    color = OnScreenColor;
                }
                else
                {
                    if (!allowOffscreen) continue;

                    Vector2 dir = new Vector2(vp.x - 0.5f, vp.y - 0.5f);
                    if (behind) dir = -dir;
                    if (dir.sqrMagnitude < 1e-6f) dir = new Vector2(0f, -1f);

                    float halfX = 0.5f - EdgeMarginX;
                    float halfY = 0.5f - EdgeMarginY;
                    float sx = Mathf.Abs(dir.x) > 1e-5f ? halfX / Mathf.Abs(dir.x) : float.MaxValue;
                    float sy = Mathf.Abs(dir.y) > 1e-5f ? halfY / Mathf.Abs(dir.y) : float.MaxValue;
                    float s = Mathf.Min(sx, sy);

                    anchor = new Vector2(0.5f + dir.x * s, 0.5f + dir.y * s);
                    if (anchor.x <= EdgeMarginX + 0.005f)
                    {
                        pivot = new Vector2(0f, 0.5f);
                        alignment = TextAnchor.MiddleLeft;
                        displayText = "\u2190 " + baseText;
                    }
                    else if (anchor.x >= 1f - EdgeMarginX - 0.005f)
                    {
                        pivot = new Vector2(1f, 0.5f);
                        alignment = TextAnchor.MiddleRight;
                        displayText = baseText + " \u2192";
                    }
                    else if (anchor.y >= 1f - EdgeMarginY - 0.005f)
                    {
                        pivot = new Vector2(0.5f, 1f);
                        alignment = TextAnchor.UpperCenter;
                        displayText = "\u2191 " + baseText;
                    }
                    else
                    {
                        pivot = new Vector2(0.5f, 0f);
                        alignment = TextAnchor.LowerCenter;
                        displayText = "\u2193 " + baseText;
                    }
                    color = OffScreenColor;
                }

                Text label = GetLabel(used++);
                if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
                label.text = displayText;
                label.fontSize = size;
                label.color = color;
                label.alignment = alignment;
                if (label.font != targetFont) label.font = targetFont;

                RectTransform rect = label.rectTransform;
                rect.anchorMin = anchor;
                rect.anchorMax = anchor;
                rect.pivot = pivot;
                rect.anchoredPosition = Vector2.zero;
            }

            HideUnused(used);
        }

        private static string GetPlayerName(Network_Player player)
        {
            string name = player.visualName;
            if (string.IsNullOrWhiteSpace(name) && player.characterSettings != null)
                name = player.characterSettings.Name;
            if (string.IsNullOrWhiteSpace(name))
                name = player.realName;
            if (string.IsNullOrWhiteSpace(name) && player.playerNameTextMesh != null)
                name = player.playerNameTextMesh.text;
            return string.IsNullOrWhiteSpace(name) ? Locale.T("markers.teammate", "Teammate") : name.Trim();
        }

        private Text GetLabel(int index)
        {
            while (pool.Count <= index)
                pool.Add(CreateLabel());
            return pool[index];
        }

        private static Text CreateLabel()
        {
            var go = new GameObject("PlayerMarker", typeof(RectTransform));
            go.transform.SetParent(Ui.Hud.Canvas.transform, false);
            var text = go.AddComponent<Text>();
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.rectTransform.sizeDelta = new Vector2(400f, 36f);
            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            return text;
        }

        private void HideUnused(int startIndex)
        {
            for (int i = startIndex; i < pool.Count; i++)
            {
                if (pool[i] != null && pool[i].gameObject.activeSelf)
                    pool[i].gameObject.SetActive(false);
            }
        }

        private void ClearPool()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                if (pool[i] != null) Object.Destroy(pool[i].gameObject);
            }
            pool.Clear();
        }
    }
}
