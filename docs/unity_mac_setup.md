# 铁匠造剑铺（ForgeTax 1:1 复刻）— Unity 2022.3 LTS Mac 开发与微信小游戏导出指南

本工程位于仓库 `unity-project/`，已预置：
- **官方微信小游戏 Unity 转换插件（UPM）**：`com.qq.weixin.minigame`（`https://github.com/wechat-miniprogram/minigame-tuanjie-transform-sdk.git`），已写入 `Packages/manifest.json`，`WeChatAdService.cs` 与 `SaveService.cs` 均已对照 `Runtime/WXBase.cs` 实测 API（`WX.InitSDK`、`WX.CreateRewardedVideoAd`、`WX.StorageSetStringSync` 等）核验。
- **1:1 ForgeTax 核心系统（零引擎依赖 C#）**：31 行 1000 签概率表（`+0`~`+30`）、大成功 `×2.5` 永久叠加、熔炉 3 锤免碎预热、10 锤 4 秒入神（0% 碎剑）、全部 **24 个原作遗物 + 2 个扩展复制遗物（共 26 个）**、实体剑换遗物售卖机、24 天巨龙纳贡与 3 怒气判定、每 3 天幽灵商人（含悔恨发条）、第 24 天屠龙战与无尽模式、程序化 WebGL 音效（`WorkshopAudio.cs`）。
- **已内置真实 3D 模型与 Poly Haven CC0 PBR 贴图**：
  - `Assets/_Project/Models/`：8 套原生 `.obj` 雕刻模型（`Anvil.obj`、`Hammer.obj`、`Sword.obj`、`Furnace.obj`、`DragonBars.obj`、`TributeBell.obj`、`VendingMachine.obj`、`GhostMerchant.obj`），Unity 2022.3 原生零插件导入。
  - `Assets/_Project/Textures/`：9 张 Poly Haven CC0 1K PBR 贴图（中世纪红砖墙 `brick_*`、深色木纹 `wood_*`、锻铁锈蚀金属 `metal_*`，含 Albedo / Normal / Roughness）。
  - 全部工位依然保留 `AssetSwapAnchor`，你随时可以把 Asset Store / Sketchfab 下载的新 `.fbx`/`.obj` 拖入 Inspector 的 `Custom Model Prefab` 一键替换。

## Mac 上 3 步跑起来

1. **安装 Unity 2022.3 LTS**：在 **Unity Hub** 安装任意 `2022.3.x LTS`，务必勾选 **WebGL Build Support**。
2. **拉取仓库并打开工程**：
   ```bash
   git pull origin main
   ```
   在 Unity Hub 点击 **Add project from disk**，选择 `tiejiang-zaojianpu/unity-project`。首次打开会自动通过 UPM 拉取 `com.qq.weixin.minigame` 并导入全部 `.obj` 模型与 PBR 贴图。
3. **一键生成暗黑 3D 工坊与微信构建预设**：
   打开 Unity 后，在顶部菜单依次点击：
   - `ForgeTax → 2. 配置 URP 暗黑工坊光照与微信构建预设`
   - `ForgeTax → 3. 写入微信小游戏转换配置 (wx8e52128359dceac9)`
   - `ForgeTax → 1. 一键生成工坊主场景`
   然后直接点击 **Play** 即可试玩完整 1:1 循环（`A/D` 或方向键切换 4 工位，`F` 熔炉预热，`空格` 敲剑，`Q/E` 切剑）。

## 导出微信小游戏（AppID `wx8e52128359dceac9`）

1. 顶部菜单打开 **微信小游戏 → 转换小游戏**（由 `com.qq.weixin.minigame` 提供）。
2. 确认 AppID 为 `wx8e52128359dceac9`、游戏方向为 **横屏（Landscape）**、分辨率 `1280×720`。
3. 点击 **生成并转换**，用微信开发者工具打开导出的 `minigame/` 目录即可真机预览与提审。
