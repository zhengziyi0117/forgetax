# AGENTS.md — ForgeTax（铁匠造剑铺）工程准则与架构规范

本文件是仓库级最高优先级工程指南。所有开发者与 AI 助手在改代码前必须遵守以下原则。

## 1. 第一性工程原则（高标准、零垃圾、零补丁）

1. **沉浸优先，拒绝廉价菜单补丁**：
   - 本项目是第一人称 3D 沉浸式工坊游戏。凡能通过真实 3D 空间、物理交互、实体门廊、场景内物体直接完成的事情，**禁止**用 2D 弹窗、黑屏传送、假切换数据来糊弄。
2. **大改就彻底改，禁止留死代码和历史兼容层**：
   - 重构玩法或协议时，必须把废弃协议字段、废弃事件、废弃状态分支和兼容胶水代码**连根删干净**，不允许“先留着老逻辑防崩”的打补丁写法。
   - 不允许为了绕过旧代码限制而做“暂存/覆写本地引擎状态”之类的脆弱技巧。
3. **单一事实源**：
   - 平台能力差异统一通过 [`PlatformFeatureFlags.cs`](unity-project/Assets/_Project/Scripts/Platform/PlatformFeatureFlags.cs) 判断，禁止在业务/UI 里散落 `#if UNITY_WEBGL` / `#if WEIXINMINIGAME`。
   - 持久化统一走 `ForgeTax.Platform.SaveService`。

## 2. 仓库目录地图

| 路径 | 职责 |
|---|---|
| `unity-project/` | Unity 主工程（`2022.3.62f2` + URP `14.0.11`） |
| `unity-project/Assets/_Project/Scripts/Core/` | 纯 C# 核心规则引擎（零 `UnityEngine` 依赖，支持独立 `dotnet` 单测） |
| `unity-project/Assets/_Project/Scripts/Platform/` | 双端能力门控与存档适配 |
| `unity-project/Assets/_Project/Scripts/Multiplayer/` | **无缝 3D「铁匠街」多人联机**（`WorkshopStreetManager`、`RemoteWorkshopInstance`、`CoopWorkshopBridge`、`CoopSessionManager`、`EmbeddedCoopHostServer`、`RemoteBlacksmithAvatar`，仅 Android / Desktop 启用） |
| `unity-project/Assets/_Project/Scripts/Workshop/` | 3D 工坊工位、物理推门 `WorkshopDoorController`、剑模型库、满架地上吐剑、画质档位 |
| `unity-project/Assets/_Project/Scripts/UI/` | 运行时 UI（暗铁 / 黄铜 / 绯红主题，遵循 `.agents/skills/forgetax-game-ui-design/SKILL.md`） |
| `server/cloudrun/` | Google Cloud Run 免费联机中继站（`https://forgetax-coop.cloud.run`，零依赖 Node.js，严格 RFC 6455） |
| `server/node/` | 自托管 / 局域网双栈 IPv6+IPv4 联机服 + UDP 局域网发现 |
| `docs/` | 架构与微信小游戏提审合规文档 |

## 3. 无缝 3D「铁匠街」多人联机架构

多人联机采用 **真实 3D 物理连通工坊** 架构，绝不使用弹窗传送或覆写本地 `ForgeEngine`：

- **独立工坊 & 真实连通街道**：
  - 每位玩家拥有完全独立的 `ForgeEngine`、本地存档、金币、遗物、剑架与单人份龙税额度。
  - 进入多人房间后，`WorkshopDoorController` 将北墙 `Wall_North_Anvil` 沿拱门 `NorthWall_ArchedDoor` 切开真实门洞并挂载可旋转 106° 的 3D 实木门扇与街道门牌；`WorkshopStreetManager` 在门外构建石板路、木梁顶棚、暖光街灯与铁栅门，并在规范街道槽位（Slot 0/1 隔街正门相对，Slot 2/3 沿街延伸）实例化每位队友的真实 3D `RemoteWorkshopInstance`。
  - 玩家本地工坊始终位于 Unity 场景原点 `(0, 0, 0)`，远程工坊通过严格刚体相对变换 `Inv(T(localSlot)) * T(remoteSlot)` 放置，所有玩家化身位姿统一在规范街道世界坐标系下同步。
  - `WorkshopCameraRig` 通过多区域连续可行走求解器，让玩家推开木门后直接跨过门槛走上石板街、推开队友大门走入对方工坊。
- **实时同步与边界规则**：
  - **门扇同步**：任何玩家都可从门内或街外推开/关上任意工坊的 3D 大门（`door_state` 实时广播）。
  - **顺剑 & 地上留剑**：可直接从队友 3D 剑架、地上、铁砧或贡台顺走宝剑（房主侧权威移除，防复制刷剑），扛回自家工坊；站在队友工坊内放下手中宝剑会直接落到对方工坊地板上（`gift_sword`）。
  - **遗物保护**：队友工坊的遗物、售卖机、初始遗物、幽灵商人、熔炉与纳贡金钟仅供瞄准查看，禁止改动。
  - **锻造者署名 & 3D 亮剑**：每把剑持久化 `Sword.ForgedBy`，瞄准与手持卡片均展示锻造者；手持宝剑可触发 3D 头顶旋剑亮剑广播。
  - **全员敲钟进下一天**：多人房间内敲响自家金钟进入就绪状态（门牌变金），全员就绪后同步结算进入下一天（`advance_day`）。

## 4. 双端能力矩阵（`PlatformFeatureFlags.cs`）

| 能力 | Flag 属性 | Android App / Desktop | 微信小游戏（WeChat） |
|---|---|---|---|
| 纯单机锻造核心 | — | ✅ | ✅ |
| 3D 铁匠街多人联机（2–4 人） | `SupportsCoopMultiplayer` | ✅ | ❌ 纯单机，隐藏全部入口与桥接 |
| 本机开服（IPv6+IPv4）& 局域网发现 | `SupportsLocalHostAndIpv6` | ✅ | ❌ |
| GitHub Releases 应用内自动更新 | `SupportsAppAutoUpdate` | ✅ 固定签名证书无缝覆盖更新 | ❌ 严禁外链/更新弹窗 |
| 高精画质 `AppHigh` | `SupportsHighFidelityProfile` | ✅ 默认开启 | ❌ 硬锁 `WeChatLite` LDR 60fps |
| 微信激励视频广告 | `UsesWeChatRewardedAds` | ❌ | ✅ |
| 适龄提示（8+）& 隐私保护指引 | `RequiresComplianceUi` | ✅ | ✅ |

## 5. 资产与构建保护红线

1. **禁止手工直接编辑 `WorkshopMain.unity` YAML**（无本地 Unity Editor 重新序列化时易损坏 `level0` 资产；所有 3D 门洞切分、街道与远程工坊都在运行时干净构建）。
2. **禁止修改已有 `.meta` GUID**；每个新增 `.cs` / `.jslib` 必须配有全局唯一的 32 位小写十六进制 GUID `.meta`。
3. **禁止改动** `Models/Sword.obj`、`Textures/VFX/`、`ForgeTax_URP_Renderer.asset`、`UniversalRenderPipelineGlobalSettings.asset`；保持 `ForgeTax_URP_Asset.asset` 为 `m_SupportsHDR: 0`（微信 WebGL2 稳定性）。
4. **Android 正式签名不可变**：Release APK 必须使用 GitHub Secrets 中永久保存的 Release Keystore（SHA-256 指纹 `DD:A8:3F:82:...`），确保应用内自动更新持续可用。

## 6. 必跑验证清单

```bash
node test-engine.js          # 核心规则 9/9 单测
node server/test-coop.js     # 铁匠街无缝联机 10/10 严格 RFC 6455 E2E（含 IPv6 [::1]）
```

发布前还必须通过：
- C# `ForgeTax.Core` 全量单测（57,600+ 用例 0 失败）
- 全仓库 `unity-project/Assets/**/*.meta` **0 重复 GUID** 校验
- GitHub Actions `build-android.yml`（0 C# 编译错误、永久签名证书校验、4 个 `arm64-v8a/*.so` 16KB ELF 对齐、`level0` 完整性校验）
