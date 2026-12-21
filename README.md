# 铁匠造剑铺（ForgeTax 铸剑纳贡）

微信小游戏（AppID: `wx8e52128359dceac9`，横屏 `landscape`）双版本仓库：

- **主线版本：`unity-project/`**（Unity 2022.3.55f1 + URP + 微信小游戏转换 SDK `com.qq.weixin.minigame`）— 近期迭代（v16–v21）均在此目录进行。
- **轻量预览版：`minigame/` + `web/`**（本地打包 Three.js WebGL + 程序化 PBR 纹理，零外网 CDN，`minigame/` 主包仅 ~1.0 MB）— 保留用于浏览器快速试玩与引擎规则验证。

---

## 主线：`unity-project/`（Unity 2022.3 + URP 3D 第一人称工坊）

### 架构概览
- **核心逻辑层（纯 C#，零 UnityEngine 依赖）**：`Assets/_Project/Scripts/Core/`
  - `ForgeEngine.cs`、`ForgeData.cs`、`ForgeModels.cs`、`SwordForms.cs`
  - 独立单元测试：`unity-project/tests/ForgeTax.Core.Tests/ForgeCoreTests.cs`
- **3D 工坊与交互层**：`Assets/_Project/Scripts/Workshop/`
  - `ForgeGameController.cs`（总控、防卡死挥锤循环、实剑搬运闭环、存档节流与场景引用缓存）
  - `SwordModelLibrary.cs`（统一加载 `Resources/Models/Swords/` 全 78 种精雕多材质 3D 剑模型并驱动 PBR / 预热 / 入神 / 大成功光效）
  - `WorkshopCameraRig.cs`、`AnvilSwordVisual.cs`、`FirstPersonHeldSword.cs`、`SwordRackStation.cs`、`DragonAltarStation.cs`、`StarterRelicTableStation.cs`、`VendingMachineStation.cs`、`DiegeticWallProbBoard.cs`、`DiegeticCalendarBoard.cs`、`WorkshopHoverAndBeacon.cs`
- **UI / VFX / Audio / Shader / 平台适配**：
  - `Scripts/UI/`（移动端安全区 HUD、虚拟摇杆、触摸视角、微信触摸桥接与 Path B watchdog 保护）
  - `Scripts/VFX/`（粒子与预热发光反馈、`SwordHeatVfx.cs`、`ForgeVfxManager.cs`、`RelicAuraVfx.cs`、`TributeVfxController.cs`）
  - `Scripts/Audio/WorkshopAudioManager.cs`（统一 BGM + 熔炉环境音 + 锻造/龙吼音效，支持微信 WebAudio 解锁与切前台恢复）
  - `Shaders/`（`ForgeWorkshopLit.shader`、`CoalGlow.shader`、`GhostTranslucent.shader`、`VfxParticle.shader`，针对 WebGL2/移动端优化）
  - `Scripts/Platform/`（`SaveService.cs`、`WeChatAdService.cs`）
- **3D 建模与音频生成工具**：`tools/generate_sculpted_swords.py`（纯 Python 生成全 78 种形态精雕 3D 剑 `.obj` + `.meta`）、`tools/generate_dragon_claw.py`、`tools/generate_forge_audio.py`

### 打开与构建
1. 使用 **Unity 2022.3.55f1** 打开 `unity-project/` 目录（详见 [docs/unity_mac_setup.md](docs/unity_mac_setup.md)）。
2. 主场景：`unity-project/Assets/_Project/Scenes/WorkshopMain.unity`。
3. 编辑器验证菜单：`ForgeTax/VFX/Run Sanity Checks` 以及 `WorkshopGameplayProbe`。
4. 导出微信小游戏需配置 `com.qq.weixin.minigame` SDK 与 `Assets/_Project/Config/WeChatMiniGameConfig.json`（AppID `wx8e52128359dceac9`）。

---

## 轻量预览版：`minigame/` + `web/`（Three.js 16:9 全景工坊）

### 核心亮点
- **一屏全景工坊（零切换直点操作）**：
  - **左翼**：石拱 3D 熔炉（点炉膛直接插剑烧红，获前 3 锤免碎预热）、实体 3D 备剑架、第 3/6/9… 天现身的发光 3D 幽灵商人。
  - **中景**：前景伦敦式倒角 3D 铁砧 + 菱形血槽长剑 + 铜环皮柄重锤；中后景红金绒布贡台（实体摆剑）、`LatheGeometry` 黄铜按铃（直接点铃摇铃结算）、锻铁铆钉栅栏与暗窟中呼吸发光的雕刻巨龙、左侧 24 天契约日历。
  - **右翼**：3 联玻璃展柜 3D 遗物售卖机（投入任意 1 把实体剑 = 1 剑币）+ 上方 8 格 3D 遗物陈列架，支持平滑运镜拉近检视。
- **完整 ForgeTax 肉鸽内核（9/9 自动化引擎测试通过）**：
  - `+0 ~ +30` 31 行原作核实 1000 签五态表（破坏 / 损伤 / 维持 / 成功 / 大成 ×2.5），左上角暗色半透明概率板实时明牌显示。
  - 熔炉预热前 3 锤免碎、同一把剑 10 锤充能触发 4 秒「入神」狂敲（破坏率 0% + 镜头推近 + 火花飞溅）。
  - 24 天贡额曲线（Day 1 `1,800G` → Day 24 `4,000,000G`）、3 次龙怒覆灭、幽灵商人黑市、第 24 天 4000 血巨龙终局战（`+30` 解锁「弑龙圣斩」）与无尽模式。
  - 预留可选 IAA 激励视频接口（微信端 `wx.createRewardedVideoAd`，网页端 2 秒模拟）。

### 预览与测试
- **引擎单元测试（Node.js）**：`node test-engine.js`
- **微信开发者工具**：导入 `minigame/` 目录（`game.json` 已配置 `"deviceOrientation": "landscape"`，`project.config.json` 已预填 AppID `wx8e52128359dceac9`）。
- **浏览器 16:9 试玩**：在仓库根目录运行 `python3 -m http.server 8765`，打开 `http://127.0.0.1:8765/web/index.html`。

## 实机验收截图（1280×720 WebGL）

- `preview-screenshots/landscape-01-panorama.png` — 16:9 全景工坊（熔炉/备剑架/铁砧/贡台黄铜铃/铁栏巨龙/遗物机与 8 格架同屏）
- `preview-screenshots/landscape-02-preheat-frenzy.png` — 预热 + 4 秒入神狂敲（破坏 0.0% + 金色火花）
- `preview-screenshots/landscape-03-relic-focus.png` — 右侧 3D 遗物售卖机 & 8 格陈列架运镜拉近
- `preview-screenshots/landscape-04-starter-modal.png` — 第 1 天 16:9 横排 3 选 1 初始遗物弹窗
- `preview-screenshots/landscape-05-dragon-boss.png` — 第 24 天 16:9 屠龙终局战（第一人称 +30 神剑挥斩）
