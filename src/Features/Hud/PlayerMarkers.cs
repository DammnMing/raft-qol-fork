using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using RaftQoL.Core;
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
        private const float AnchorThresholdSqr = 0.00000025f;

        private static readonly Color OnScreenColor = new Color(0.75f, 0.96f, 1f, 0.95f);
        private static readonly Color OffScreenColor = new Color(1f, 0.92f, 0.55f, 0.95f);

        private enum ArrowDir
        {
            None,
            Left,
            Right,
            Up,
            Down,
        }

        private sealed class MarkerSlot
        {
            public Text Label;
            public RectTransform Rect;
            public bool Initialized;
            public string LastName;
            public int LastDistMeters;
            public ArrowDir LastArrow;
            public bool LastShowDist;
            public bool LastChinese;
            public int LastFontSize;
            public Color LastColor;
            public Vector2 LastAnchor;
            public Vector2 LastPivot;
            public TextAnchor LastAlignment;
            public Font LastFont;
        }

        private readonly Action refreshAction;
        private readonly List<MarkerSlot> pool = new List<MarkerSlot>();

        private Camera cachedCamera;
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
            cachedCamera = null;
            ClearPool();
        }

        public override void OnWorldUnloaded()
        {
            cachedCamera = null;
            HideUnused(0);
        }

        private void RefreshMarkers()
        {
            if (!Game.InWorld)
            {
                HideUnused(0);
                return;
            }

            if (cachedCamera == null || !cachedCamera.isActiveAndEnabled)
                cachedCamera = Camera.main;

            Network_Player local = Game.LocalPlayer;
            if (cachedCamera == null || local == null)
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
            bool isChinese = Locale.IsChinese;
            Vector3 camPos = cachedCamera.transform.position;

            foreach (Network_Player player in network.remoteUsers.Values)
            {
                if (player == null || player == local || player.IsLocalPlayer) continue;

                Vector3 worldPos = player.PlayerHeadBone != null
                    ? player.PlayerHeadBone.position + Vector3.up * 0.45f
                    : player.transform.position + Vector3.up * 2.0f;

                float dist = Vector3.Distance(camPos, worldPos);
                if (dist < minDist) continue;

                Vector3 vp = cachedCamera.WorldToViewportPoint(worldPos);
                bool behind = vp.z < 0f;
                bool onScreen = !behind
                    && vp.x >= OnScreenMarginX && vp.x <= 1f - OnScreenMarginX
                    && vp.y >= OnScreenMarginY && vp.y <= 1f - OnScreenMarginY;

                Vector2 anchor;
                Vector2 pivot;
                TextAnchor alignment;
                ArrowDir arrow;
                Color color;

                if (onScreen)
                {
                    anchor = new Vector2(vp.x, vp.y);
                    pivot = new Vector2(0.5f, 0.5f);
                    alignment = TextAnchor.MiddleCenter;
                    arrow = ArrowDir.None;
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
                        arrow = ArrowDir.Left;
                    }
                    else if (anchor.x >= 1f - EdgeMarginX - 0.005f)
                    {
                        pivot = new Vector2(1f, 0.5f);
                        alignment = TextAnchor.MiddleRight;
                        arrow = ArrowDir.Right;
                    }
                    else if (anchor.y >= 1f - EdgeMarginY - 0.005f)
                    {
                        pivot = new Vector2(0.5f, 1f);
                        alignment = TextAnchor.UpperCenter;
                        arrow = ArrowDir.Up;
                    }
                    else
                    {
                        pivot = new Vector2(0.5f, 0f);
                        alignment = TextAnchor.LowerCenter;
                        arrow = ArrowDir.Down;
                    }
                    color = OffScreenColor;
                }

                string playerName = GetPlayerName(player);
                int distMeters = Mathf.RoundToInt(dist);

                MarkerSlot slot = GetSlot(used++);
                if (!slot.Label.gameObject.activeSelf)
                    slot.Label.gameObject.SetActive(true);

                if (!slot.Initialized
                    || slot.LastName != playerName
                    || slot.LastDistMeters != distMeters
                    || slot.LastArrow != arrow
                    || slot.LastShowDist != includeDist
                    || slot.LastChinese != isChinese)
                {
                    slot.Label.text = FormatDisplayText(playerName, distMeters, includeDist, arrow);
                    slot.LastName = playerName;
                    slot.LastDistMeters = distMeters;
                    slot.LastArrow = arrow;
                    slot.LastShowDist = includeDist;
                    slot.LastChinese = isChinese;
                }

                if (!slot.Initialized || slot.LastFontSize != size)
                {
                    slot.Label.fontSize = size;
                    slot.LastFontSize = size;
                }

                if (!slot.Initialized || slot.LastColor != color)
                {
                    slot.Label.color = color;
                    slot.LastColor = color;
                }

                if (!slot.Initialized || slot.LastAlignment != alignment)
                {
                    slot.Label.alignment = alignment;
                    slot.LastAlignment = alignment;
                }

                if (!slot.Initialized || slot.LastFont != targetFont)
                {
                    if (slot.Label.font != targetFont) slot.Label.font = targetFont;
                    slot.LastFont = targetFont;
                }

                if (!slot.Initialized || (slot.LastAnchor - anchor).sqrMagnitude > AnchorThresholdSqr)
                {
                    slot.Rect.anchorMin = anchor;
                    slot.Rect.anchorMax = anchor;
                    slot.Rect.anchoredPosition = Vector2.zero;
                    slot.LastAnchor = anchor;
                }

                if (!slot.Initialized || slot.LastPivot != pivot)
                {
                    slot.Rect.pivot = pivot;
                    slot.LastPivot = pivot;
                }

                slot.Initialized = true;
            }

            HideUnused(used);
        }

        private static string FormatDisplayText(string playerName, int distMeters, bool includeDist, ArrowDir arrow)
        {
            string baseText = includeDist
                ? Locale.F("markers.label_dist", "{0}  {1} m", playerName, distMeters)
                : playerName;

            switch (arrow)
            {
                case ArrowDir.Left: return "\u2190 " + baseText;
                case ArrowDir.Right: return baseText + " \u2192";
                case ArrowDir.Up: return "\u2191 " + baseText;
                case ArrowDir.Down: return "\u2193 " + baseText;
                default: return baseText;
            }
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

        private MarkerSlot GetSlot(int index)
        {
            while (pool.Count <= index)
                pool.Add(CreateSlot());
            return pool[index];
        }

        private static MarkerSlot CreateSlot()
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
            return new MarkerSlot
            {
                Label = text,
                Rect = text.rectTransform,
            };
        }

        private void HideUnused(int startIndex)
        {
            for (int i = startIndex; i < pool.Count; i++)
            {
                MarkerSlot slot = pool[i];
                if (slot != null && slot.Label != null && slot.Label.gameObject.activeSelf)
                    slot.Label.gameObject.SetActive(false);
            }
        }

        private void ClearPool()
        {
            for (int i = 0; i < pool.Count; i++)
            {
                MarkerSlot slot = pool[i];
                if (slot != null && slot.Label != null)
                    Object.Destroy(slot.Label.gameObject);
            }
            pool.Clear();
        }
    }
}
