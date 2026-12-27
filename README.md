# ForgeTax · 铁匠造剑铺

仓库地址：[`https://github.com/zhengziyi0117/forgetax`](https://github.com/zhengziyi0117/forgetax)（已开源公开，支持 Android 应用内通过 GitHub Releases 自动检查与更新）。

双平台仓库：
- **Android 独立 App（`AppHigh` 高精材质版）**：`com.forgetax.blacksmith`，60fps，URP HDR，16KB 页对齐 ARM64 IL2CPP，支持应用内一键检查并下载最新 Release APK。
- **微信小游戏（AppID: `wx8e52128359dceac9`，横屏 `landscape`）**：`WeChatLite` LDR 渲染，60fps，本地存储走 `SaveService`（`wx.setStorageSync`），内置 CADPA `8+` 适龄提示与用户隐私保护指引，自动屏蔽 Android 更新逻辑与外链。
- **实时多人共锻工坊（`server/` + `Scripts/Multiplayer/`）**：2–4 人同屏 3D 铁匠化身、1.8 秒延迟补偿「双锤合鸣」、预设快捷信号、房主自动迁移；**支持零部署本机开服（Android 内置双栈 IPv6+IPv4 WebSocket 服务端 + UDP 局域网自动发现 + `ft://` 一键口令）**，同时也保留 Node.js / Docker / Cloudflare Workers 云端方案（详见 [`server/README.md`](server/README.md)）。
- **轻量预览版：`minigame/` + `web/`**：保留用于浏览器快速试玩与核心引擎规则测试。

---

## 主线：`unity-project/`（Unity 2022.3.62f2 + URP 3D 第一人称工坊）

### 架构概览
- **核心逻辑层（纯 C#，零 UnityEngine 依赖）**：`Assets/_Project/Scripts/Core/`
  - `ForgeEngine.cs`、`ForgeData.cs`、`ForgeModels.cs`、`SwordForms.cs`
  - 独立单元测试：`unity-project/tests/ForgeTax.Core.Tests/ForgeCoreTests.cs`
- **3D 工坊与交互层**：`Assets/_Project/Scripts/Workshop/`
  - `ForgeGameController.cs`、`SwordModelLibrary.cs`（78 种精雕多材质 3D 剑模型）、`WorkshopCameraRig.cs`、`AnvilSwordVisual.cs`、`FirstPersonHeldSword.cs`、`SwordRackStation.cs`、`DragonAltarStation.cs`、`StarterRelicTableStation.cs`、`VendingMachineStation.cs`、`WorkshopSceneDressing.cs`
- **UI / 合规 / VFX / Audio / 平台适配**：
  - `Scripts/UI/`（统一锻铁黄铜暗金主题：`MainMenuOverlay`、`SettingsOverlay`、`SwordCodexOverlay`、`RelicCodexOverlay`、`ComplianceOverlay`、`MinimalHudController`）
  - `Scripts/Platform/`（`SaveService.cs`、`WeChatAdService.cs`、`AppUpdateManager.cs`）
  - `Scripts/Audio/`、`Scripts/VFX/`、`Shaders/`
- **项目级架构指引与 AI 规约**：
  - [`AGENTS.md`](AGENTS.md) — 双端能力矩阵（单一事实源 `PlatformFeatureFlags.cs`）、硬约束与必跑测试。
  - [`docs/platform_architecture.md`](docs/platform_architecture.md) — 分层架构图、微信纯单机隔离原则、手机公网 IPv6 直连方案与 Android 高精画质路线。
  - [`.agents/skills/forgetax-game-ui-design/SKILL.md`](.agents/skills/forgetax-game-ui-design/SKILL.md) — UI 视觉 Token、零重叠 `LayoutGroup` 规约、安全区与微信胶囊留白、3D 沉浸交互与合规清单。
  - [`.agents/rules/forgetax-ui-and-build-rules.md`](.agents/rules/forgetax-ui-and-build-rules.md) — 受保护资产、双平台差异与构建验证规则。
- **微信提审合规材料**：
  - [`docs/wechat_review_compliance.md`](docs/wechat_review_compliance.md) — 可直接粘贴到微信 MP 后台的 CADPA 适龄提示（8+/12+）与用户隐私保护指引文案。

### 验证与构建
- **核心引擎单元测试**：`node test-engine.js`（9/9 通过）
- **Unity 打开与构建**：使用 **Unity 2022.3.62f2** 打开 `unity-project/`。
  - 菜单：`ForgeTax/Build/Build Android APK (高精 App 版)`
  - CLI：`ForgeTax.Editor.ForgeBuildTool.BuildAndroidApkCli -forgeProfile AppHigh -customBuildPath Builds/Android/ForgeTax_AppHigh.apk`
  - URP 与小游戏默认配置同步：`ForgeTax.Editor.ForgeBuildTool.SyncUrpAssetsForRepoCli`
- **Android 最新发布包**：[GitHub Releases](https://github.com/zhengziyi0117/forgetax/releases)
