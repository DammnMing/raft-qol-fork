# AGENTS.md — Raft QoL Fork 开发与维护规范

本文档约定本仓库（[DammnMing/raft-qol-fork](https://github.com/DammnMing/raft-qol-fork)，基于上游 `red-socket/raft-qol` 二次开发）的代码规范、版本管理、性能红线、编译验证及提交流程。所有协作者与 AI 代理在修改代码前必须遵守以下规则。

---

## 1. 仓库结构与加载机制

- **远程仓库约定**：
  - `origin`：`https://github.com/DammnMing/raft-qol-fork.git`（二次开发主仓库）
  - `upstream`：`https://github.com/red-socket/raft-qol.git`（原作者上游仓库）
- **双加载器共享源码**：
  - `src/` 存放核心源码（BepInEx 入口为 `src/Plugin.cs`）。
  - `rml/` 存放 Raft Mod Loader (RML) 适配层与垫片（`rml/RaftQoLMod.cs`、`rml/Plugin.Rml.cs`、`rml/Shims/`）。
  - RML 客户端会在加载 `.rmod` 时由内置 Roslyn 现场编译 `.cs` 源码，因此 `rml/RaftQoL.Rml.csproj` 通过通配符自动收录 `src/**/*.cs`（排除 `src/Plugin.cs`、`src/Dev/**`、`src/Features/Dev/**`、`src/obj/**`、`src/bin/**`）。
- **功能模块自动发现**：
  - 继承 `RaftQoL.Core.Feature` 的非抽象类会被 `Feature.DiscoverAll` 自动注册并在 QoL 设置页生成对应开关与配置行，无需手动维护注册表。

---

## 2. 代码规范与硬性约束

1. **严守 C# 7.3 语法**：
   - `src/RaftQoL.csproj` 与 `rml/RaftQoL.Rml.csproj` 均锁定 `<LangVersion>7.3</LangVersion>`。
   - **禁止使用 C# 8+ 语法**：包括但不限于 `switch` 表达式、`using var` 声明、file-scoped `namespace`、目标类型 `new()`、范围切片 `..` / `^1`、可空引用类型注解等。
2. **文件编码与中文防乱码**：
   - 所有源码、配置与文档一律使用 **UTF-8 无 BOM**（UTF-8 without BOM）。
   - 涉及中文词条或注释改动后，必须用脚本确认无 BOM 且无 `\ufffd` 替换字符。
3. **Unity 类型冲突处理**：
   - 同一文件同时 `using System;` 与 `using UnityEngine;` 且使用 `Object.Destroy` / `Object.Instantiate` 时，必须显式声明 `using Object = UnityEngine.Object;`。
4. **生命周期与重写规范**：
   - 继承 Unity/游戏基类（如 `OptionsMenuBox` / `MenuBox`）时，留意 `override` 与 `new`，避免隐藏基类虚方法产生 `CS0114` 警告。
   - 在 `RmlStop()` / `OnDisable()` / `OnWorldUnloaded()` 中彻底清理创建的 `GameObject`、事件订阅（如 `Locale.Changed`、`LocalizationManager.OnLocalizeEvent`）与 Harmony 补丁，确保 RML 热卸载无残留。

---

## 3. 版本号管理规范（Semantic Versioning）

遵循 `MAJOR.MINOR.PATCH`（例如 `0.1.2`）：

- **PATCH（修订号递增，如 `0.1.1` → `0.1.2`）**：新增独立小功能、功能增强、Bug 修复或性能优化（保持存档与配置兼容）。
- **MINOR（次版本号递增，如 `0.1.x` → `0.2.0`）**：重大架构升级、成套大型功能或跨游戏大版本适配。
- **MAJOR（主版本号递增，如 `0.x.x` → `1.0.0`）**：正式脱离 beta 或包含不兼容的配置/API 破坏性变更。

**每次发版更新版本号时，必须同步修改以下 4 处，缺一不可：**
1. [src/PluginInfo.cs](src/PluginInfo.cs) 中的 `Plugin.Version`
2. [rml/modinfo.json](rml/modinfo.json) 中的 `"version"`（`RaftQoL.Rml.csproj` 会校验其与 `Plugin.Version` 一致）
3. [README.md](README.md) 顶部的 `Status` 版本标注及功能列表
4. [CHANGELOG.md](CHANGELOG.md) 中补充对应版本条目的 `Added` / `Changed` / `Fixed` 说明

---

## 4. 国际化（i18n）规范

- 任何玩家可见的 UI 标签、功能名、设置项名、HUD 文本、Toast 提示都必须接入 `Locale.T` / `Locale.F` / `Locale.FeatureName` / `Locale.SettingLabel`，并同步补充 [src/Core/Locales/ZhCn.cs](src/Core/Locales/ZhCn.cs) 译文。
- **严禁修改既有 `raft-qol.cfg` 的 Section 与 Key 英文原名**，保证老配置文件升级后无缝兼容。
- 涉及动态中文字体时统一调用 `Locale.EnsureCjkFont(...)`。

---

## 5. 性能优化红线（防掉帧准则）

Raft 为 Unity 单线程主循环游戏，任何高频低效操作都会直接导致帧率骤降（例如劣质实时汉化 mod 每帧全场景扫描 UI 文本引发严重卡顿）。所有功能（尤其是 `Update()` 与 `Hud` 叠加层）必须遵守以下红线：

1. **事件驱动优先于轮询**：
   - 语言切换、配置变更、世界加载等低频事件一律通过事件回调（如 `Locale.Changed`、`SettingChanged`、`OnWorldLoaded`）触发更新，严禁在 `Update()` 中全场景遍历组件（如 `FindObjectsOfType`、`GameObject.Find`、`Resources.FindObjectsOfTypeAll`）。
2. **禁止每帧重复查询高开销 Unity/字体 API**：
   - `Camera.main`、组件单例等在高频路径中必须缓存，仅在为空或失效时重新获取。
   - `Font.HasCharacter` 等字体字形查询必须做结果缓存，严禁每帧对同一字体重复检测。
3. **高频路径零 GC 分配**：
   - 在每帧运行的 `Update()` / `Hud` 刷新中，禁止无条件调用 `string.Format`、`params object[]` 装箱或字符串拼接。
   - 必须使用状态缓存（如记录上次的文本键值、整数距离、枚举方向），**仅在内容真正变化时**才重新格式化并赋值。
4. **UGUI 脏检查与更新节流**：
   - 给 `UnityEngine.UI.Text` 赋值 `text`、`fontSize`、`color`、`alignment`、`font` 或修改 `RectTransform.anchorMin/anchorMax/pivot` 前，必须先对比缓存值；未变化时不得写入，避免每帧触发 UGUI Canvas Rebuild。
   - 屏幕追踪元素的位置更新应设置合理的视口变化阈值（例如平方距离阈值），过滤微小浮点抖动。
5. **对象池复用**：
   - 动态数量的 HUD 标签（如队友位置标记）必须使用对象池复用 `GameObject` 与 `Text`，仅切换 `SetActive`，避免在游戏过程中频繁 `Instantiate` / `Destroy`。

---

## 6. 编译验证与打包流程

本机已安装 .NET 8 SDK，**每次代码改动后必须执行 Release 编译验证，要求 0 错误、0 警告**，并同时产出最新 `.rmod` 包：

```powershell
dotnet build "rml/RaftQoL.Rml.csproj" -c Release -p:RaftGame="C:\Program Files (x86)\Steam\steamapps\common\Raft" -p:RmlBinaries="$env:APPDATA\RaftModLoader\binaries"
```

- 编译成功后会直接在 `releases/RaftQoL-<Version>.rmod` 生成最新 RML 模组包。
- 若存在旧版本 `.rmod`（如升级到 `0.1.2` 后的 `0.1.1`），清理 `releases/` 中的旧包以免加载混淆。

---

## 7. Git 提交规范

- 采用 **Conventional Commits** 格式，使用简体中文，首行不超过 50 字：`feat(scope): ...` / `fix(scope): ...` / `perf(scope): ...` / `docs(scope): ...` / `chore(scope): ...`。
- 仅基于 `git diff --cached` 暂存改动撰写提交信息。
- `releases/` 已在 `.gitignore` 中忽略，禁止强制提交二进制构建产物到 Git 仓库。

---

## 8. 工作日志规范

遵循工作区规则 [../../AGENTS.md](../../AGENTS.md)：
- **开工必读、完工必写**：读写 [../../worklog/WORKLOG.md](../../worklog/WORKLOG.md)。
- **倒序增量**：新条目插入在最前面（新在前、旧在后）。
- **精简与引用**：单条日志严格控制在 **300 字以内**，只标注具体事项，其他具体信息仅使用引用链接，不得展开赘述。
