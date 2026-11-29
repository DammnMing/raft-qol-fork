using System;
using System.Collections.Generic;

namespace RaftQoL.Core.Locales
{
    internal static class ZhCn
    {
        internal static readonly Dictionary<string, string> Strings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            // Settings Tab & General
            { "ui.tab", "更好的体验" },
            { "setting.General.Language", "语言" },
            { "setting.General.Preset", "预设方案" },
            { "setting.Range", "检索范围（米）" },

            // Module Headers
            { "module.Crafting", "制作与建造" },
            { "module.Gathering", "采集" },
            { "module.HUD", "界面显示" },
            { "module.Inventory", "背包与物品" },
            { "module.Raft", "木筏操控" },
            { "module.Storage", "箱子与存储" },
            { "module.Survival", "生存状态" },
            { "module.Dev", "开发调试" },

            // Enum Options
            { "enum.ModLanguage.Auto", "跟随游戏" },
            { "enum.ModLanguage.English", "English" },
            { "enum.ModLanguage.ZhCn", "简体中文" },
            { "enum.Preset.VanillaPlus", "原版增强" },
            { "enum.Preset.Relaxed", "轻松模式" },
            { "enum.Preset.Custom", "自定义" },
            { "enum.KeepMode.KeepAll", "保留全部物品" },
            { "enum.KeepMode.KeepHotbarAndEquipment", "仅保留快捷栏与装备" },
            { "enum.DurabilityTier.Default", "默认 (1x)" },
            { "enum.DurabilityTier.Double", "2 倍耐久" },
            { "enum.DurabilityTier.Triple", "3 倍耐久" },
            { "enum.DrainTier.Default", "默认 (1x)" },
            { "enum.DrainTier.Slower15x", "减缓 1.5 倍" },
            { "enum.DrainTier.Slower2x", "减缓 2 倍" },

            // Keybind Modifiers
            { "modifier.LeftShift", "左Shift" },
            { "modifier.RightShift", "右Shift" },
            { "modifier.LeftControl", "左Ctrl" },
            { "modifier.RightControl", "右Ctrl" },
            { "modifier.LeftAlt", "左Alt" },
            { "modifier.RightAlt", "右Alt" },

            // Crafting
            { "feature.BulkCraft.name", "批量制作" },
            { "setting.Crafting.BulkCraft.Shift-click amount", "Shift + 点击制作数量" },
            { "setting.Crafting.BulkCraft.Ctrl-click limit", "Ctrl + 点击制作上限" },

            { "feature.FullRefund.name", "拆除全额返还" },
            { "setting.Crafting.FullRefund.Refund percent", "返还材料比例（%）" },
            { "setting.Crafting.FullRefund.Refund foundation armor", "同时返还地基装甲" },

            { "feature.HoldToFill.name", "长按连续添料/收集" },
            { "setting.Crafting.HoldToFill.Hold delay", "长按触发延迟（秒）" },
            { "setting.Crafting.HoldToFill.Repeat interval", "连续触发间隔（秒）" },

            { "feature.ReturnContainers.name", "返还容器" },
            { "setting.Crafting.ReturnContainers.Bowls and plates", "返还陶碗和餐盘" },
            { "setting.Crafting.ReturnContainers.Drinking glasses", "返还玻璃杯" },

            // Gathering
            { "feature.HookSpeed.name", "快速钩爪" },
            { "setting.Gathering.HookSpeed.Pull speed", "收钩速度倍率" },
            { "setting.Gathering.HookSpeed.Grab speed", "抓取速度倍率" },
            { "setting.Gathering.HookSpeed.Instant grab", "瞬间抓取漂浮物" },

            // HUD
            { "feature.Compass.name", "罗盘与木筏标记" },
            { "setting.HUD.Compass.Compass shown", "显示罗盘" },
            { "setting.HUD.Compass.Compass X", "罗盘 X 坐标" },
            { "setting.HUD.Compass.Compass Y", "罗盘 Y 坐标" },
            { "setting.HUD.Compass.Compass size", "罗盘字号" },
            { "setting.HUD.Compass.Raft marker shown", "显示木筏标记" },
            { "setting.HUD.Compass.Raft marker X", "木筏标记 X 坐标" },
            { "setting.HUD.Compass.Raft marker Y", "木筏标记 Y 坐标" },
            { "setting.HUD.Compass.Raft marker size", "木筏标记字号" },
            { "setting.HUD.Compass.Receiver destination shown", "显示接收器目标" },
            { "setting.HUD.Compass.Receiver destination X", "接收器目标 X 坐标" },
            { "setting.HUD.Compass.Receiver destination Y", "接收器目标 Y 坐标" },
            { "setting.HUD.Compass.Receiver destination size", "接收器目标字号" },
            { "setting.HUD.Compass.Away distance", "显示标记的离筏距离（米）" },

            { "feature.ItemTooltips.name", "物品详情增强" },
            { "setting.HUD.ItemTooltips.Food values", "显示饥饿与口渴恢复值" },
            { "setting.HUD.ItemTooltips.Durability", "显示工具/装备最大耐久" },
            { "setting.HUD.ItemTooltips.Cooking result", "显示烹饪产物与耗时" },

            { "feature.LookAtInfo.name", "准星注视信息" },
            { "setting.HUD.LookAtInfo.Info line shown", "显示注视信息" },
            { "setting.HUD.LookAtInfo.Info line X", "注视信息 X 坐标" },
            { "setting.HUD.LookAtInfo.Info line Y", "注视信息 Y 坐标" },
            { "setting.HUD.LookAtInfo.Info line size", "注视信息字号" },

            { "feature.PlayerMarkers.name", "队友位置标记" },
            { "setting.HUD.PlayerMarkers.Show distance", "显示队友距离" },
            { "setting.HUD.PlayerMarkers.Show off-screen arrows", "视野外显示边缘方向箭头" },
            { "setting.HUD.PlayerMarkers.Minimum distance", "最小显示距离（米）" },
            { "setting.HUD.PlayerMarkers.Font size", "标签字号" },

            // Inventory
            { "feature.KeepInventory.name", "死亡保留物品" },
            { "setting.Inventory.KeepInventory.Keep", "保留模式" },
            { "setting.Inventory.KeepInventory.Also in Hardcore", "在硬核模式中也生效" },

            { "feature.SmartInventory.name", "智能背包管理" },
            { "setting.Inventory.SmartInventory.Backpack first", "材料优先放入背包" },
            { "setting.Inventory.SmartInventory.Refill hand", "自动补充手持物品" },
            { "setting.Inventory.SmartInventory.Refill from chests", "背包耗尽时从附近箱子补充" },
            { "setting.Inventory.SmartInventory.Chest range", "补货箱子范围（米）" },

            { "feature.SortInventory.name", "背包整理按钮" },

            { "feature.Durability.name", "装备与工具耐久" },
            { "setting.Inventory.Durability.Equipment durability", "装备耐久挡位" },
            { "setting.Inventory.Durability.Tool durability", "工具耐久挡位" },

            // Survival
            { "feature.SurvivalDrain.name", "饥饿与口渴消耗减缓" },
            { "setting.Survival.SurvivalDrain.Hunger & thirst drain", "饥饿与口渴消耗挡位" },

            // Raft
            { "feature.RaftControls.name", "木筏快捷操控" },
            { "setting.Raft.RaftControls.Engines key", "引擎开关快捷键" },
            { "setting.Raft.RaftControls.Reverse key", "引擎反转快捷键" },
            { "setting.Raft.RaftControls.Anchors key", "起锚/抛锚快捷键" },
            { "setting.Raft.RaftControls.Sails key", "扬帆/收帆快捷键" },

            { "feature.SailsAndEngines.name", "多帆叠加与引擎强化" },
            { "setting.Raft.SailsAndEngines.Extra sail share", "额外风帆推力递减比例" },
            { "setting.Raft.SailsAndEngines.Max sail bonus", "额外风帆最大总加成" },
            { "setting.Raft.SailsAndEngines.Engine capacity", "引擎承载地基倍率" },

            { "feature.WheelRecenter.name", "方向舵自动回正" },
            { "setting.Raft.WheelRecenter.Delay", "松手后回正延迟（秒）" },
            { "setting.Raft.WheelRecenter.Speed", "回正转速（度/秒）" },
            { "setting.Raft.WheelRecenter.Lock key", "锁定舵角快捷键" },

            // Storage
            { "feature.BuildFromChests.name", "从附近箱子建造" },
            { "feature.CraftFromChests.name", "从附近箱子制作" },

            { "feature.QuickDeposit.name", "一键快速存物" },
            { "setting.Storage.QuickDeposit.Key", "快速存物快捷键" },
            { "setting.Storage.QuickDeposit.Include hotbar", "同时存入快捷栏物品" },
            { "setting.Storage.QuickDeposit.Show summary", "显示存物统计提示" },

            // Compass HUD
            { "compass.dir.N", "北" },
            { "compass.dir.NE", "东北" },
            { "compass.dir.E", "东" },
            { "compass.dir.SE", "东南" },
            { "compass.dir.S", "南" },
            { "compass.dir.SW", "西南" },
            { "compass.dir.W", "西" },
            { "compass.dir.NW", "西北" },
            { "compass.ahead", "正前方" },
            { "compass.behind", "正后方" },
            { "compass.left", "左侧" },
            { "compass.right", "右侧" },
            { "compass.angle", "{0}° {1}" },
            { "compass.raft", "木筏  {0} 米  {1}" },
            { "compass.dest", "{0}  {1} 米  {2}" },

            // Story Landmarks
            { "landmark.Landmark_RadioTower", "无线电台" },
            { "landmark.Landmark_Vasagatan", "瓦萨加坦号" },
            { "landmark.Landmark_Balboa", "巴尔博亚岛" },
            { "landmark.Landmark_Caravan", "大篷车镇" },
            { "landmark.Landmark_Tangaroa", "坦加罗瓦号" },
            { "landmark.Landmark_Varuna", "瓦鲁纳点" },
            { "landmark.Landmark_Temperance", "节制站" },
            { "landmark.Landmark_Utopia", "乌托邦" },

            // Item Tooltips
            { "tooltip.food", "饥饿 +{0}{1}" },
            { "tooltip.water", "口渴 +{0}{1}" },
            { "tooltip.raw", "生食" },
            { "tooltip.durability", "耐久 {0}" },
            { "tooltip.cooks_into", "可烹饪为 {0}（{1}秒）" },

            // Look-at Info
            { "lookat.tank.water", "水量" },
            { "lookat.tank.fuel", "燃料" },
            { "lookat.tank.honey", "蜂蜜" },
            { "lookat.tank.compost", "堆肥" },
            { "lookat.tank.other", "储罐" },
            { "lookat.battery", "电量 {0}%" },
            { "lookat.fuel", "燃料 {0}/{1}" },
            { "lookat.fuel_left", "（剩余 {0}）" },
            { "lookat.cooking_left", "烹饪中：剩余 {0}" },
            { "lookat.cooking_left_done", "烹饪中：剩余 {0}，已完成 {1}" },
            { "lookat.cooking_done", "已完成 {0}" },
            { "lookat.slots", "已用 {0}/{1} 格" },
            { "lookat.slots_open", "已用 {0}/{1} 格（已打开）" },
            { "lookat.seconds", "{0}秒" },

            // Teammate Markers
            { "markers.teammate", "队友" },
            { "markers.label_dist", "{0}  {1} 米" },

            // Toasts: RaftControls
            { "toast.engines.none", "木筏上没有引擎" },
            { "toast.engines.on", "已开启 {0} 台引擎" },
            { "toast.engines.off", "已关闭 {0} 台引擎" },
            { "toast.engines.reversed", "已反转 {0} 台引擎方向" },
            { "toast.anchors.none", "没有可控制的固定船锚" },
            { "toast.anchors.busy", "船锚正在动作中" },
            { "toast.anchors.raising", "正在升起 {0} 个船锚" },
            { "toast.anchors.dropping", "正在放下 {0} 个船锚" },
            { "toast.sails.none", "木筏上没有风帆" },
            { "toast.sails.opened", "已展开 {0} 面风帆" },
            { "toast.sails.closed", "已收起 {0} 面风帆" },

            // Toasts: WheelRecenter
            { "toast.wheel.locked", "方向舵已锁定" },
            { "toast.wheel.recenter", "方向舵已恢复自动回正" },

            // Toasts: QuickDeposit
            { "toast.deposit.host_only", "快速存物仅房主可用" },
            { "toast.deposit.done", "已将 {0} 个物品存入 {1} 个箱子" },
            { "toast.deposit.none", "附近箱子没有可存入的同类物品" },

            // Toasts: HostConfigSync
            { "toast.sync.applied", "已同步房主的 QoL 玩法配置" },
        };
    }
}
