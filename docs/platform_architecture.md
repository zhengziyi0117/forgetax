# ForgeTax 双端架构规划（Android App vs. 微信小游戏）

本文档梳理《铁匠造剑铺》的代码分层、双端功能边界、手机公网 IPv6 直连方案及 Android 高精画质演进路线，是仓库唯一权威架构说明。入口规则见根目录 [`AGENTS.md`](../AGENTS.md)。

---

## 1. 分层架构总览

```mermaid
flowchart TD
    UI["UI 层 (MainMenu / Pause / Settings / Compliance / CoopLobby*)"]
    MP["Multiplayer 层* (CoopSession / EmbeddedHost / LanDiscovery / Avatar / Bridge)"]
    WS["Workshop 层 (ForgeGameController / ForgeQualityProfile / Models / Lighting)"]
    CORE["Core 层 (ForgeEngine / ForgeData / 纯 C# 零 UnityEngine 依赖)"]
    PLAT["Platform 层 (PlatformFeatureFlags / SaveService / SettingsStore / AppUpdate* / WeChatAd**)"]
    SRV["备用 server/ (Node.js 双栈 IPv6 / Docker / CF Workers)*"]

    UI --> PLAT
    UI --> WS
    UI -.->|仅 Android/Desktop| MP
    MP --> PLAT
    MP --> WS
    MP -.->|可选云端中转| SRV
    WS --> CORE
    WS --> PLAT
```

- `*` 表示 **仅 Android App / Desktop / Editor 启用**（`PlatformFeatureFlags` 门控）。
- `**` 表示 **仅微信小游戏启用**。

---

## 2. 为什么这样划分双端？

### 微信小游戏（WeChat MiniGame）— **纯单机、轻量稳定、过审优先**
- **不支持多人联机**：微信小游戏沙盒无法开启 TCP/UDP 监听端口（无法零部署本机开服与局域网发现），且实时联机涉及社交/UGC 审核成本。通过 `PlatformFeatureFlags.SupportsCoopMultiplayer = false` **完全隐藏** 标题页、暂停菜单与 `CoopWorkshopBridge` / `CoopHudOverlay`。
- **不支持自动更新**：微信严禁小游戏内展示外部 APK 下载链接或更新提示。`PlatformFeatureFlags.SupportsAppAutoUpdate = false` 彻底移除「版本与更新」页签与小红点。
- **硬锁轻量 LDR 渲染**：`PlatformFeatureFlags.SupportsHighFidelityProfile = false` 强制锁定 `WeChatLite`（`m_SupportsHDR: 0`，60fps），杜绝 WebGL2 + MSAA 下的 HDR FBO 崩溃并控制首包体积。
- **完整保留**：单机全部锻造/遗物/图鉴/巨龙终局流程、激励视频广告、本地存储（`wx.setStorageSync`）及 CADPA `8+` 适龄提示与隐私保护指引。

### Android 独立 App（`com.forgetax.blacksmith`）— **完整体验、零部署联机、高精画质**
- **完整多人共锻（2–4 人）**：标题页与暂停菜单均开放入口，支持 3D 铁匠化身、双锤合鸣（1.8s 窗口 + 最高 350ms RTT 补偿）、6 预设快捷信号、断线重连快照恢复、房主自动迁移。
- **零部署本机开服（局域网 + 公网 IPv6 双栈）**：内置 `EmbeddedCoopHostServer` + `CoopLanDiscovery` + `ft://` 口令。
- **应用内自动更新**：直连公开仓库 [`zhengziyi0117/forgetax`](https://github.com/zhengziyi0117/forgetax/releases) 自动检测并下载最新 `ForgeTax_AppHigh.apk`。
- **高精画质 `AppHigh`**：无微信首包体积枷锁，开启 HDR、4× MSAA、各向异性过滤、更高 LOD 与像素灯数量。

---

## 3. 手机公网 IPv6 直连原理与实战

国内三大运营商 **4G/5G 蜂窝网络** 和绝大多数 **家庭宽带** 已分配公网 IPv6（前缀 `2000::/3`，如 `240e:` / `2409:` / `2408:`）。只要双方具备公网 IPv6，就可以 **完全绕开云服务器、域名和备案** 直接点对点联机：

1. **房主开服**：`EmbeddedCoopHostServer` 绑定 `TcpListener(IPAddress.IPv6Any, 8787)` 并设置 `DualMode = true`（系统不支持 IPv6 时自动回退 IPv4）。
2. **地址发现与切换刷新**：自动遍历网卡筛选非 link-local 的 `2000::/3` 公网 IPv6 和局域网 IPv4（`192.168.x.x` / `10.x.x.x` / `172.16-31.x.x`）。手机从 Wi-Fi 切换到 4G/5G 后，点击大厅里的 **「刷新网络」** 即可立刻更新公网 IPv6 地址。
3. **一键口令格式**：
   - 局域网：`ft://192.168.1.8:8787/HTRM59`
   - 公网 IPv6：`ft://[240e:390::1]:8787/HTRM59`
   - 好友粘贴后 `CoopSessionManager.TryParseInviteLink` 自动识别协议、IPv6 方括号与 6 位房号。
4. **常见网络边界**：
   - **同 Wi-Fi / 热点**：优先用 UDP `8788` 自动发现（<5ms）。
   - **校园网 / 公司路由器防火墙拦截**：可能阻断入站 TCP `8787`，此时切换 4G/5G 流量或改用 `server/node/index.js`（家用电脑/NAS）或 `server/cloudflare/` 中转。

---

## 4. Android `AppHigh` 高精画质分层路线

### 已落地（当前生效）
- 独立 URP 管线资产 `ForgeTax_URP_AppHigh.asset`（`m_SupportsHDR: 1`、`m_MSAA: 4`、`m_SoftShadowsSupported: 1`、`m_AdditionalLightsPerObjectLimit: 8`）。
- `ForgeQualityProfile.cs` 在 `AppHigh` 下动态开启：
  - `QualitySettings.anisotropicFiltering = AnisotropicFiltering.ForceEnable`
  - `QualitySettings.lodBias = 1.5f`
  - `QualitySettings.pixelLightCount = 8`
  - `QualitySettings.softParticles = true`
  - `QualitySettings.antiAliasing = 4`
- 微信小游戏 `WeChatLite` 下自动关闭各向异性与软粒子，硬锁 LDR 保证帧率与兼容性。

### 下一步可放开的 Android 专属画质（不影响微信小游戏包体）
由于用户已明确 **Android APK 可接受更大体积**，后续可通过 Unity **Platform-specific Texture/Audio Import Overrides**（仅改 Android 覆写，不动 WebGL 默认值）独立升级：
1. **贴图分辨率**：Android 覆写 `maxTextureSize = 2048` + `ASTC 6x6`，WebGL 保持 `512/1024`。
2. **音频质量**：Android 覆写 `Vorbis 70%–85%` / `44.1kHz`，WebGL 保持紧凑压缩。
3. **更精细法线与金属环境贴图**：为铁砧、78 把剑与遗物陈列架增加高分细节贴图，并按 `SupportsHighFidelityProfile` 条件加载。

---

## 5. 代码审计与门控收口清单

所有端差异现已集中收口于 [`PlatformFeatureFlags.cs`](../unity-project/Assets/_Project/Scripts/Platform/PlatformFeatureFlags.cs)：
- `AppUpdateManager.IsSupportedOnCurrentPlatform` → `PlatformFeatureFlags.SupportsAppAutoUpdate`
- `EmbeddedCoopHostServer.IsSupportedOnCurrentPlatform` → `PlatformFeatureFlags.SupportsLocalHostAndIpv6`
- `CoopLanDiscovery.IsSupportedOnCurrentPlatform` → `PlatformFeatureFlags.SupportsLocalHostAndIpv6`
- `MainMenuOverlay` → 仅当 `SupportsCoopMultiplayer` 创建「多人共锻」按钮
- `MinimalHudController` → 仅当 `SupportsCoopMultiplayer` 初始化 `CoopHudOverlay`、打开 `CoopLobbyOverlay` 及展示暂停菜单「多人共锻」按钮
- `ForgeGameController` → 仅当 `SupportsCoopMultiplayer` 挂载 `CoopWorkshopBridge`
- `ForgeQualityProfile` & `SettingsOverlay` → 仅当 `SupportsHighFidelityProfile` 允许切换 `AppHigh` 并保存偏好至 `SaveService`
