# 《铁匠造剑铺》Unity 2022.3 LTS（URP 3D + C#）Mac 开发与 3D 资产替换指南

> 微信小游戏 AppID：`wx8e52128359dceac9` · 游戏名：**铁匠造剑铺**（Steam《ForgeTax / 铸剑纳贡》忠实复刻，无任何合成玩法）

---

## 一、Mac 上 3 步快速跑通（5 分钟内可玩）

### 第 1 步：安装 Unity Hub 与 Unity 2022.3 LTS
1. 前往 [unity.com/download](https://unity.com/download) 下载并安装 **Unity Hub（Apple Silicon / Intel 对应版本）**。
2. 在 Unity Hub → **Installs** → **Install Editor** 中安装任意 **`2022.3.x LTS`**（推荐 `2022.3.55f1` 或最新 2022.3 LTS）。
3. **务必勾选模块**：
   - ✅ **WebGL Build Support**（导出微信小游戏必需）
   - ✅ **Mac Build Support (IL2CPP)**（本地调试推荐）

### 第 2 步：拉取仓库并用 Unity Hub 打开工程
```bash
cd ~/你的工作目录/tiejiang-zaojianpu
git pull origin main
```
打开 Unity Hub → 点击 **Add** → **Add project from disk** → 选择：
```
tiejiang-zaojianpu/unity-project
```
> 首次打开 Unity 会自动解析 `Packages/manifest.json` 中的 URP `14.0.11` 与 uGUI，大约需要 1~2 分钟。

### 第 3 步：一键生成工坊主场景并试玩
1. 进入 Unity 编辑器后，点击顶部菜单栏：
   - 先点 **`ForgeTax → 2. 配置 URP 暗黑工坊光照与微信构建预设`**
   - 再点 **`ForgeTax → 1. 一键生成工坊主场景 (Build Workshop Scene)`**
2. 点击顶部 **Play (▶)** 按钮即可立即游玩完整 ForgeTax 24 天契约循环！

### 操作说明（编辑器 / 桌面测试）
| 按键 / 操作 | 功能 |
|---|---|
| `A` / `D` 或左右方向键 / 屏幕左右箭头 | 第一人称平滑旋转切换 4 大工坊工位（铁砧概率板 / 熔炉与24天日历 / 巨龙铁栏与贡铃 / 遗物售卖机与幽灵角） |
| `Space` 或点击铁砧/剑身 | 落锤锻造（1000 签牌五态精确概率，10 锤充能触发 4 秒入神 0% 碎剑狂敲） |
| `F` 或点击熔炉 | 熔炉预热（仅未敲过的 +0 新剑可用，前 3 锤免碎） |
| `Q` / `E` 或底部「换剑」按钮 | 切换当前剑架上的剑 |
| `R` | 使用「悔恨的发条」回溯上一锤结果 |
| 点击贡台 / 黄铜贡铃 / 售卖机投剑口 | 放剑上贡台、摇铃结算、投实体剑换剑币（售卖机严格只收剑不收金币） |

---

## 二、零代码替换高质量 3D 模型（升级到 Steam 级暗黑工坊画质）

工程内所有 9 个核心工坊物件根节点都已挂载 **`AssetSwapAnchor`** 组件：
- `WorkshopRoom`（暗黑石砌工坊房间）
- `Anvil`（铁砧）
- `Hammer`（锻造锤）
- `Sword`（铁砧上的剑）
- `Furnace`（熔炉）
- `DragonBars`（漆黑巨龙铁栏）
- `TributeBell`（黄铜贡铃）
- `VendingMachine`（工业风遗物售卖机）
- `GhostMerchant`（幽灵商人斗篷角）

### 替换方法（无需改一行 C# 代码）
1. 将从 **Unity Asset Store / Sketchfab / Poly Haven** 下载的 `.fbx` / `.glb` / `.prefab` 资源拖进 `Assets/_Project/Art/`。
2. 在 Hierarchy 中选中对应节点（例如 `Anvil`），在 Inspector 中找到 **`AssetSwapAnchor`**。
3. 把真实 3D 模型 Prefab 拖进 **`Custom Model Prefab`** 槽位，微调 `Model Local Position / Rotation / Scale`。
4. 灰盒占位模型（`*_Placeholder`）会**自动隐藏**，真实模型立刻生效并保留所有点击交互与光照！

### 推荐的高性价比 / 免费 3D 素材包（适配 URP 暗黑铁匠工坊）
- **铁匠工坊与石墙环境**：Unity Asset Store 搜 *Medieval Blacksmith Forge*、*Low Poly Dungeons Lite*（免费）、Poly Haven 免费石砖/铸铁 PBR 材质（4K CC0）。
- **铁砧 / 铁锤 / 熔炉**：Sketchfab（CC-BY / CC0）搜 *Blacksmith Anvil*、*Medieval Forge Furnace*（导出 `.fbx` 或用 Unity `glTFast` 导入 `.glb`）。
- **中世纪长剑与发光圣剑**：Unity Asset Store 搜 *Free Medieval Weapons* / *RPG Fantasy Swords Pack*。
- **工业风自动售卖机 & 黄铜摇铃**：Sketchfab 搜 *Retro Vending Machine*、*Brass Service Desk Bell*。

---

## 三、接入微信小游戏官方 Unity 转换插件并导出（AppID: `wx8e52128359dceac9`）

工程代码已预先做好 `#if WEIXINMINIGAME && !UNITY_EDITOR` 条件编译隔离（含 `WeChatAdService.cs` 激励视频封装与 `SaveService.cs` 微信本地存档），在 Mac 编辑器下可零报错直接开发；需要真机提审微信小游戏时按以下步骤操作：

1. 在 Unity 顶部打开 **`Window → Package Manager`**。
2. 点击左上角 **`+` → `Add package from git URL...`**，粘贴微信官方转换插件地址：
   ```
   https://github.com/wechat-miniprogram/minigame-unity-webgl-transform.git
   ```
   > 如国内访问 GitHub 较慢，可从 [微信小游戏 Unity 插件文档](https://github.com/wechat-miniprogram/minigame-unity-webgl-transform) 下载 `.unitypackage` 直接拖入工程。
3. 安装后顶部菜单会出现 **`微信小游戏 → 转换小游戏`**：
   - **游戏 AppID**：填 `wx8e52128359dceac9`
   - **游戏名**：填 `铁匠造剑铺`
   - **首包资源加载方式**：推荐「小游戏分包」或「CDN」
   - **游戏方向**：选 **Landscape（横屏 16:9）**，与 Steam ForgeTax 第一人称工坊视角完全一致
   - **PlayerSettings → Scripting Define Symbols** 中自动包含 `WEIXINMINIGAME`（插件会自动激活 `WeChatAdService` 与 `SaveService` 的微信真机分支）
4. 在微信公众平台（`mp.weixin.qq.com`）开通流量主后，将激励视频 `adUnitId` 填入场景中 `ForgeGameController` 上的 **`WeChatAdService`** 组件字段即可上线变现。

---

## 四、工程目录结构速览

```
unity-project/
├── Packages/manifest.json                    # Unity 2022.3 LTS + URP 14.0.11 + uGUI
├── ProjectSettings/                          # Unity 2022.3.55f1 工程与 WebGL 预设
├── Assets/_Project/Scripts/
│   ├── Core/                                 # 纯 C# 核心（零 UnityEngine 依赖，可独立单测）
│   │   ├── ForgeTax.Core.asmdef
│   │   ├── ForgeData.cs                      # 31行1000签表、24天贡额、20件遗物、幽灵商人、Boss常量
│   │   ├── ForgeModels.cs                    # 剑/遗物/状态/结果数据模型
│   │   └── ForgeEngine.cs                    # 完整 ForgeTax 引擎 + 无反射 JSON 存档（IL2CPP安全）
│   ├── Platform/
│   │   ├── IAdService.cs
│   │   ├── WeChatAdService.cs                # 微信激励视频封装 + Editor 即时 Mock
│   │   └── SaveService.cs                    # WX Storage / PlayerPrefs 跨平台存档
│   ├── Workshop/                             # 第一人称 3D 工坊与世界空间 UI
│   │   ├── AssetSwapAnchor.cs                # 一键拖入真实 3D 模型替换灰盒
│   │   ├── WorkshopCameraRig.cs              # 4工位平滑旋转 + 落锤震屏 + 入神FOV冲击
│   │   ├── AnvilSwordVisual.cs               # +0~+30 发光分级 + 预热红热 + 入神金光 + 火花粒子
│   │   ├── DiegeticWallProbBoard.cs          # 铁砧后石墙世界空间实时概率黑板 & 10格入神槽
│   │   ├── DiegeticCalendarBoard.cs          # 墙面24天纸质日历（红X/蓝商/金龙标记）
│   │   ├── DragonAltarStation.cs             # 漆黑铁栏 + 红竖瞳龙眼 + 3道红爪痕 + 贡台与黄铜铃
│   │   ├── VendingMachineStation.cs          # 工业遗物售卖机（实体剑投币口 + 00剑币数码管）
│   │   └── ForgeGameController.cs            # 主控制器（键鼠/触控/射线交互/自动存档）
│   ├── UI/
│   │   └── MinimalHudController.cs           # 极简角落 HUD + 底部工位快捷栏 + 弹窗
│   └── Editor/
│       └── WorkshopSceneBuilder.cs           # 菜单一键生成完整 3D 工坊场景与 URP 预设
└── tests/ForgeTax.Core.Tests/
    └── ForgeCoreTests.cs                     # 纯 C# 单元测试（111 项断言全通过）
```
