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
    const screenW = info.windowWidth || 390;
    const screenH = info.windowHeight || 844;
    const dpr = Math.min(info.pixelRatio || 2, 2);
    let topSafe = (info.safeArea && info.safeArea.top) ? info.safeArea.top : (info.statusBarHeight || 24);
    try {
      if (typeof wx.getMenuButtonBoundingClientRect === 'function') {
        const menu = wx.getMenuButtonBoundingClientRect();
        if (menu && menu.bottom) {
          topSafe = Math.max(topSafe, menu.bottom + 4);
        }
      }
    } catch (e) {}
    const bottomSafe = (info.safeArea && info.screenHeight)
      ? Math.max(0, info.screenHeight - info.safeArea.bottom)
      : 12;
    return { screenW, screenH, dpr, topSafe, bottomSafe };
  }
  if (isBrowser) {
    const host = document.getElementById('game-stage');
    const screenW = host ? host.clientWidth : Math.min(window.innerWidth, 430);
    const screenH = host ? host.clientHeight : Math.min(window.innerHeight, 860);
    const dpr = Math.min(window.devicePixelRatio || 2, 2);
    return { screenW, screenH, dpr, topSafe: 10, bottomSafe: 10 };
  }
  return { screenW: 390, screenH: 844, dpr: 1, topSafe: 10, bottomSafe: 10 };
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
  const logicalW = 390;
  const aspect = metrics.screenH / Math.max(1, metrics.screenW);
  const logicalH = Math.max(700, Math.min(900, Math.round(logicalW * aspect)));
  const scale = metrics.screenW / logicalW;
  const topSafe = Math.min(68, Math.round(metrics.topSafe / scale));
  const bottomSafe = Math.min(36, Math.round(metrics.bottomSafe / scale));

  let canvas;
  if (isWeChat) {
    canvas = wx.createCanvas();
    canvas.width = Math.round(metrics.screenW * metrics.dpr);
    canvas.height = Math.round(metrics.screenH * metrics.dpr);
  } else if (isBrowser) {
    canvas = document.getElementById('game-canvas') || document.createElement('canvas');
    canvas.width = Math.round(metrics.screenW * metrics.dpr);
    canvas.height = Math.round(metrics.screenH * metrics.dpr);
    canvas.style.width = metrics.screenW + 'px';
    canvas.style.height = metrics.screenH + 'px';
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
    logicalW,
    logicalH,
    screenW: metrics.screenW,
    screenH: metrics.screenH,
    dpr: metrics.dpr,
    scaleX: (metrics.screenW * metrics.dpr) / logicalW,
    scaleY: (metrics.screenH * metrics.dpr) / logicalH,
    topSafe,
    bottomSafe
  };
}

function bindInput(view, handlers) {
  const toLogical = (clientX, clientY) => {
    if (isWeChat) {
      return {
        x: (clientX / view.screenW) * view.logicalW,
        y: (clientY / view.screenH) * view.logicalH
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
  if (!isWeChat || typeof wx.vibrateShort !== 'function') return;
  try {
    wx.vibrateShort({ type: type || 'light' });
  } catch (e) {}
}

let cachedRewardedAd = null;

function showRewardedVideoAd(reason, callbacks) {
  const onReward = callbacks && callbacks.onReward ? callbacks.onReward : function () {};
  const onCancel = callbacks && callbacks.onCancel ? callbacks.onCancel : function () {};
  const onSimulate = callbacks && callbacks.onSimulate ? callbacks.onSimulate : null;

  if (isWeChat && typeof wx.createRewardedVideoAd === 'function') {
    const adUnitId = AD_UNIT_IDS.rewardedRescue;
    if (!adUnitId || adUnitId.indexOf('xxxx') !== -1) {
      if (onSimulate) {
        onSimulate(reason, onReward, onCancel);
        return;
      }
    }
    try {
      if (!cachedRewardedAd) {
        cachedRewardedAd = wx.createRewardedVideoAd({ adUnitId });
      }
      const ad = cachedRewardedAd;
      const handleClose = (res) => {
        ad.offClose(handleClose);
        if ((res && res.isEnded) || res === undefined) {
          onReward();
        } else {
          onCancel('视频未完整观看');
        }
      };
      ad.onClose(handleClose);
      ad.show().catch(() => {
        ad.load()
          .then(() => ad.show())
          .catch(() => {
            ad.offClose(handleClose);
            if (onSimulate) {
              onSimulate(reason, onReward, onCancel);
            } else {
              onCancel('广告加载失败，请稍后重试');
            }
          });
      });
      return;
    } catch (e) {
      if (onSimulate) {
        onSimulate(reason, onReward, onCancel);
        return;
      }
      onCancel('广告暂不可用');
      return;
    }
  }

  if (onSimulate) {
    onSimulate(reason, onReward, onCancel);
  } else {
    onReward();
  }
}

function loadImage(relPath, onLoad) {
  try {
    let img;
    let src = relPath;
    if (isWeChat && typeof wx.createImage === 'function') {
      img = wx.createImage();
    } else if (isBrowser) {
      img = new Image();
      const base = window.__TIEJIANG_ASSET_BASE__ || '';
      src = base + relPath;
    } else {
      return null;
    }
    img.onload = function () {
      onLoad && onLoad(img);
    };
    img.src = src;
    return img;
  } catch (e) {
    return null;
  }
}

function requestFrame(cb) {
  if (typeof requestAnimationFrame === 'function') {
    return requestAnimationFrame(cb);
  }
  return setTimeout(() => cb(Date.now()), 16);
}

module.exports = {
  isWeChat,
  isBrowser,
  AD_UNIT_IDS,
  ensureThreeShims,
  createOffscreenCanvas,
  createMainCanvas,
  bindInput,
  storage,
  createAudioContext,
  vibrate,
  showRewardedVideoAd,
  loadImage,
  requestFrame
};
