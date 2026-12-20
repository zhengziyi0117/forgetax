'use strict';

// 铁匠造剑铺 — 微信小游戏入口
const platform = require('./src/platform');
const { startGame } = require('./src/main');

startGame(platform);
