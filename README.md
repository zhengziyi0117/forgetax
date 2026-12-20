# 铁匠造剑铺（微信小游戏 + 同源网页预览）

- **小游戏名称**：铁匠造剑铺
- **AppID**：`wx8e52128359dceac9`
- **玩法定位**：竖屏 2D 国风打铁（鼓风升温 + 节奏落锤 + 明牌风险博弈 + 入神免碎 + 裂龙鳞/IAA 激励视频挽回 + 江湖委托 + 每日纳贡 + 幽灵商人 + 十二名剑剑冢图鉴 + 试剑台）。**无任何合成（merge）玩法。**

## 目录结构

- `minigame/`：标准微信小游戏目录，直接导入微信开发者工具即可扫码预览
  - `project.config.json`（已填 `wx8e52128359dceac9`）
  - `game.json`（竖屏配置）
  - `game.js`（小游戏入口）
  - `assets/avatar.jpg`（小游戏图标/头像素材）
  - `src/platform.js`（微信/浏览器双端适配，含 `wx.createRewardedVideoAd` 封装）
  - `src/data.js`、`src/audio.js`、`src/engine.js`、`src/renderer.js`、`src/main.js`（纯 Canvas 2D、零 DOM 依赖核心）
- `web/index.html`：同源网页预览版，直接加载 `../minigame/src/*.js`。

## 微信开发者工具打开方式

1. 打开微信开发者工具 -> 选择「小游戏」-> 导入项目。
2. 项目目录选择 `/workspace/tiejiang-zaojianpu/minigame`。
3. AppID 已在 `project.config.json` 中预填为 `wx8e52128359dceac9`。
4. 上线前将 `minigame/src/platform.js` 中的 `AD_UNIT_IDS.rewardedRescue` 替换为微信公众平台申请的真实激励视频广告位 ID。
