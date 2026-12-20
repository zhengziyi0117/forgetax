# 铁匠造剑铺 · 开源参考资料与玩法/数值调研

> 项目：微信小游戏「铁匠造剑铺」（AppID wx8e52128359dceac9），竖屏 2D 国风铸剑模拟。参考 Steam《铸剑吟》/《铸剑模拟器》。**严禁合成（merge）玩法。**
> 调研时间：2026-12-20（UTC+8）。下面列出的 GitHub 仓库都在当天用 GitHub API（\`api.github.com/repos/<owner>/<repo>\`）逐个查过，确认存在、没有 404。星数、语言、许可证和最近推送时间都是 API 返回的真实值（推送时间已换算成 UTC+8 日期）。

---

## 0. 项目现状（只读查看，没有改动任何源码）

\`/workspace/tiejiang-zaojianpu\` 的目录内容：

\`\`\`
minigame/
  game.js                 入口：require('./src/platform') + require('./src/main')
  game.json               deviceOrientation: portrait（竖屏）
  project.config.json     compileType: game, appid: wx8e52128359dceac9, libVersion 3.5.8
  assets/avatar.jpg
  src/audio.js            纯 WebAudio 合成音效（兼容 wx.createWebAudioContext）
  src/data.js             数值数据（见下）
  src/engine.js           （调研期间新出现）
  src/platform.js         （调研期间新出现）
web/                      空目录
preview-screenshots/      空目录
\`\`\`

- 技术栈：**原生 JS + CommonJS（require/module.exports）的微信小游戏**，没用引擎，也没有 package.json / README / TS 构建。所以下面的参考以"原生 Canvas 2D 写法"为主，TS/Vite 模板只作备选。
- 目前 **\`game.js\` 引用的 \`src/main.js\` 还不存在**，项目应该还在搭建中。
- **要注意**：\`src/data.js\` 现在的设计更接近 TapTap 上的《铸剑模拟器》（"一锤一命，铸剑纳贡"：敲剑有碎裂率、逐级强化 +N、每日纳贡 \`getDailyTribute\`、遗物架、幽灵商人），而不是《铸剑吟》那种多工序手工锻造。数据里有 13 阶名剑（粗铁坯 → 轩辕剑），每阶带 \`baseSuccess\` / \`baseShatter\` / \`gaugeSpeed\`；升级项有"鼓风增效、黄金区扩大、锤艺精进（成功率/碎裂率）"等。这不算合成玩法，但它是**概率强化/风险博弈**的路线。如果老板要的是《铸剑吟》式的"工序手感 + 客单需求"，需要和队友确认方向。下面第 3 节给的是工序型方案，可以和现有数据并存：名剑阶位可以当作"图纸/订单等级"来用。

---

## 1. 微信小游戏脚手架与 Canvas 2D 模板（已核实）

| 仓库 | ★ | 语言 | 许可证 | 最近推送 | 可借鉴点 |
|---|---|---|---|---|---|
| https://github.com/wechat-miniprogram/minigame-demo | 189 | JS | 无 | 2026-03-26 | 官方 API 示例集。\`miniprogram/js/api/AD/createRewardedVideoAd\` 演示了激励视频的 create/load/show/onClose(\`res.isEnded\` 判断是否看完)/失败后重新 load；\`storage-fileSystem/storage\` 演示了存储读写。适合直接抄 API 用法 |
| https://github.com/wechat-miniprogram/miniprogram-game-quickstart | 13 | JS | MIT | 2018-09-06 | 官方"打飞机"入门模板，也是开发者工具新建小游戏时的默认工程。结构是 \`game.js/game.json/js/\`，和本项目一致。年代较早 |
| https://github.com/finscn/weapp-adapter | 439 | JS | MIT | 2019-02-21 | 社区 ES6 版 weapp-adapter，用 wx API 模拟 document/Image/Audio/localStorage。原生 Canvas 开发**不需要**它，只有移植浏览器引擎时才用 |
| https://github.com/wechat-miniprogram/minigame-canvas-engine | 319 | JS | MIT | 2026-12-09 | 官方轻量 Canvas2D 渲染引擎，主要面向开放数据域（好友排行）。做排行榜时可以参考 |
| https://github.com/mudworker/my-wx-game-template | 4 | JS | 无 | 2022-12-05 | 原生 JS 模板，封装了画布自适应、场景、Sprite 基类。\`js/config.js\` 按设计分辨率算缩放比和居中偏移，可以直接改成竖屏 750×1334。README 提到**微信小游戏资源图尺寸不能超过 2048** |
| https://github.com/theajack/wx-minigame-ts | 9 | JS | 无 | 2022-05-16 | TS + webpack 4 的小游戏模板，输出 UMD 到 dist。工具链偏旧 |
| https://github.com/Amition/minigame-engine | 2 | TS | MIT | 2026-09-28 | TS Canvas 2D 引擎，一套代码可以打包微信/抖音/TapTap/Web。\`engine/platform/minigame.ts\` 里有 **InnerAudioContext 音频池**（每个音效 key 默认最多 4 个 context，复用最旧的非循环实例），还有广告、存档封装，以及按 \`pixelRatio\` 设置画布后备尺寸。**注意：示例游戏是"合成大西瓜"，只看引擎，不要参考玩法** |
| https://github.com/ahao0150/gamekit | 2 | TS | MIT | 2026-10-30 | TS + Vite 的 2D 小游戏工具链，支持 web/微信/抖音三端。自带模板 \`iaa-simple\`（广告三件套 + 主菜单 + 存档）。星少，偏实验性质 |
| https://github.com/hxg2050/pixifact | 2 | TS | 无 | 2026-12-15 | PixiJS + Vite 框架，支持 \`pixifact build --mode wechat\` 和代码分包。依赖 PixiJS，对轻量项目偏重，而且工具链用了预发布版本 |
| https://github.com/squa7ed/wechat-minigame-typescript-starter | 1 | TS | MIT | 2019-01-04 | 极简 TS 起步工程（仓库只有 3KB） |
| https://github.com/Travis-hjs/cocos-template | 24 | TS | 无 | 2025-01-21 | Cocos 微信小游戏模板，含分享、Banner、视频广告、子域、本地存储模块。只有决定改用 Cocos 时才需要 |
| https://github.com/ychisbest/milky-frog | 44 | JS | 无 | 2026-12-13 | Cocos Creator 3.8 竖屏（720×1280）微信小游戏，含开放数据域排行、分享、隐私流程。可以参考竖屏工程配置 |

**对本项目的建议**：继续用原生 JS + Canvas 2D，不引入引擎。参考 mudworker 的自适应写法、minigame-demo 的广告/存储写法、minigame-engine 的音频池思路。

### 1.1 实用模式（竖屏 9:16）

- **DPR 适配**：用 \`wx.getWindowInfo()\` 或 \`wx.getSystemInfoSync()\` 取 \`windowWidth/windowHeight/pixelRatio\`。画布后备尺寸设为 \`canvas.width = windowWidth * dpr\`，\`canvas.height = windowHeight * dpr\`。逻辑坐标系固定为设计分辨率 750×1334，缩放系数 \`s = min(windowWidth/750, windowHeight/1334)\`，再按比例居中留边（长屏上下留边，宽屏左右留边）。最后 \`ctx.setTransform(dpr*s, 0, 0, dpr*s, dpr*ox, dpr*oy)\`。触摸坐标换算回逻辑坐标：\`lx = (touch.clientX - ox)/s\`。顶部要避开刘海和右上角胶囊按钮，可以用 \`wx.getMenuButtonBoundingClientRect()\` 取胶囊位置。
- **触摸**：监听 \`wx.onTouchStart/Move/End/Cancel\`，用 \`e.changedTouches\`。区分点击和拖动（位移超过约 8 逻辑像素算拖动）。滑动抛光、拖动剑身入水这类操作要记录轨迹长度和速度。注意 finscn/weapp-adapter 的 README 记录过一个坑：手指抬起后 \`touchEnd\` 的 \`event.touches\` 里可能还残留这个手指。
- **音频**：BGM 用一个 \`wx.createInnerAudioContext()\`。短音效（锤击、淬火嘶声）每个音效建 2~4 个 context 轮流播放，避免连续锤击时声音被截断，见 Amition/minigame-engine 的实现。当前项目 \`src/audio.js\` 用的是 WebAudio 合成，优点是零音频资源、不占包体，可以保留。
- **存档**：用 \`wx.setStorageSync(key, obj)\` / \`wx.getStorageSync(key)\`。存档里带 \`version\` 字段，方便以后迁移；在关键节点（每道工序结束、交付后）保存，并在 \`wx.onHide\` 时保存一次。
- **激励视频**：\`const ad = wx.createRewardedVideoAd({ adUnitId })\`（全局单例，基础库 ≥ 2.0.4）。先 load，show 失败时重新 load 再 show；在 \`onClose\` 里判断 \`res && res.isEnded\` 再发奖励。要处理无广告填充的情况（错误码 1004），可以降级为分享。
- **分享**：\`wx.showShareMenu({ menus:['shareAppMessage','shareTimeline'] })\`，配合 \`wx.onShareAppMessage\` 和 \`wx.shareAppMessage\`。分享图可以用 \`canvas.toTempFilePathSync\` 截取成品剑，卡片最佳比例是 5:4（500×400）。来源：https://developers.weixin.qq.com/minigame/dev/guide/open-ability/share/share.html
- **包体**：官方文档写明**主包不超过 4M，代码包总大小不超过 30M**，分包用 \`game.json\` 的 \`subpackages\` 配置。来源：https://developers.weixin.qq.com/minigame/dev/guide/base-ability/code-package.html 。建议：主包只放首屏和基础工序；图鉴、后期名剑美术、BGM 放分包；美术优先用代码绘制或压缩图集；音频用合成音效。

---

## 2. 开源铁匠 / 铸剑 / 锻造店铺游戏（已核实，均不含合成玩法）

| 仓库 | ★ | 语言 | 许可证 | 最近推送 | 可借鉴点 |
|---|---|---|---|---|---|
| https://github.com/ShayanHasNo/azureForge （The Quiet Forge） | 0 | TS | MIT | 2026-11-17 | **最值得参考**。Vite + TS 的像素风锻造游戏，支持触屏。工序链：设计 → 选材 → 备料（控温/鼓风）→ 塑形 → 结构精修 → 表面处理 → 装柄配件 → 装饰 → 精加工 → 检验鉴定。有 15 个小游戏：6 种节拍锻打、控温、折叠锻纹、只减不加的打磨塑形、按纹理抛光、沿轨迹描线铭刻、组装镶嵌、瑕疵检验。\`src/item/stats.ts\` 里有**各工序权重**（见 3.3）。另有每道工序后自动存档、JSON 导入导出 |
| https://github.com/Lila-Games-Github/sword-forge （Sword Forge） | 0 | HTML | 无 | 2026-12-08 | 单文件 HTML5 手游（横屏），核心循环是 熔炼 → 鼓风 → 锻打 → 淬火 → 打磨/装具 → 柜台交付。**\`GDD.md\` 有完整的定价公式、人气曲线、教程设计**（见 3.3），非常适合拿来做数值参考。注意：熔炼环节用"特性地图"来决定剑的属性，这不是合成，但也不是传统锻造 |
| https://github.com/najxosk/dark-forge （Dark Forge: Blood & Iron） | 0 | HTML | 无（个人项目） | 2026-10-26 | 已归档。单文件，**竖屏手机适配**（CONFIG.mobile）。委托制：先在订单页选委托（顾客、武器、宝石、品质星级、报酬）。完美一击要同时满足三个条件：炉温在黄金区、落点在中心、时机在收缩环的绿区。\`CONFIG\` 里有温度、收缩环、品质倍率、连击、经济、分阶段升级的具体数值 |
| https://github.com/lisisicheng-cyber/little-forge-apprentices （Little Forge: Apprentices / 铸剑养女弟子） | 0 | JS | 保留所有权利 | 2026-11-05 | 横屏锻造 + 店铺经营，纯 JS，无依赖，带测试。内容包括委托、按类别划分的技艺树（27 条分支，每条 5 级）、160 件物品。**源码公开但不是开源许可证，只能参考设计，不能复制代码或素材**。另外含恋爱养成元素，与本项目无关 |
| https://github.com/norton-11/plus-infinity | 0 | TS | MIT | 2026-12-06 | 零依赖 TS + Canvas2D，**竖屏虚拟画布 432×768**，武器锻造强化 + 自动战斗。可以参考竖屏整数缩放渲染管线、程序化 Web Audio 音效（无音频文件）、种子随机数和蒙特卡洛平衡模拟测试。玩法偏强化和战斗，只作技术参考 |
| https://github.com/JakeSteam/PixelBlacksmith | 9 | Java | MIT | 2026-11-18 | 2016 年的 Android 锻造 RPG，有 250+ 物品和访客/顾客系统。可以参考顾客来访和订单设计，代码是 Java |
| https://github.com/Yanxiyimengya/SmithyLegend （铁匠铺传奇） | 69 | GDScript | AGPL-3.0 | 2024-10-22 | Godot 二创铁匠铺游戏。**AGPL 有传染性，不要复制代码**，只看玩法 |
| https://github.com/Luciano-Claudio/Iron-Blood | 0 | —（Unity） | 无 | 2026-07-03 | Unity 6 项目，目前只有文档。\`docs/GDD.md\` 写了 Jacksmith 式的组装小游戏和 **S→D 评级表**（见 3.3） |
| https://github.com/jonahrobot/Smwarf | 1 | JS | 无 | 2023-06-10 | 基于物理的铸剑小游戏，HTML/JS，没有 README |
| https://github.com/okn1ce/Ares | 1 | JS | 无 | 2020-01-04 | 铁匠放置/点击类原型，含随机任务构想。参考价值低 |
| https://github.com/sshulin/trysmith | 4 | JS | 无 | 2018-01-22 | Phaser 铁匠点击类游戏。参考价值低 |
| https://github.com/mateo-cabrera/Forge-FeveR | 3 | GDScript | 无 | 2026-03-05 | GMTK 2025 节奏打铁游戏（Godot）。可以参考节拍锻打的手感设计 |
| https://github.com/BareMinimumStudios/temper-and-tang | 1 | Kotlin | NOASSERTION | 2026-12-17 | Minecraft 模组：加热 → 限时锤击 → 淬火 → 精加工。可以参考工序划分 |
| https://github.com/AtarisMio/dwarf-forge | 0 | TS | MIT | 2026-10-13 | 第一人称 3D 锻造（Three.js），和 2D 项目关系不大 |

---

## 3. 玩法与数值拆解

### 3.1 参考游戏的核心循环（已核实来源）

**《铸剑吟》Bladesong**（Steam app 2305640，2026-01-22 抢先体验，好评约 95%）
- 来源：Steam 商店描述（store API appdetails）、indienova 简评 https://indienova.com/indie-game-review/bladesong-review/ 、机核 https://www.gcores.com/articles/209997
- 每把武器从一块铁胚开始。玩家通过锤击塑造剑身的**长度、宽度、厚度、锋线和横截面坡度**，参数不是用滑块调的。锤击的**力度、节奏、落点**都会影响结果：轻击只做微调，抓住节奏、在锤举到最高点时落下，数值变化更明显。
- 刃体成型后选择剑格、剑柄、剑首的材质和外观。后期解锁异形剑身、雕刻，以及自由调整结构尺寸和曲度。
- 性能参数相互关联：宽度越大、刃角越小，锋利度越高；剑越重、刃越长，冲击力越强；配重和材质决定平衡。
- **订单**会明确提出性能指标和使用场景（例如沉重短刃的双手剑、轻盈平衡的刺剑），特殊委托还会指定材质和纹路。
- 经营层面：每天有有限的行动点，用来接单、修武器、拆废品取材料；之后进入探索和剧情。可以招募帮手。
- 简评指出的问题：材料贵、委托报酬固定，导致玩家倾向"刚好及格"，缺少精益求精的动力。**本作要吸取这个教训：超出要求的品质应该给小费、声望或稀有奖励。**

**《铸剑模拟器》**（TapTap app 1000118，预约中）
- 来源：https://www.taptap.cn/app/1000118 。宣传语是"一锤一命，铸剑纳贡。敲剑、碎剑、重铸，把十二把名剑送进剑冢"。玩法是每次敲击都是一次抉择，碎裂率明牌显示，剑可以强化到 +99，配合遗物（免碎、减碎裂）、每跨 10 级返还免碎、幽灵商人出售裂龙鳞。它和 Steam 上的 ForgeTax《铸剑纳贡》是同一类玩法。
- 注意：这是**概率强化 + 纳贡**的循环，不是工序模拟。当前 \`src/data.js\` 基本沿用了这套设计（12 把名剑、纳贡、遗物、幽灵商人、裂龙鳞）。

**《铸剑者》The SwordSmith**（Steam app 5236370，2026-11-12 抢先体验，2D 武侠）
- 来源：Steam 商店描述。"风箱控温、抡锤锻打、淬火开刃、描线铭刻——五道工序全是手工 QTE"，炉温、炉压、纯度实时变化。有六大剑种和传说名剑谱（鱼肠、湛卢、泰阿）。可以当作 2D 工序 QTE 的直接参照。

**Jacksmith**（Flipline，经典 Flash）
- 来源：https://www.flipline.com/blog/archives/1414 、https://www.flipline.com/blog/archives/1436 、https://www.coolmathgames.com/blog/how-to-play-jacksmith
- 流程：选模具 → 选矿石 → 矿石落入坩埚熔化（每种矿熔化时间不同，加热过久会变脆）→ 小心倒入模具（倒太快会洒出、变形）→ 锻打：在有限次数内沿刃口点击开锋，影响攻击力 → 装柄：护手、握把、柄头三件对齐中心，影响耐久 → 查看属性，交给战士评分。强调**准确度比速度重要**。外围循环是战斗掉金币，用来购买新矿石和配件升级。

### 3.2 竖屏小游戏改编：工序与单手触控

竖屏布局建议：上方是订单/顾客气泡和状态条，中间是工位画面（剑竖放或斜放），下方是拇指操作区（大按钮、拖动区）。

| 工序 | 单手触控交互 | 评分依据 | 权重建议 |
|---|---|---|---|
| 1 接单/选材配矿 | 点选订单卡；点选矿料和配比（如镔铁 + 少量陨铁） | 材料是否满足订单要求、材料搭配是否协调 | 计入材料系数 |
| 2 熔炼控温/鼓风 | 按住下方风箱鼓风升温，松手自然降温，把温度保持在目标区间内若干秒 | 处于目标温区的时间占比；过热扣分，过冷不能出炉 | 0.15 |
| 3 锻打折叠/节拍落锤 | 剑身上依次出现锤点，点按落锤；节拍模式下按节奏点；可选折叠锻打（左右滑动翻折） | 落点精度、时机精度、覆盖均匀度 | 0.25 |
| 4 淬火时机 | 温度指针进入淬火窗口时，向下拖剑入水槽并停留合适时长 | 入水时机、停留时长（太久会脆，太短没淬上） | 0.15 |
| 5 开刃打磨/滑动抛光 | 沿刃口来回滑动，把光泽条推到目标区间（参考 Sword Forge 的 80~90 绿区） | 与目标光泽的偏差、滑动是否均匀、是否磨过头 | 0.15 |
| 6 装具组装 | 把护手、握把、柄首、剑穗拖到剑身上的槽位（Jacksmith 式对齐） | 对齐偏差；部件与订单风格是否匹配 | 0.12 |
| 7 铭文/品级鉴定 | 沿铭文笔画轨迹描线；鉴定时放大镜扫过剑身找瑕疵 | 描线重合度；找出的瑕疵数 | 0.08 |
| 8 交付/试剑 | 点击交付；试剑演出（斩草席、断铁钉）按属性播放不同效果 | 订单匹配度决定报酬和评价 | 结算 |

设计要点：
- 每道工序控制在 5~15 秒，一把剑总时长 1~2 分钟，适合碎片时间。
- 工序失败**不销毁**剑，只降低该工序得分（区别于《铸剑模拟器》的碎裂机制）。这样可以保留"手艺决定品质"的感觉，又不会太挫败。
- 前期只开放 3~4 道工序（熔炼、锻打、淬火、交付），随声望逐步解锁打磨、装具、铭文，参考《铸剑吟》"逐步开放权限"的做法。
- 全程没有合成、合并同类物品的机制。

### 3.3 可参考的真实数值（来自开源项目源码/GDD）

**azureForge \`src/item/stats.ts\`**：各工序权重为 prep 0.13、fold 0.08、shaping 0.17、structure 0.15、inlay 0.07、surface 0.13、assembly 0.13、engraving 0.09、infusion 0.07、finishing 0.10。只统计实际做过的工序，按权重求平均。手艺分 = 平均分×0.96 + 稳定度×0.04，其中稳定度 = 1 − 各工序得分标准差×2.2，**工序之间发挥越稳定，得分越高**。设计理念是"材料决定上限和特性，手艺决定能发挥出多少"。

**Sword Forge \`GDD.md\`**：
\`\`\`
price = floor( (特性价值 + 品级加成)            // 无特性的剑按 5 算
               × 人气 1.10^(等级-1)
               × 锻打精度系数 (0.8 .. 1.3)
               × 完好度 (0.5 + 0.5 × health/100)
               × 交易技能 (1 + 0.05 × 等级)
               × 声望 (声望>10 时 1.2，<0 时 0.8) )   最低 1
        + 7（已开刃） + 7（已装具设计）
\`\`\`
- 锻打精度：6 次锤击取平均。精度系数从 0% 时的 ×0.8 缓慢升到 80% 时的 ×1.0，之后每 1% 的提升越来越大，到 100% 时为 ×1.3。评级：≥85% 为 Masterwork，≥60% 为 Good，其余为 Crude。
- 品级按与特性中心的距离划分：≤9 为 Epic（+20），≤20 为 Fine（+10），<34 为 Weak（+0）。
- 人气：每次售出，Weak +0、Fine +1、Epic +2。升到 2 级、3 级各需 12 点，之后每级 20 点。每升 1 级所有售价 +10%。
- 图纸价格 = 50 × (特性序号 + 阶段序号 + 1)。店铺门面 500g，货架 2、3 分别 200g、300g。
- 教程评分：Epic + 装具 + 开刃评为 3 级，普通评为 2 级，Weak 且无装饰评为 1 级（不付钱）。

**Dark Forge \`index.html\` CONFIG**：
- 温度 0~100。按住鼓风每秒 +26，松手每秒 −11。低于 40 算冷（品质上限为普通），高于 86 算过热，过热持续 1.5 秒就烧坏。黄金温区随阶段变化：[62,74] → [65,72] → [66,72]。每次锤击降温 7。
- 锤击收缩环：初始半径为目标的 2.6 倍，收缩时间按阶段为 1.55 / 1.35 / 1.25 / 1.15 秒，每接一单加快 0.04 秒，绿区容差为目标半径的 0.22。
- 温度对得分的倍率：冷 0.3、可加工 0.72、黄金 1.0、过热 0.55。品质判定：平均分 ≥0.5 为良好，≥0.82 且满足其他条件为传说。
- 连击：连续完美每次 +10% 报酬，最高 ×2.0。
- 经济：超出要求每高一档给 35% 小费；没达到最低要求只付 40%；稀有订单出现概率 12%，报酬 ×2.2。
- 声望按阵营分别计算，每级报酬 +10%，稀有订单也会更多（铁匠之盾升级项）。
- 升级价格示例：锤 140、风箱 100、铁砧 350、淬火油 180；磨刀石分三级 300/550/900；解锁第 3、4 阶段分别需要 1500 金币 + 900 经验、4000 金币 + 2500 经验。

**Iron & Blood \`docs/GDD.md\`**（Jacksmith 式组装评级）：S（95–100%）售价 +30%，A（80–94%）+15%，B（60–79%）不变，C（40–59%）−10%，D（0–39%）−30%，并且顾客可能抱怨。

### 3.4 本项目数值模型模板（建议值，可调）

**成品评分**
\`\`\`
工序分 Q_craft = Σ(w_i × q_i) / Σ w_i          // q_i ∈ [0,1]，w_i 见 3.2
稳定加成 = 1 + 0.05 × (1 − stdev(q_i))
材料系数 M = 材料基础品质（粗铁 0.8 / 镔铁 1.0 / 百炼钢 1.15 / 陨铁 1.3 / 玄铁 1.45 …）
图纸系数 B = 剑型难度系数（匕首 0.95 … 重剑 1.1）
总分 Score = 100 × Q_craft × 稳定加成 × M × B      // 大致落在 0~150
\`\`\`

**品级与词条**

| Score | 品级 | 售价倍率 | 词条数 |
|---|---|---|---|
| < 45 | 凡品 | ×0.8 | 0 |
| 45–64 | 良品 | ×1.0 | 0~1 |
| 65–79 | 精品 | ×1.3 | 1 |
| 80–91 | 珍品 | ×1.7 | 1~2 |
| 92–104 | 绝品 | ×2.2 | 2 |
| ≥ 105 | 神品 | ×3.0 | 2~3 + 命名机会 |

词条从工序表现中产生，例如：锻打精度高 →「锋锐」；淬火时机准 →「坚韧」；抛光到位 →「流光」；铭文完整 →「灵纹」。词条是品质奖励，**不是合成产物**。

**订单定价与声望**
\`\`\`
订单报酬 = 订单基础价 × 售价倍率(品级) × (1 + 0.03 × 声望等级) × 商道议价加成
匹配判定：满足订单的最低品级和指定属性（如"锋锐 ≥ 良"、指定剑型或铭文）
  - 完全满足：全额报酬 + 声望 +2
  - 超出要求每一档：+15%~35% 小费 + 声望 +1（吸取《铸剑吟》"刚好及格"的教训）
  - 不满足：只付 40%~60%，声望 −1（或不扣，视难度而定）
声望升级所需：need(L) = round(20 × L^1.35)，声望等级解锁新工序、新材料和更高阶订单
\`\`\`
现有 \`data.js\` 里的 13 阶名剑（凡铁剑 → 轩辕剑）可以作为**图纸/名剑订单线**：声望达到对应等级后解锁名剑图纸，名剑订单要求更高的工序得分，交付后录入剑谱图鉴。

**工坊升级（沿用现有 UPGRADES 的指数成本：cost = baseCost × costMult^level）**

| 升级项 | 效果 | 建议基础价 / 倍率 |
|---|---|---|
| 熔炉 | 目标温区加宽 +3%/级，降温变慢 | 50 / 1.7 |
| 风箱 | 鼓风升温更快，温控更稳 | 45 / 1.75 |
| 铁砧 | 锤点判定范围 +4%/级 | 60 / 1.8 |
| 锻锤 | 节拍窗口 +3%/级 | 70 / 1.8 |
| 淬火槽 | 淬火窗口 +4%/级 | 65 / 1.8 |
| 磨剑石 | 抛光目标区间加宽 | 55 / 1.75 |
| 鉴剑台 | 显示订单匹配预估、鉴定加成 | 120 / 1.9 |

升级的作用是**放宽判定、降低操作难度**，不直接白送品质，这样能保住手艺感。现有升级项"锤艺精进（成功率/碎裂率）"属于概率强化思路，如果改走工序路线，建议换成"判定窗口加宽"。

**微信小游戏变现点（激励视频为主，不含合成）**
- 稀有矿石：每天限次看广告领取陨铁/玄铁。
- 重锻：某道工序得分不满意时，看广告重做该工序一次（每把剑限 1 次）。
- 订单刷新 / 立即完成等待：看广告刷新委托列表，或跳过炉火冷却。
- 双倍报酬：交付结算时看广告，报酬 ×2。
- 离线收益翻倍：如果做了学徒代工产出。
- 分享：成品剑海报（canvas 截图，5:4）分享到群，可附带小额奖励；要遵守平台规则，不能强制分享。
- 频次控制：每个广告点每天设上限，避免影响体验。前期以留存为主，广告入口放在结算页和订单页。

---

## 4. 给开发的落地建议

1. 先和队友确认核心方向：沿用现有 \`data.js\` 的《铸剑模拟器》概率强化/纳贡路线，还是改成《铸剑吟》/Jacksmith 式的多工序手艺路线，或者两者结合（工序决定品质，名剑线作为长期目标）。
2. 技术上保持原生 JS + Canvas 2D，参考 mudworker 模板的竖屏自适应、minigame-demo 的激励视频和存储写法、minigame-engine 的音频池。
3. 数值先按 3.4 的模板实现，再用蒙特卡洛模拟检查各品级的分布（参考 plus-infinity 的平衡模拟测试）。
4. 许可证注意：SmithyLegend 是 AGPL，Little Forge 保留所有权利，这两个只能看设计。azureForge、plus-infinity、dwarf-forge 是 MIT，代码可以借鉴。
