# 铁匠造剑铺（ForgeTax 铸剑纳贡 · 16:9 横屏 3D 全景锻造工坊）

微信小游戏（AppID: `wx8e52128359dceac9`，横屏 `landscape`）+ 同源浏览器 16:9 宽屏预览版，基于本地打包 Three.js WebGL + 程序化 PBR 纹理（零外网 CDN，`minigame/` 主包仅 ~1.0 MB），完整复刻 Steam《ForgeTax（铸剑纳贡）》的 16:9 全景第一人称锻造工坊与肉鸽核心循环。

## 16:9 全景工坊亮点

- **一屏全景工坊（零切换直点操作）**：
  - **左翼**：石拱 3D 熔炉（点炉膛直接插剑烧红，获前 3 锤免碎预热）、实体 3D 备剑架、第 3/6/9… 天现身的发光 3D 幽灵商人。
  - **中景**：前景伦敦式倒角 3D 铁砧 + 菱形血槽长剑 + 铜环皮柄重锤；中后景红金绒布贡台（实体摆剑）、`LatheGeometry` 黄铜按铃（直接点铃摇铃结算）、锻铁铆钉栅栏与暗窟中呼吸发光的雕刻巨龙、左侧 24 天契约日历。
  - **右翼**：3 联玻璃展柜 3D 遗物售卖机（投入任意 1 把实体剑 = 1 剑币）+ 上方 8 格 3D 遗物陈列架，支持平滑运镜拉近检视。
- **完整 ForgeTax 肉鸽内核（9/9 自动化引擎测试通过）**：
  - `+0 ~ +30` 31 行原作核实 1000 签五态表（破坏 / 损伤 / 维持 / 成功 / 大成 ×2.5），左上角 ForgeTax 风格暗色半透明概率板实时明牌显示。
  - 熔炉预热前 3 锤免碎、同一把剑 10 锤充能触发 4 秒「入神」狂敲（破坏率 0% + 镜头推近 + 火花飞溅）。
  - 24 天原作核实贡额曲线（Day 1 `1,800G` → Day 24 `4,000,000G`）、3 次龙怒覆灭、幽灵商人黑市、第 24 天 4000 血巨龙 3D 终局战（`+30` 解锁「弑龙圣斩」）与无尽模式。
  - 预留可选 IAA 激励视频接口（微信端 `wx.createRewardedVideoAd`，网页端 2 秒模拟）。

## 预览与导入

- **微信开发者工具**：直接导入 `minigame/` 目录（`game.json` 已配置 `"deviceOrientation": "landscape"`，`project.config.json` 已预填 AppID `wx8e52128359dceac9`），编译即可横屏扫码真机预览。
- **浏览器 16:9 试玩**：在仓库根目录运行 `python3 -m http.server 8765`，打开 `http://127.0.0.1:8765/web/index.html`。

## 实机验收截图（1280×720 WebGL）

- `preview-screenshots/landscape-01-panorama.png` — 16:9 全景工坊（熔炉/备剑架/铁砧/贡台黄铜铃/铁栏巨龙/遗物机与 8 格架同屏）
- `preview-screenshots/landscape-02-preheat-frenzy.png` — 预热 + 4 秒入神狂敲（破坏 0.0% + 金色火花）
- `preview-screenshots/landscape-03-relic-focus.png` — 右侧 3D 遗物售卖机 & 8 格陈列架运镜拉近
- `preview-screenshots/landscape-04-starter-modal.png` — 第 1 天 16:9 横排 3 选 1 初始遗物弹窗
- `preview-screenshots/landscape-05-dragon-boss.png` — 第 24 天 16:9 屠龙终局战（第一人称 +30 神剑挥斩）
