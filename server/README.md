# ForgeTax 多人共锻联机服（`server/`）

零外部 npm 依赖、同时兼容 **Android App** 与 **微信小游戏** 的 WebSocket 联机中转服，支持 `2–4` 人实时同屏共锻、双锤合鸣延迟补偿、快捷信号与房主自动迁移。

## 部署方案与国内延迟对比

| 方案 | 国内实测 RTT | 费用 / 备案 | 适用场景 |
|---|---|---|---|
| **微信云托管 (CloudBase) / 国内轻量云** | **20–50 ms** | 低成本，微信云托管免域名 ICP 备案 | **首选**（微信小游戏 + Android 正式联机） |
| **局域网 / 手机热点直连** | **< 5 ms** | 免费，无需域名 | 朋友面对面开黑、本地调试 |
| **Cloudflare Workers + Durable Objects** | 150–250 ms | 免费额度极高 | 全球玩家 / 零成本兜底（已内置 1.8s 合鸣延迟补偿） |

## 1. 本地 / 局域网启动（零依赖）

```bash
node server/node/index.js
```
默认监听 `ws://0.0.0.0:8787/ws`，健康检查 `http://127.0.0.1:8787/health`。
Android 手机连同一 Wi-Fi / 热点后，在游戏内「多人共锻」填入 `ws://<电脑局域网IP>:8787/ws` 即可直连。

## 2. Docker / 微信云托管部署（推荐正式环境）

```bash
docker compose -f server/docker-compose.yml up -d --build
```
在 **微信云托管** 新建服务时直接指向 `server/node/Dockerfile`（容器端口 `8787`，健康检查 `/health`），即可获得带 HTTPS/WSS 的国内节点，无需自备域名和备案；随后把得到的 `wss://...` 地址填入微信小游戏后台 `socket` 合法域名。

## 3. Cloudflare Workers 部署（免费兜底）

```bash
cd server/cloudflare
npx wrangler deploy
```
使用与 Node.js 版完全相同的 JSON v1 协议（`ForgeHub` Durable Object），直接将生成的 `wss://<name>.<subdomain>.workers.dev/ws` 填入游戏联机服地址即可。

## 4. 端到端自动化测试

```bash
node server/test-coop.js
```
覆盖：`/health`、`ping/pong`、`create_room`、`join_room`、`pose` 同步、`quick_emote` 快捷信号、`coop_action` 房主权威转发、`room_snapshot` + `fx_event` 广播、断线重连快照恢复、房主掉线自动迁移。
