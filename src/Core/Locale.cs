using System;
using BepInEx.Configuration;
using I2.Loc;
using RaftQoL.Core.Locales;
using UnityEngine;

namespace RaftQoL.Core
{
    public enum ModLanguage
    {
        Auto,
        English,
        ZhCn,
    }

    // Central i18n helper: follows Raft's I2.Loc language when set to Auto, or uses the user's override.
    // All lookups fall back to the original English string when not in Simplified Chinese.
    public static class Locale
    {
        private static readonly string[] CjkFontNames =
        {
            "Microsoft YaHei",
            "SimHei",
            "PingFang SC",
            "Noto Sans CJK SC",
            "WenQuanYi Micro Hei",
        };

        private static bool subscribedI2;
        private static Font fallbackCjkFont;
        private static bool triedFallbackFont;
        private static Font lastCheckedFont;
        private static Font lastResolvedFont;
        private static bool lastCheckedIsChinese;

        public static ConfigEntry<ModLanguage> Setting { get; private set; }
        public static event Action Changed;
        public static bool IsChinese { get; private set; }

        internal static void Bind(ConfigFile file)
        {
            Setting = file.Bind(
                "General",
                "Language",
                ModLanguage.Auto,
                "UI language: Auto (follow game language), English, or ZhCn (Simplified Chinese)."
            );
            Setting.SettingChanged += OnLanguageSettingChanged;
            if (!subscribedI2)
            {
                LocalizationManager.OnLocalizeEvent += OnGameLocalized;
                subscribedI2 = true;
            }
            Refresh(notify: false);
        }

        internal static void Shutdown()
        {
            if (subscribedI2)
            {
                LocalizationManager.OnLocalizeEvent -= OnGameLocalized;
                subscribedI2 = false;
            }
            if (Setting != null) Setting.SettingChanged -= OnLanguageSettingChanged;
            Changed = null;
            fallbackCjkFont = null;
            triedFallbackFont = false;
            lastCheckedFont = null;
            lastResolvedFont = null;
        }

        private static void OnLanguageSettingChanged(object sender, EventArgs args) => Refresh(notify: true);

        private static void OnGameLocalized() => Refresh(notify: true);

        private static void Refresh(bool notify)
        {
            bool wantChinese = ResolveIsChinese();
            if (wantChinese == IsChinese) return;
            IsChinese = wantChinese;
            lastCheckedFont = null;
            lastResolvedFont = null;
            if (notify) Changed?.Invoke();
        }

        private static bool ResolveIsChinese()
        {
            if (Setting == null) return IsGameChinese();
            switch (Setting.Value)
            {
                case ModLanguage.ZhCn:
                    return true;
                case ModLanguage.English:
                    return false;
                default:
                    return IsGameChinese();
            }
        }

        private static bool IsGameChinese()
        {
            try
            {
                string code = LocalizationManager.CurrentLanguageCode;
                if (!string.IsNullOrEmpty(code) && code.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                    return true;
                string lang = LocalizationManager.CurrentLanguage;
                if (!string.IsNullOrEmpty(lang) &&
                    (lang.IndexOf("Chinese", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     lang.IndexOf("中文", StringComparison.Ordinal) >= 0))
                    return true;
            }
            catch
            {
                // I2.Loc may not be initialized yet at very early startup.
            }
            return false;
        }

        public static string T(string key, string fallback)
        {
            if (!IsChinese || string.IsNullOrEmpty(key)) return fallback;
            string value;
            return ZhCn.Strings.TryGetValue(key, out value) ? value : fallback;
        }

        public static string F(string key, string fallback, params object[] args)
        {
            return string.Format(T(key, fallback), args);
        }

        public static string Module(string module) => T("module." + module, module);

        public static string FeatureName(Feature feature) => T("feature." + feature.Id + ".name", feature.Name);

        public static string SettingLabel(string section, string key)
        {
            if (!IsChinese) return key;
            string value;
            if (ZhCn.Strings.TryGetValue("setting." + section + "." + key, out value)) return value;
            if (ZhCn.Strings.TryGetValue("setting." + key, out value)) return value;
            return key;
        }

        public static string EnumOption(Type enumType, string valueName, string fallback)
        {
            return T("enum." + enumType.Name + "." + valueName, fallback);
        }

        public static string Modifier(KeyCode key, string fallback)
        {
            return T("modifier." + key, fallback);
        }

        // When the game itself runs in English, its active UI font might lack CJK glyphs.
        // Provide a dynamic OS/builtin CJK fallback font only when needed.
        internal static Font EnsureCjkFont(Font current)
        {
            if (!IsChinese || current == null) return current;
            if (current == lastCheckedFont && lastCheckedIsChinese == IsChinese)
                return lastResolvedFont;

            Font resolved = current;
            if (!current.HasCharacter('中'))
            {
                if (!triedFallbackFont)
                {
                    triedFallbackFont = true;
                    try
                    {
                        fallbackCjkFont = Font.CreateDynamicFontFromOSFont(CjkFontNames, 20);
                    }
                    catch
                    {
                        fallbackCjkFont = null;
                    }
                    if (fallbackCjkFont == null)
                        fallbackCjkFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                if (fallbackCjkFont != null) resolved = fallbackCjkFont;
            }

            lastCheckedFont = current;
            lastResolvedFont = resolved;
            lastCheckedIsChinese = IsChinese;
            return resolved;
        }
    }
}
