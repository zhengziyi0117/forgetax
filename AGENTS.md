# AGENTS.md — ForgeTax（铁匠造剑铺）工程与双端架构指南

本文件为所有开发者与 AI 编程助手提供仓库级最高优先级指引。**修改功能前请先确认双端能力边界。**

## 1. 仓库目录地图

| 路径 | 用途 |
|---|---|
| `unity-project/` | 主线工程（Unity `2022.3.62f2` + URP `14.0.11`） |
| `unity-project/Assets/_Project/Scripts/Core/` | 纯 C# 核心逻辑（零 `UnityEngine` 依赖，可独立单测） |
| `unity-project/Assets/_Project/Scripts/Platform/` | 双端能力门控与平台适配（**核心边界层**） |
| `unity-project/Assets/_Project/Scripts/Multiplayer/` | 2–4 人实时共锻（**仅 Android / Desktop 启用**） |
| `unity-project/Assets/_Project/Scripts/Workshop/` | 3D 工坊、交互、模型与画质档位 |
| `unity-project/Assets/_Project/Scripts/UI/` | 运行时 UI（暗铁 / 黄铜 / 绯红主题） |
| `server/` | 零依赖 Node.js / Docker / Cloudflare Workers 备用中转服 |
| `docs/` | 架构、微信提审合规与设计参考文档 |
| `.agents/` | 项目级 UI 设计 Skill 与构建规则 |
| `minigame/` + `web/` | 轻量 Three.js 预览与规则验证 |

## 2. 双端能力矩阵（单一事实源：`PlatformFeatureFlags.cs`）

所有端差异 **必须** 通过 [`PlatformFeatureFlags.cs`](unity-project/Assets/_Project/Scripts/Platform/PlatformFeatureFlags.cs) 判断，禁止在 UI 或玩法脚本里零散写 `#if UNITY_WEBGL` / `#if WEIXINMINIGAME`。

| 能力 | Flag 属性 | Android App / Desktop | 微信小游戏（WeChat） |
|---|---|---|---|
| **纯单机锻造核心** | — | ✅ | ✅ |
| **实时多人共锻（2–4 人）** | `SupportsCoopMultiplayer` | ✅ 标题页 / 暂停菜单均开放 | ❌ **纯单机，隐藏全部入口与桥接** |
| **手机本机开服（双栈 IPv6+IPv4）& 局域网自动发现** | `SupportsLocalHostAndIpv6` | ✅ 内嵌 `8787` WS + UDP `8788` | ❌ 沙盒不支持原始 TCP/UDP |
| **GitHub Releases 自动更新** | `SupportsAppAutoUpdate` | ✅ 设置第 3 页签 + 红点提示 | ❌ **严禁外链/更新弹窗/下载提示** |
| **高精画质 `AppHigh`（HDR / 4xMSAA / 各向异性 / 放开包体）** | `SupportsHighFidelityProfile` | ✅ 默认开启，可实时切换轻量版 | ❌ **硬锁 `WeChatLite` LDR 60fps** |
| **微信官方激励视频广告** | `UsesWeChatRewardedAds` | ❌ | ✅ |
| **本地存档与偏好设置** | `SaveService` | ✅ `PlayerPrefs` | ✅ `wx.setStorageSync` |
| **适龄提示（8+）与隐私保护指引** | `RequiresComplianceUi` | ✅ | ✅ |

> 完整架构图、IPv6 公网直连原理及 Android 高精画质演进路线，请阅读 [**`docs/platform_architecture.md`**](docs/platform_architecture.md)。

## 3. 强约束（Hard Invariants）

1. **禁止修改 `unity-project/Assets/_Project/Scenes/WorkshopMain.unity`**（一切 UI、灯光、碰撞体改进走运行时脚本）。
2. **禁止修改已有 `.meta` GUID**；禁止改动 `Models/Sword.obj`、`Textures/VFX/`（`preview-screenshots/` 为本地渲染预览目录，已由 `.gitignore` 忽略，不提交入库）。
3. **禁止删除 `unity-project/Library/`**；禁止回滚已追踪的 `ForgeTax_URP_Renderer.asset` (+`.meta`) 与 `UniversalRenderPipelineGlobalSettings.asset` (+`.meta`)。
4. 每个新增 `.cs` / `.jslib` 必须配有唯一 32 位小写十六进制 GUID 的 `.meta` 文件。
5. 保持 `unity-project/Assets/_Project/Settings/ForgeTax_URP_Asset.asset` 为 `m_SupportsHDR: 0`（微信 WebGL2 LDR 稳定性）。
6. 持久化读写统一走 `ForgeTax.Platform.SaveService`，禁止直接写死 `PlayerPrefs`。
7. 微信小游戏与 Android UI 均遵循 [`.agents/skills/forgetax-game-ui-design/SKILL.md`](.agents/skills/forgetax-game-ui-design/SKILL.md)（`LayoutGroup` 零重叠、`BestFit`、`raycastTarget`、3D 沉浸零弹窗）。

## 4. 必跑验证命令

```bash
node test-engine.js          # 核心引擎 9/9 单测
node server/test-coop.js     # 联机服 10/10 E2E（含 ws://[::1] 双栈 IPv6）
```

在提交前还应完成：
- 全仓库 `unity-project/Assets/**/*.meta` **0 重复 GUID** 校验
- Unity 批处理 `ForgeTax.Editor.ForgeBuildTool.SyncUrpAssetsForRepoCli`（0 编译错误 + `liteRenderer/highRenderer` 完整）
- Android 出包时检查 4 个 `lib/arm64-v8a/*.so` 的 `PT_LOAD p_align=0x4000` 与 `level0` 完整性

## 5. 相关文档索引

- 双端架构与 IPv6 直连方案：[`docs/platform_architecture.md`](docs/platform_architecture.md)
- 微信小游戏审核合规（适龄提示 & 隐私指引）：[`docs/wechat_review_compliance.md`](docs/wechat_review_compliance.md)
- 备用联机服部署说明：[`server/README.md`](server/README.md)
- 游戏 UI 设计规范 Skill：[`.agents/skills/forgetax-game-ui-design/SKILL.md`](.agents/skills/forgetax-game-ui-design/SKILL.md)
- 构建与资源保护规则：[`.agents/rules/forgetax-ui-and-build-rules.md`](.agents/rules/forgetax-ui-and-build-rules.md)
