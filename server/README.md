# ForgeTax 多人共锻联机服（零部署 / IPv6 / 局域网 / 云端）

## 零部署方案（最推荐，不用买服务器！）

### 1. Android 手机内直接「本机开服」（局域网 + IPv6 双栈）
打开游戏 → **多人共锻** → 点击 **「本机开服并建房」**：
- **同一 Wi-Fi / 手机热点（<5ms）**：好友打开「多人共锻」，大厅里的 **「附近局域网工坊」** 会通过 UDP `8788` **自动扫到你的房间**，点一下直接进！也可以复制 `ft://192.168.x.x:8787/房号` 发给好友一键粘贴直连。
- **异地公网 IPv6 直连（免云服务器、免内网穿透）**：现在国内三大运营商 4G/5G 和大多数家庭宽带都分配了公网 IPv6（`240e:` / `2409:` / `2408:`）。手机本机开服会自动开启双栈 IPv6+IPv4 监听，点 **「复制 IPv6 口令」** 得到 `ft://[240x:...]:8787/房号`，发给朋友粘贴点 **「一键直连加入」** 即可。

> 注：IPv6 直连需要双方网络均支持 IPv6；若在学校/公司路由器上被防火墙拦了 TCP `8787`，建议改用手机热点或下面的 Node.js / 微信云托管 / CF 中转方案。

### 2. 家用电脑 / NAS / 路由器跑 `node server/node/index.js`（零 npm 依赖）

```bash
node server/node/index.js
```
默认双栈监听 `::` 端口 `8787`（若系统不支持 IPv6 自动回退 `0.0.0.0`），启动时会自动打印本机可用的 **局域网 IPv4** 与 **公网 IPv6** `ws://` 地址，并自动开启 UDP `8788` 局域网广播（有房间时每 1.5s 广播一次，可加 `DISABLE_LAN_BEACON=1` 关闭）。

---

## 云端部署方案（需要给微信小游戏 WSS 或跨 NAT 公网联机时）

| 方案 | 国内实测 RTT | 费用 / 备案 | 适用场景 |
|---|---|---|---|
| **手机本机开服（局域网 / IPv6）** | **<5ms（局域网）/ 30–60ms（IPv6）** | **免费，零部署** | **Android 首选** |
| **微信云托管 (CloudBase) / 国内轻量云** | **20–50 ms** | 低成本，微信云托管免域名 ICP 备案 | 微信小游戏正式联机（自带 `wss://`） |
| **Cloudflare Workers + Durable Objects** | 150–250 ms | 免费额度极高 | 全球玩家 / 零成本兜底（已内置 1.8s 合鸣延迟补偿） |

### Docker / 微信云托管部署

```bash
docker compose -f server/docker-compose.yml up -d --build
```
在 **微信云托管** 新建服务直接指向 `server/node/Dockerfile`（容器端口 `8787`，健康检查 `/health`），把生成的 `wss://...` 地址填入微信小游戏后台 `socket` 合法域名即可。

### Cloudflare Workers 部署

```bash
cd server/cloudflare
npx wrangler deploy
```
使用与 Node.js 版完全相同的 JSON v1 协议（`ForgeHub` Durable Object），将 `wss://<name>.<subdomain>.workers.dev/ws` 填入游戏联机服地址即可。

---

## 端到端自动化测试

```bash
node server/test-coop.js
```
覆盖：`/health`、`ping/pong`、`create_room`、`join_room`、`pose` 同步、`quick_emote` 快捷信号、`coop_action` 房主权威转发、`room_snapshot` + `fx_event` 广播、断线重连快照恢复、房主自动迁移、以及 **`ws://[::1]` 双栈 IPv6 联机测试**。
