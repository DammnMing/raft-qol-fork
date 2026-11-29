using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using I2.Loc;
using RaftQoL.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace RaftQoL.Ui
{
    // A "QoL" tab in Raft's own Settings window (main menu and pause menu), built from clones of the vanilla rows.
    // Every row edits a BepInEx ConfigEntry live. Built once, before the window is first opened; the recipe and its
    // pitfalls are in docs/systems/ui-input-settings.md §7.6.
    internal static class SettingsTab
    {
        private const float RowHeight = 56.8f;
        private const int TabIndex = 4;
        private static readonly string[] ModuleOrder = { "Storage", "Inventory", "Crafting", "Survival", "Gathering", "Raft", "HUD", "Dev" };
        // Collapsed by default; remembers expanded categories within the current session.
        private static readonly HashSet<string> expandedModules = new HashSet<string>(StringComparer.Ordinal);

        private static Settings builtFor;
        // What Build added to the vanilla window, so Remove can take it out again.
        private static GameObject addedPanel, addedButton;
        private static OptionsMenuBox addedBox;
        private static EventTrigger[] addedTriggers = Array.Empty<EventTrigger>();
        private static bool tabStripControlledWidth;

        // Called from Runtime every frame; builds once per Settings instance (it is a DontDestroyOnLoad singleton).
        internal static void Update()
        {
            var settings = ComponentManager<Settings>.Value;
            if (settings == null || settings == builtFor) return;
            builtFor = settings;
            try
            {
                new Builder(settings).Build();
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Building the QoL settings tab failed; use raft-qol.cfg instead: {e}");
            }
        }

        // For a loader that can unload the mod: restores the vanilla Settings window.
        internal static void Remove()
        {
            var settings = builtFor;
            builtFor = null;
            if (settings == null || addedPanel == null) return;
            try
            {
                if (addedButton != null)
                {
                    var tabButton = addedButton.GetComponent<TabButton>();
                    var group = settings.tabGroup;
                    // The window reopens on the last selected tab; with ours gone it would open blank.
                    if (group.SelectedTabButton == tabButton) group.SelectTab(0);
                    if (group.tabButtons != null) group.tabButtons = group.tabButtons.Where(b => b != tabButton).ToArray();
                    addedButton.transform.parent.GetComponent<HorizontalLayoutGroup>().childControlWidth = tabStripControlledWidth;
                    Object.Destroy(addedButton);
                }
                settings.optionMenuboxes = settings.optionMenuboxes.Where(b => b != addedBox).ToArray();
                settings.dropdownTriggers = settings.dropdownTriggers.Where(t => !addedTriggers.Contains(t)).ToArray();
                Object.Destroy(addedPanel);
            }
            catch (Exception e)
            {
                Plugin.Log.LogError($"Removing the QoL settings tab failed: {e}");
            }
            addedPanel = addedButton = null;
            addedBox = null;
            addedTriggers = Array.Empty<EventTrigger>();
        }

        private sealed class Builder
        {
            private readonly Settings settings;
            private readonly Transform tabContent;
            private readonly GameObject toggleTemplate, sliderTemplate, dropdownTemplate, keybindTemplate;
            private readonly List<Selectable> selectables = new List<Selectable>();
            private readonly List<EventTrigger> triggers = new List<EventTrigger>();
            private Transform content;
            private QoLSettingsBox box;
            private EventSensitiveScrollRect scroll;

            public Builder(Settings settings)
            {
                this.settings = settings;
                tabContent = Find(settings.optionsCanvas.transform, "TabContent");
                toggleTemplate = Template("General/Viewport/Content/Quick build");
                sliderTemplate = Template("Audio/Viewport/Content/MasterVolume");
                dropdownTemplate = Template("Audio/Viewport/Content/MusicPlayRate");
                keybindTemplate = Template("Controls/Viewport/Content/Keybindings/SortIntoStorage");
            }

            private GameObject Template(string path)
            {
                var t = tabContent.Find(path);
                if (t == null) throw new InvalidOperationException("template not found: TabContent/" + path);
                return t.gameObject;
            }

            public void Build()
            {
                if (tabContent.Find("RaftQoL") != null) return;

                // Clone General inside an inactive holder so none of the clone's Awake methods run before its vanilla
                // box is gone (GeneralSettingsBox.Awake would wire the clone's toggles to the game's own flags).
                var holder = new GameObject("RaftQoL_Holder");
                holder.SetActive(false);
                var panel = Object.Instantiate(tabContent.Find("General").gameObject, holder.transform, false);
                panel.name = "RaftQoL";
                Object.DestroyImmediate(panel.GetComponent<GeneralSettingsBox>());
                scroll = panel.GetComponent<EventSensitiveScrollRect>();
                content = panel.transform.Find("Viewport/Content");
                for (int i = content.childCount - 1; i >= 0; i--)
                    Object.DestroyImmediate(content.GetChild(i).gameObject);
                var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
                fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

                box = panel.AddComponent<QoLSettingsBox>();
                box.gamepadObjects = Array.Empty<GameObject>();
                box.keyboardObjects = Array.Empty<GameObject>();
                box.ContentRect = content as RectTransform;

                AddRows();
                box.AllSelectables.AddRange(selectables);
                box.RebuildNavigation();

                panel.transform.SetParent(tabContent, false);
                panel.SetActive(false);
                Object.Destroy(holder);

                AddTabButton(panel);
                settings.dropdownTriggers = settings.dropdownTriggers.Concat(triggers).ToArray();
                settings.optionMenuboxes = settings.optionMenuboxes.Append(box).ToArray();
                addedPanel = panel;
                addedBox = box;
                addedTriggers = triggers.ToArray();
                Plugin.Log.LogInfo($"QoL settings tab added ({content.childCount} rows)");
            }

            private static int ModuleSortIndex(string module)
            {
                int idx = Array.IndexOf(ModuleOrder, module);
                return idx >= 0 ? idx : int.MaxValue;
            }

            private void AddRows()
            {
                AddDropdown(() => Locale.SettingLabel("General", "Language"), Locale.Setting, indent: false, "Dropdown Language");
                AddDropdown(() => Locale.SettingLabel("General", "Preset"), Presets.Active, indent: false, "Dropdown Preset");
                var groups = Feature.All
                    .GroupBy(f => f.Module)
                    .OrderBy(g => ModuleSortIndex(g.Key))
                    .ThenBy(g => g.Key, StringComparer.Ordinal);

                foreach (var module in groups)
                {
                    string moduleKey = module.Key;
                    var moduleRows = new List<GameObject>();
                    AddHeader(moduleKey, moduleRows);
                    foreach (var feature in module)
                    {
                        moduleRows.Add(AddToggle(() => Locale.FeatureName(feature), feature.Enabled, indent: false, "Toggle " + feature.Name));
                        foreach (var entry in Plugin.ModConfig.Where(e => e.Key.Section == feature.Section && e.Value != feature.Enabled))
                        {
                            var row = AddSetting(entry.Value);
                            if (row != null) moduleRows.Add(row);
                        }
                    }

                    bool expanded = expandedModules.Contains(moduleKey);
                    for (int i = 0; i < moduleRows.Count; i++)
                        moduleRows[i].SetActive(expanded);
                }
            }

            private GameObject AddSetting(ConfigEntryBase entry)
            {
                string key = entry.Definition.Key;
                string section = entry.Definition.Section;
                Func<string> getLabel = () => Locale.SettingLabel(section, key);
                switch (entry)
                {
                    case ConfigEntry<bool> b:
                        return AddToggle(getLabel, b, indent: true, "Toggle " + key);
                    case ConfigEntry<KeyboardShortcut> k:
                        return AddKeybind(getLabel, k, key);
                    case ConfigEntry<int> _ when entry.Description.AcceptableValues != null:
                    case ConfigEntry<float> _ when entry.Description.AcceptableValues != null:
                        return AddSlider(getLabel, entry, key);
                    default:
                        if (entry.SettingType.IsEnum)
                            return AddDropdown(getLabel, entry, indent: true, "Dropdown " + key);
                        Plugin.Log.LogWarning($"No settings row for [{section}] {key} ({entry.SettingType.Name}); edit it in raft-qol.cfg");
                        return null;
                }
            }

            private GameObject Row(GameObject template, string name, string labelPath, Func<string> getLabel)
            {
                var row = Object.Instantiate(template, content, false);
                row.name = name;
                var labelText = row.transform.Find(labelPath).GetComponent<Text>();
                Action relocalize = () => SetLabel(labelText, getLabel());
                relocalize();
                box.Relocalizes.Add(relocalize);
                return row;
            }

            private void AddHeader(string moduleKey, List<GameObject> moduleRows)
            {
                Func<string> getHeaderLabel = () =>
                {
                    string arrow = expandedModules.Contains(moduleKey) ? "▼ " : "▶ ";
                    string title = Locale.IsChinese ? Locale.Module(moduleKey) : moduleKey.ToUpperInvariant();
                    return arrow + title;
                };
                var row = Row(toggleTemplate, "Header " + moduleKey, "Text", getHeaderLabel);
                row.transform.Find("Toggle").gameObject.SetActive(false);
                var labelText = row.transform.Find("Text").GetComponent<Text>();
                var image = row.GetComponent<Image>();
                image.color = new Color(image.color.r * 0.6f, image.color.g * 0.6f, image.color.b * 0.6f, image.color.a);
                image.raycastTarget = true;

                var button = row.GetComponent<Button>() ?? row.AddComponent<Button>();
                button.targetGraphic = image;
                button.transition = Selectable.Transition.ColorTint;
                button.colors = new ColorBlock
                {
                    normalColor = Color.white,
                    highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f),
                    pressedColor = new Color(0.85f, 0.85f, 0.85f, 1f),
                    selectedColor = new Color(1.15f, 1.15f, 1.15f, 1f),
                    disabledColor = new Color(0.6f, 0.6f, 0.6f, 0.6f),
                    colorMultiplier = 1f,
                    fadeDuration = 0.08f,
                };
                Clean(button);
                button.onClick.AddListener(() =>
                {
                    bool expanded = !expandedModules.Contains(moduleKey);
                    if (expanded) expandedModules.Add(moduleKey);
                    else expandedModules.Remove(moduleKey);

                    for (int i = 0; i < moduleRows.Count; i++)
                        moduleRows[i].SetActive(expanded);

                    SetLabel(labelText, getHeaderLabel());
                    box.RebuildNavigation();
                    if (box.ContentRect != null)
                        LayoutRebuilder.ForceRebuildLayoutImmediate(box.ContentRect);
                });
            }

            private GameObject AddToggle(Func<string> getLabel, ConfigEntry<bool> entry, bool indent, string rowName)
            {
                var row = Row(toggleTemplate, rowName, "Text", () => Indent(getLabel(), indent));
                var toggle = row.transform.Find("Toggle").GetComponent<Toggle>();
                toggle.onValueChanged = new Toggle.ToggleEvent();
                Track(toggle, () => toggle.SetIsOnWithoutNotify(entry.Value), entry);
                toggle.onValueChanged.AddListener(v => entry.Value = v);
                return row;
            }

            private GameObject AddSlider(Func<string> getLabel, ConfigEntryBase entry, string key)
            {
                var row = Row(sliderTemplate, "Slider " + key, "Text", () => Indent(getLabel(), true));
                var uiSlider = row.GetComponent<UISlider>();
                var slider = uiSlider.Slider;
                slider.onValueChanged = new Slider.SliderEvent();
                bool whole = entry.SettingType == typeof(int);
                uiSlider.showPercent = false;
                uiSlider.decimalCount = whole ? 0 : 2;
                uiSlider.updateText = true;
                var range = entry.Description.AcceptableValues;
                slider.wholeNumbers = whole;
                slider.minValue = Convert.ToSingle(range.GetType().GetProperty("MinValue").GetValue(range));
                slider.maxValue = Convert.ToSingle(range.GetType().GetProperty("MaxValue").GetValue(range));
                Track(slider, () => slider.SetValueWithoutNotify(Convert.ToSingle(entry.BoxedValue)), entry);
                slider.onValueChanged.AddListener(v => entry.BoxedValue = whole ? Mathf.RoundToInt(v) : (object)(float)Math.Round(v, 2));
                return row;
            }

            private GameObject AddDropdown(Func<string> getLabel, ConfigEntryBase entry, bool indent, string rowName)
            {
                var row = Row(dropdownTemplate, rowName, "Text", () => Indent(getLabel(), indent));
                foreach (var c in row.GetComponentsInChildren<LocalizeDropdownSemih>(true)) Object.DestroyImmediate(c);
                foreach (var c in row.GetComponentsInChildren<SetLanguageDropdown>(true)) Object.DestroyImmediate(c);
                var dropdown = row.GetComponentInChildren<Dropdown>(true);
                dropdown.onValueChanged = new Dropdown.DropdownEvent();
                var values = Enum.GetValues(entry.SettingType).Cast<object>().ToList();
                dropdown.ClearOptions();
                dropdown.AddOptions(values.Select(v => Locale.EnumOption(entry.SettingType, v.ToString(), Pretty(v.ToString()))).ToList());
                Action relocalizeOptions = () =>
                {
                    if (dropdown.captionText != null) dropdown.captionText.font = Locale.EnsureCjkFont(dropdown.captionText.font);
                    if (dropdown.itemText != null) dropdown.itemText.font = Locale.EnsureCjkFont(dropdown.itemText.font);
                    for (int i = 0; i < values.Count && i < dropdown.options.Count; i++)
                        dropdown.options[i].text = Locale.EnumOption(entry.SettingType, values[i].ToString(), Pretty(values[i].ToString()));
                    dropdown.RefreshShownValue();
                };
                relocalizeOptions();
                box.Relocalizes.Add(relocalizeOptions);
                Track(dropdown, () => dropdown.SetValueWithoutNotify(values.IndexOf(entry.BoxedValue)), entry);
                dropdown.onValueChanged.AddListener(i => entry.BoxedValue = values[i]);
                return row;
            }

            private GameObject AddKeybind(Func<string> getLabel, ConfigEntry<KeyboardShortcut> entry, string key)
            {
                var modifiers = entry.Value.Modifiers.ToArray();
                Func<string> fullLabel = () =>
                {
                    string suffix = modifiers.Length > 0
                        ? $" ({string.Join(" + ", modifiers.Select(m => Locale.Modifier(m, Pretty(m.ToString()))))} +)"
                        : "";
                    return Indent(getLabel() + suffix, true);
                };
                var row = Row(keybindTemplate, "Keybind " + key, "BG Image/Identifier", fullLabel);
                var keybind = row.GetComponent<KeybindInterface>();
                keybind.identifier = "raft-qol." + key;
                keybind.Initialize(settings.controls.colorblock);
                keybind.altKey.button.gameObject.SetActive(false);
                Action refresh = () => keybind.Set(new Keybind(keybind.identifier, entry.Value.MainKey));
                refresh();
                box.Watch(entry, refresh);
                // KeybindInterface rebinds in place; copy the result back while the tab is open (modifiers are kept).
                box.Polls.Add(() =>
                {
                    if (row == null || !row.activeInHierarchy) return;
                    if (KeybindInterface.AssigningKey || keybind.Keybind.MainKey == entry.Value.MainKey) return;
                    entry.Value = new KeyboardShortcut(keybind.Keybind.MainKey, entry.Value.Modifiers.ToArray());
                });
                box.Refreshes.Add(refresh);
                selectables.Add(keybind.mainKey.button);
                return row;
            }

            // Shows the entry's value now, whenever it changes elsewhere (presets, config reload), and on every open.
            private void Track(Selectable widget, Action refresh, ConfigEntryBase entry)
            {
                refresh();
                box.Refreshes.Add(refresh);
                box.Watch(entry, refresh);
                Clean(widget);
            }

            // Remove the vanilla wiring that came with the clone: navigation into vanilla rows and EventTrigger entries
            // that close the window or scroll a vanilla tab. Re-add the two the game uses with a gamepad.
            private void Clean(Selectable widget)
            {
                selectables.Add(widget);
                var trigger = widget.GetComponent<EventTrigger>();
                if (trigger == null) return;
                trigger.triggers.Clear();
                AddTrigger(trigger, EventTriggerType.Cancel, _ => settings.Close());
                AddTrigger(trigger, EventTriggerType.UpdateSelected, e => scroll.OnUpdateSelected(e));
                triggers.Add(trigger);
            }

            private static void AddTrigger(EventTrigger trigger, EventTriggerType type, Action<BaseEventData> action)
            {
                var entry = new EventTrigger.Entry { eventID = type };
                entry.callback.AddListener(e => action(e));
                trigger.triggers.Add(entry);
            }

            private void AddTabButton(GameObject panel)
            {
                var container = Find(settings.optionsCanvas.transform, "TabContainer");
                var button = Object.Instantiate(container.Find("AudioTab").gameObject, container, false);
                button.name = "RaftQoLTab";
                button.transform.SetAsLastSibling();
                var tabButton = button.GetComponent<TabButton>();
                tabButton.tabIndex = TabIndex;
                tabButton.tab = panel;
                tabButton.tabConsole = null;
                tabButton.text.resizeTextForBestFit = true;
                tabButton.text.resizeTextMinSize = 12;
                tabButton.text.resizeTextMaxSize = Math.Max(12, tabButton.text.fontSize);
                Action relocalizeTab = () => SetLabel(tabButton.text, Locale.T("ui.tab", "QoL+"));
                relocalizeTab();
                box.Relocalizes.Add(relocalizeTab);
                tabButton.OnPointerExit(forceExit: true);
                addedButton = button;
                // Five fixed-width buttons overflow the strip; let the layout share the width instead (~108 px each).
                var strip = container.GetComponent<HorizontalLayoutGroup>();
                tabStripControlledWidth = strip.childControlWidth;
                strip.childControlWidth = true;
                var group = settings.tabGroup;
                if (group.tabButtons != null && group.tabButtons.Length > 0 && !group.tabButtons.Contains(tabButton))
                    group.tabButtons = group.tabButtons.Append(tabButton).ToArray();
            }

            // A primary term of "-" keeps the text as set, while the secondary (font) term still swaps in the CJK and
            // Cyrillic fonts.
            private static void SetLabel(Text text, string label)
            {
                var localize = text.GetComponent<Localize>();
                if (localize != null) localize.SetTerm("-");
                text.font = Locale.EnsureCjkFont(text.font);
                text.text = label;
            }

            private static string Indent(string label, bool indent) => indent ? "    " + label : label;

            // "VanillaPlus" -> "Vanilla Plus", "LeftShift" -> "Left Shift"
            private static string Pretty(string name)
            {
                var chars = new List<char>();
                for (int i = 0; i < name.Length; i++)
                {
                    if (i > 0 && char.IsUpper(name[i]) && char.IsLower(name[i - 1])) chars.Add(' ');
                    chars.Add(name[i]);
                }
                return new string(chars.ToArray());
            }

            private static Transform Find(Transform root, string name)
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
                throw new InvalidOperationException(name + " not found under " + root.name);
            }
        }
    }

    // The tab's OptionsMenuBox: Settings calls SetFocus on whichever tab is selected, so the panel must carry one.
    internal class QoLSettingsBox : OptionsMenuBox
    {
        internal readonly List<Action> Refreshes = new List<Action>();
        internal readonly List<Action> Relocalizes = new List<Action>();
        internal readonly List<Action> Polls = new List<Action>();
        internal readonly List<Selectable> AllSelectables = new List<Selectable>();
        internal RectTransform ContentRect;
        internal Selectable First;
        private readonly Dictionary<ConfigEntryBase, List<Action>> watched = new Dictionary<ConfigEntryBase, List<Action>>();

        private void Awake() => Locale.Changed += RelocalizeAll;

        public override void OnDestroy()
        {
            Locale.Changed -= RelocalizeAll;
            base.OnDestroy();
        }

        internal void Watch(ConfigEntryBase entry, Action refresh)
        {
            if (watched.Count == 0) Plugin.ModConfig.SettingChanged += OnSettingChanged;
            if (!watched.TryGetValue(entry, out var list)) watched[entry] = list = new List<Action>();
            list.Add(refresh);
        }

        private void OnSettingChanged(object sender, SettingChangedEventArgs e)
        {
            if (this == null)
            {
                Plugin.ModConfig.SettingChanged -= OnSettingChanged;
                return;
            }
            if (watched.TryGetValue(e.ChangedSetting, out var list))
                foreach (var refresh in list) refresh();
        }

        // Replaces OptionsMenuBox.OnEnable (Unity calls the most derived one).
        private new void OnEnable()
        {
            RelocalizeAll();
            RefreshAll();
            RebuildNavigation();
            if (ContentRect != null) LayoutRebuilder.ForceRebuildLayoutImmediate(ContentRect);
            SetFocus(SimpleMonoBehaviourSingleton<CustomInputConfig>.Instance.Gamepad);
        }

        internal void RebuildNavigation()
        {
            var visible = AllSelectables.Where(s => s != null && s.gameObject.activeInHierarchy).ToList();
            for (int i = 0; i < visible.Count; i++)
            {
                visible[i].navigation = new Navigation
                {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = i > 0 ? visible[i - 1] : null,
                    selectOnDown = i < visible.Count - 1 ? visible[i + 1] : null,
                };
            }
            First = visible.FirstOrDefault();
        }

        public override void SetFocus(bool gamepad)
        {
            if (gamepad && First != null) First.Select();
        }

        public override void Load(RGD_Settings _) => RefreshAll();

        // Settings saves every box when the window closes; the mod's settings live in raft-qol.cfg, never in RGD_Settings.
        public override void Save(RGD_Settings _) => Plugin.ModConfig.Save();

        public override void Update()
        {
            base.Update();
            foreach (var poll in Polls) poll();
        }

        private void RefreshAll()
        {
            foreach (var refresh in Refreshes) refresh();
        }

        private void RelocalizeAll()
        {
            foreach (var relocalize in Relocalizes) relocalize();
        }
    }
}
