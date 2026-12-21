# ForgeTax 1:1 剑形态与遗物核对笔记

来源：forgetax.tools 粉丝数据库（非官方；数据与美术版权归 GraveYardDev）。
对照日期：2026-12-21。

## 日历 / 概率板布局

- **问题**：预览里黑色概率板盖住左侧 24 天日历右栏（6/12/18/24 与商人标记）；Unity 场景里日历原先挂在西墙，和原作「铁砧后北墙」构图不一致。
- **修复**：
  - Unity：BuildCalendarBoard 挪到铁砧站北墙左侧 (-1.85, 2.15, 4.22)，概率板右移缩小到 (0.55, 2.28, 4.22)。
  - 预览渲染器：日历 (-1.78, 2.12, -1.42)，概率板 (0.42, 1.92, -1.05) 宽 1.48；炉子左移避免木拱遮挡。

## 剑形态（78）

规则（已核对 evolution / swords 页）：

1. 外观跟 PeakLevel（历史最高等级），损伤掉级不回退外观。
2. 交付剑 +0..+8 共用 Basic 三形态；+9 由 DeliveryLane 决定；每日三把交付剑三车道各一、打乱。
3. 交付时另掷 FamilyBranch 50/50；到 +15 由车道+分支锁定六族之一。
4. 幽灵商人三系（WorldTree / Fishblade / Funerary）基础值 640 G = 2x，每 3 级换形；购买时随机一族。

家族：Basic(3) + Lane mid(6) + 六族各6(36) + 商人三系各11(33) = 78。

- 中文名：全部从 forgetax.tools Chinese (Simplified) 抓取，NameZhVerified=true。
- 网格：Assets/_Project/Models/Swords/*.obj（自建模，未打包官网美术）。参考图仅存 /workspace/forgetax_ref_swords/。

## 遗物

- 之前：26（24 原作 + 2 扩展复制流）
- 现在：83（81 原作 + twin_mold / mirror_anvil）
- 名称/稀有度/价格/解锁日/效果短文：来自 relic_cards.json + relic_zh.json。

### 引擎效果实现状态

- 已在 ForgeEngine 实现的仍是原先那批核心遗物钩子。
- 新增 57 件：已写入 ForgeData.Relics 数据表（可展示/持有），战斗钩子未全部接线。效果文案以官网为准；未实现的玩法钩子视为「数据已核对、逻辑待接」，不要发明数值。

### 未完全接线的例子（待后续）

worn_whetstone、inspection_stamp、sealing_stone、echo_hammer、sleeping_ember、dragonscale_tongs、sickle_and_hammer、dopamine_syringe、ownerless_crystal_ball、fate_carving_knife 等。

## 预览图

- /workspace/unity-preview-v2-anvil.png — 低等级铁砧视角
- /workspace/unity-preview-v2-swordform.png — 棺盖巨剑 +12
- /workspace/unity-preview-v2-dragon.png — 龙眼 / 售卖机
- （附加）/workspace/unity-preview-v2-coral.png — 珊瑚祭坛剑 +21 彩虹大成功光效


## 遗物与核心数值核对（2026-12-21 审计）

完整逐遗物表与票堆模型说明见工作区 \`/workspace/forgetax_audit/relic_audit.md\`（只读审查）与 \`docs/forgetax_data.md\`。
本文件自 \`0a3f63e\` 起即为 47 行短笔记；git 历史中无更长版本可恢复。核心修复已落入 \`ForgeEngine\`/\`ForgeData\`（贡额表、大成功倍率、票堆稀释、商店过滤等）。
