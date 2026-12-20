'use strict';

// 微信广告位配置（上线前替换为微信公众平台申请的真实 AdUnitId）
const AD_UNIT_IDS = {
  rewardedRescue: 'adunit-xxxxxxxxxxxxxxxx'
};

const isWeChat = typeof wx !== 'undefined' && typeof wx.createCanvas === 'function';
const isBrowser = !isWeChat && typeof window !== 'undefined' && typeof document !== 'undefined';

function getViewportMetrics() {
  if (isWeChat) {
    const info = typeof wx.getWindowInfo === 'function' ? wx.getWindowInfo() : wx.getSystemInfoSync();
    let screenW = info.windowWidth || 844;
    let screenH = info.windowHeight || 390;
    if (screenW < screenH) {
      const tmp = screenW;
      screenW = screenH;
      screenH = tmp;
    }
    const dpr = Math.min(info.pixelRatio || 2, 2);
    const leftSafe = (info.safeArea && info.safeArea.left) ? info.safeArea.left : 0;
    const rightSafe = (info.safeArea && info.screenWidth)
      ? Math.max(0, info.screenWidth - info.safeArea.right)
      : 0;
    const topSafe = (info.safeArea && info.safeArea.top) ? Math.min(20, info.safeArea.top) : 4;
    const bottomSafe = (info.safeArea && info.screenHeight)
      ? Math.min(20, Math.max(0, info.screenHeight - info.safeArea.bottom))
      : 4;
    return { screenW, screenH, dpr, topSafe, bottomSafe, leftSafe, rightSafe };
  }
  if (isBrowser) {
    const host = document.getElementById('game-stage');
    const screenW = host && host.clientWidth > 0 ? host.clientWidth : Math.max(640, window.innerWidth);
    const screenH = host && host.clientHeight > 0 ? host.clientHeight : Math.max(360, window.innerHeight);
    const dpr = Math.min(window.devicePixelRatio || 2, 2);
    return { screenW, screenH, dpr, topSafe: 0, bottomSafe: 0, leftSafe: 0, rightSafe: 0 };
  }
  return { screenW: 1280, screenH: 720, dpr: 1, topSafe: 0, bottomSafe: 0, leftSafe: 0, rightSafe: 0 };
}

function computeLogicalMetrics(metrics) {
  const logicalH = 540;
  const aspect = Math.max(1.33, Math.min(2.35, metrics.screenW / Math.max(1, metrics.screenH)));
  const logicalW = Math.round(logicalH * aspect);
  const scale = metrics.screenH / logicalH;
  const topSafe = Math.min(24, Math.round((metrics.topSafe || 0) / Math.max(0.2, scale)));
  const bottomSafe = Math.min(24, Math.round((metrics.bottomSafe || 0) / Math.max(0.2, scale)));
  const leftSafe = Math.min(44, Math.round((metrics.leftSafe || 0) / Math.max(0.2, scale)));
  const rightSafe = Math.min(44, Math.round((metrics.rightSafe || 0) / Math.max(0.2, scale)));
  return { logicalW, logicalH, topSafe, bottomSafe, leftSafe, rightSafe };
}

function ensureThreeShims(canvas) {
  if (!canvas) return;
  if (!canvas.style) {
    canvas.style = { width: '', height: '' };
  }
  if (typeof canvas.addEventListener !== 'function') {
    canvas.addEventListener = function () {};
  }
  if (typeof canvas.removeEventListener !== 'function') {
    canvas.removeEventListener = function () {};
  }
  if (typeof canvas.setAttribute !== 'function') {
    canvas.setAttribute = function () {};
  }
  if (typeof globalThis !== 'undefined' && isWeChat) {
    if (typeof globalThis.window === 'undefined') {
      globalThis.window = globalThis;
    }
    if (typeof globalThis.document === 'undefined') {
      globalThis.document = {
        createElement: function (tag) {
          if (tag === 'canvas') return createOffscreenCanvas(256, 256);
          return { style: {}, addEventListener: function () {}, removeEventListener: function () {} };
        },
        createElementNS: function (_ns, tag) {
          if (tag === 'canvas') return createOffscreenCanvas(256, 256);
          return { style: {}, addEventListener: function () {}, removeEventListener: function () {} };
        }
      };
    }
  }
}

function createOffscreenCanvas(w, h) {
  let c = null;
  if (isWeChat) {
    c = wx.createCanvas();
    c.width = Math.max(1, Math.round(w));
    c.height = Math.max(1, Math.round(h));
  } else if (isBrowser) {
    c = document.createElement('canvas');
    c.width = Math.max(1, Math.round(w));
    c.height = Math.max(1, Math.round(h));
  }
  return c;
}

function createMainCanvas(opts) {
  const useWebGL = !!(opts && opts.webgl);
  const metrics = getViewportMetrics();
  const lm = computeLogicalMetrics(metrics);

  let canvas;
  if (isWeChat) {
    canvas = wx.createCanvas();
    canvas.width = Math.round(metrics.screenW * metrics.dpr);
    canvas.height = Math.round(metrics.screenH * metrics.dpr);
  } else if (isBrowser) {
    canvas = document.getElementById('game-canvas') || document.createElement('canvas');
    canvas.width = Math.round(metrics.screenW * metrics.dpr);
    canvas.height = Math.round(metrics.screenH * metrics.dpr);
    if (!canvas.parentNode) {
      const host = document.getElementById('game-stage') || document.body;
      host.appendChild(canvas);
    }
  } else {
    return null;
  }

  ensureThreeShims(canvas);
  const ctx = useWebGL ? null : canvas.getContext('2d');
  return {
    canvas,
    ctx,
    logicalW: lm.logicalW,
    logicalH: lm.logicalH,
    screenW: metrics.screenW,
    screenH: metrics.screenH,
    dpr: metrics.dpr,
    scaleX: (metrics.screenW * metrics.dpr) / lm.logicalW,
    scaleY: (metrics.screenH * metrics.dpr) / lm.logicalH,
    topSafe: lm.topSafe,
    bottomSafe: lm.bottomSafe,
    leftSafe: lm.leftSafe,
    rightSafe: lm.rightSafe
  };
}

function onResize(view, callback) {
  const apply = () => {
    const metrics = getViewportMetrics();
    const lm = computeLogicalMetrics(metrics);
    view.screenW = metrics.screenW;
    view.screenH = metrics.screenH;
    view.dpr = metrics.dpr;
    view.logicalW = lm.logicalW;
    view.logicalH = lm.logicalH;
    view.topSafe = lm.topSafe;
    view.bottomSafe = lm.bottomSafe;
    view.leftSafe = lm.leftSafe;
    view.rightSafe = lm.rightSafe;
    view.scaleX = (metrics.screenW * metrics.dpr) / lm.logicalW;
    view.scaleY = (metrics.screenH * metrics.dpr) / lm.logicalH;
    view.canvas.width = Math.round(metrics.screenW * metrics.dpr);
    view.canvas.height = Math.round(metrics.screenH * metrics.dpr);
    if (callback) callback(view);
  };
  if (isWeChat && typeof wx.onWindowResize === 'function') {
    wx.onWindowResize(apply);
  } else if (isBrowser) {
    window.addEventListener('resize', apply);
  }
}

function bindInput(view, handlers) {
  const toLogical = (clientX, clientY) => {
    if (isWeChat) {
      return {
        x: (clientX / Math.max(1, view.screenW)) * view.logicalW,
        y: (clientY / Math.max(1, view.screenH)) * view.logicalH
      };
    }
    const rect = view.canvas.getBoundingClientRect();
    return {
      x: ((clientX - rect.left) / Math.max(1, rect.width)) * view.logicalW,
      y: ((clientY - rect.top) / Math.max(1, rect.height)) * view.logicalH
    };
  };

  if (isWeChat) {
    wx.onTouchStart((e) => {
      if (!e.touches || !e.touches.length) return;
      const t = e.touches[0];
      const p = toLogical(t.clientX, t.clientY);
      handlers.onDown && handlers.onDown(p.x, p.y);
    });
    wx.onTouchMove((e) => {
      if (!e.touches || !e.touches.length) return;
      const t = e.touches[0];
      const p = toLogical(t.clientX, t.clientY);
      handlers.onMove && handlers.onMove(p.x, p.y);
    });
    wx.onTouchEnd((e) => {
      const t = (e.changedTouches && e.changedTouches[0]) || null;
      if (t) {
        const p = toLogical(t.clientX, t.clientY);
        handlers.onUp && handlers.onUp(p.x, p.y);
      } else {
        handlers.onUp && handlers.onUp(0, 0);
      }
    });
    return;
  }

  if (isBrowser) {
    let pointerDown = false;
    const canvas = view.canvas;
    const getPos = (e) => {
      if (e.touches && e.touches.length) {
        return toLogical(e.touches[0].clientX, e.touches[0].clientY);
      }
      if (e.changedTouches && e.changedTouches.length) {
        return toLogical(e.changedTouches[0].clientX, e.changedTouches[0].clientY);
      }
      return toLogical(e.clientX, e.clientY);
    };

    const down = (e) => {
      e.preventDefault();
      pointerDown = true;
      const p = getPos(e);
      handlers.onDown && handlers.onDown(p.x, p.y);
    };
    const move = (e) => {
      if (!pointerDown) return;
      e.preventDefault();
      const p = getPos(e);
      handlers.onMove && handlers.onMove(p.x, p.y);
    };
    const up = (e) => {
      if (!pointerDown) return;
      pointerDown = false;
      const p = getPos(e);
      handlers.onUp && handlers.onUp(p.x, p.y);
    };

    canvas.addEventListener('mousedown', down);
    window.addEventListener('mousemove', move);
    window.addEventListener('mouseup', up);
    canvas.addEventListener('touchstart', down, { passive: false });
    window.addEventListener('touchmove', move, { passive: false });
    window.addEventListener('touchend', up);
  }
}

const storage = {
  get(key) {
    try {
      if (isWeChat) {
        const raw = wx.getStorageSync(key);
        return raw ? (typeof raw === 'string' ? JSON.parse(raw) : raw) : null;
      }
      if (isBrowser && window.localStorage) {
        const raw = window.localStorage.getItem(key);
        return raw ? JSON.parse(raw) : null;
      }
    } catch (e) {}
    return null;
  },
  set(key, val) {
    try {
      const str = JSON.stringify(val);
      if (isWeChat) {
        wx.setStorageSync(key, str);
        return true;
      }
      if (isBrowser && window.localStorage) {
        window.localStorage.setItem(key, str);
        return true;
      }
    } catch (e) {}
    return false;
  }
};

function createAudioContext() {
  try {
    if (isWeChat && typeof wx.createWebAudioContext === 'function') {
      return wx.createWebAudioContext();
    }
    if (isBrowser) {
      const Ctx = window.AudioContext || window.webkitAudioContext;
      if (Ctx) return new Ctx();
    }
  } catch (e) {}
  return null;
}

function vibrate(type) {
  try {
    if (isWeChat && typeof wx.vibrateShort === 'function') {
      wx.vibrateShort({ type: type || 'light' });
    }
  } catch (e) {}
}

let cachedRewardedAd = null;
function showRewardedAd(onResult) {
  if (isWeChat && typeof wx.createRewardedVideoAd === 'function') {
    const unitId = AD_UNIT_IDS.rewardedRescue;
    if (!unitId || unitId.indexOf('xxxx') !== -1) {
      return { mode: 'simulated' };
    }
    try {
      if (!cachedRewardedAd) {
        cachedRewardedAd = wx.createRewardedVideoAd({ adUnitId: unitId });
      }
      const handleClose = (res) => {
        cachedRewardedAd.offClose(handleClose);
        const completed = !res || !!res.isEnded;
        onResult && onResult(completed);
      };
      cachedRewardedAd.onClose(handleClose);
      cachedRewardedAd.show().catch(() => {
        cachedRewardedAd.load().then(() => cachedRewardedAd.show()).catch(() => {
          cachedRewardedAd.offClose(handleClose);
          onResult && onResult(false);
        });
      });
      return { mode: 'wechat_ad' };
    } catch (e) {
      return { mode: 'simulated' };
    }
  }
  return { mode: 'simulated' };
}

function requestFrame(cb) {
  if (typeof requestAnimationFrame === 'function') {
    return requestAnimationFrame(cb);
  }
  return setTimeout(() => cb(Date.now()), 16);
}

function setupShare() {
  if (isWeChat && typeof wx.showShareMenu === 'function') {
    try {
      wx.showShareMenu({ withShareTicket: true, menus: ['shareAppMessage', 'shareTimeline'] });
      if (typeof wx.onShareAppMessage === 'function') {
        wx.onShareAppMessage(() => ({
          title: '铁匠造剑铺 — 16:9 横屏 3D 锻造肉鸽，24天巨龙纳贡！',
          imageUrl: 'assets/avatar.jpg'
        }));
      }
    } catch (e) {}
  }
}

module.exports = {
  AD_UNIT_IDS,
  isWeChat,
  isBrowser,
  createMainCanvas,
  createOffscreenCanvas,
  onResize,
  bindInput,
  storage,
  createAudioContext,
  vibrate,
  showRewardedAd,
  requestFrame,
  setupShare
};
