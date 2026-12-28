namespace StickBrawl
{
    // The click effects injected into the page (the engine in www/ stays untouched).
    // Modes: shock = the engine's own shockwave (cfg.clickBlast), bolt = lightning strike,
    // freeze = ice that freezes whoever is near the click, off = nothing.
    // The effects reuse the engine's own modules through dynamic import(): the ES module
    // registry is shared, so they are the very same objects the fight runs on.
    static class ClickFx
    {
        public const string Js = @"(function(){
  // Local pictures: the engine asks for 'file:///<path>', which Chromium refuses from an https
  // page, so the request is turned into https://stickbrawl.local/__pic/<path>, served by the shell.
  try {
    var d = Object.getOwnPropertyDescriptor(HTMLImageElement.prototype, 'src');
    if (d && d.set && !window.__sbPicShim) {
      window.__sbPicShim = true;
      Object.defineProperty(HTMLImageElement.prototype, 'src', {
        configurable: true,
        get: function(){ return d.get.call(this); },
        set: function(v){
          var s = String(v);
          if (s.indexOf('file:///') === 0) s = window.__sbPicUrl || ('https://stickbrawl.local/__pic/' + s.slice(8));
          return d.set.call(this, s);
        }
      });
    }
  } catch (e) { window.__sbPicErr = String(e); }
  if (window.__sbClickReady) return 'already';
  window.__sbClickReady = true;
  window.__sbClick = { mode: 'shock', at: -9 };
  (async function(){
    try {
      var W = await import('/world.js');
      var X = await import('/fx.js');
      var M = await import('/moves.js');
      var A = await import('/sound.js');
      window.__sbClickFx = function(e){
        var mode = window.__sbClick ? window.__sbClick.mode : 'shock';
        if (mode !== 'bolt' && mode !== 'freeze' && mode !== 'life') return;
        if (e.button > 0) return;
        var now = (e.timeStamp || performance.now()) / 1000;
        if (now - window.__sbClick.at < 0.35) return;
        window.__sbClick.at = now;
        var z = W.S * W.view.z;
        var wx = (e.clientX - W.view.x) / z, wy = (e.clientY - W.view.y) / z;
        var R = 120, RY = 150;
        if (mode === 'bolt') {
          var pts = [];
          for (var y = 0, x = wx; y < wy; y += 24 + Math.random() * 16) { pts.push([x, y]); x = wx + (Math.random() * 26 - 13); }
          pts.push([wx, wy]);
          X.addFx({ type: 'bolt', pts: pts, dur: 0.25, col: M.ELEMENT.bolt });
          X.addFx({ type: 'flash', dur: 0.12 });
          X.spawnSparks(wx, wy, M.ELEMENT.bolt, 14, true, 1.5);
          A.sfx('zap', wx, 1.2);
          W.setShake(Math.max(W.shake, 8));
        } else if (mode === 'life') {
          R = 130; RY = 160;
          X.addFx({ type: 'ring', x: wx, y: wy, r0: 6, r1: 64, dur: 0.45, w: 2.5, col: '#8dff9e' });
          X.spawnSparks(wx, wy, '#8dff9e', 18, true, 1.2);
          A.sfx('shield', wx, 0.7);
        } else {
          R = 135; RY = 175;
          X.addFx({ type: 'ring', x: wx, y: wy, r0: 6, r1: 70, dur: 0.32, w: 2.5, col: M.ELEMENT.ice });
          X.spawnSparks(wx, wy, M.ELEMENT.ice, 20, true, 1.2);
          A.sfx('freeze', wx, 0.8);
        }
        var fighters = W.fighters;
        for (var i = 0; i < fighters.length; i++) {
          var f = fighters[i];
          if (!f.alive || f.invis) continue;
          if (f.state === 'wait' || f.state === 'thrown') continue;
          if (mode !== 'life' && !f.hittable) continue;
          var c = f.bodyPoint();
          var dx = c.x - wx, dy = c.y - wy;
          if (Math.abs(dx) > R || Math.abs(dy) > RY) continue;
          if (mode === 'life') {
            // 3.5% of the fighter's own health, up to the full bar
            var before = f.hp;
            f.hp = Math.min(f.maxHp, f.hp + f.maxHp * 0.035);
            if (f.hp > before) X.spawnSparks(c.x, c.y, '#8dff9e', 8, false, 1.0);
            continue;
          }
          var att = { facing: dx >= 0 ? 1 : -1, might: 1, state: 'idle', owner: null };
          if (mode === 'bolt') {
            f.takeHit(att, { id: 'clickbolt', dmg: 9, push: 34 }, 'body', c,
              { unblockable: true, launch: { vx: (dx >= 0 ? 1 : -1) * 130, va: 420 }, big: true });
          } else {
            f.takeHit(att, { id: 'clickice', dmg: 3, push: 20 }, 'body', c, { unblockable: true, freeze: 2.2 });
            X.spawnSparks(c.x, c.y, M.ELEMENT.ice, 10);
          }
        }
      };
      window.addEventListener('pointerdown', window.__sbClickFx);

      // ---- Divine drag: hold a fighter, carry it, drop it (state 'wait' = no action, no gravity)
      var drag = null;
      function toWorld(e) {
        var z = W.S * W.view.z;
        return { x: (e.clientX - W.view.x) / z, y: (e.clientY - W.view.y) / z };
      }
      function drop(f, vx, va) {
        f.setState('air');
        f.vx = vx; f.va = va; f.vz = 0;
      }
      function pinLoop() {
        if (drag) {
          if (!window.__sbClick || window.__sbClick.mode !== 'drag' || !drag.f.alive) {
            var lost = drag.f; drag = null; if (lost.alive) drop(lost, 0, 0);
          } else {
            var f = drag.f;
            f.x = Math.max(14, Math.min(W.worldW - 14, drag.wx));
            var alt = W.groundY(f.z) - drag.wy - 50;
            f.alt = Math.max(0, Math.min(W.maxAlt(f.z), alt));
            f.vx = 0; f.vy = 0; f.va = 0; f.vz = 0;
          }
        }
        requestAnimationFrame(pinLoop);
      }
      requestAnimationFrame(pinLoop);

      window.__sbDragDown = function(e){
        if (!window.__sbClick || window.__sbClick.mode !== 'drag' || e.button > 0 || drag) return;
        var p = toWorld(e);
        var best = null, bestD = 85;
        var fs = W.fighters;
        for (var i = 0; i < fs.length; i++) {
          var f = fs[i];
          if (!f.alive || f.invis || f.state === 'thrown') continue;
          var c = f.bodyPoint();
          var dx = c.x - p.x, dy = c.y - p.y;
          var d = Math.sqrt(dx * dx + dy * dy * 1.3);
          if (d < bestD) { bestD = d; best = f; }
        }
        if (!best) return;
        drag = { f: best, wx: p.x, wy: p.y, hx: p.x, hy: p.y, t: e.timeStamp || performance.now(), vx: 0, vy: 0 };
        best.setState('wait');
        best.vx = 0; best.vy = 0; best.va = 0; best.vz = 0;
        X.spawnSparks(p.x, p.y, '#fff1b8', 10, true, 1.0);
      };
      window.__sbDragMove = function(e){
        if (!drag) return;
        var p = toWorld(e), now = e.timeStamp || performance.now();
        var dt = Math.max(1, now - drag.t) / 1000;
        drag.vx = (p.x - drag.hx) / dt;
        drag.vy = (p.y - drag.hy) / dt;
        drag.hx = p.x; drag.hy = p.y; drag.t = now;
        drag.wx = p.x; drag.wy = p.y;
      };
      window.__sbDragUp = function(e){
        if (!drag) return;
        var f = drag.f, c = f.bodyPoint();
        var vx = Math.max(-700, Math.min(700, drag.vx)) * 0.55;
        var va = Math.max(-700, Math.min(700, -drag.vy)) * 0.45;
        drag = null;
        drop(f, vx, va);
        X.spawnSparks(c.x, c.y, '#fff1b8', 8, true, 1.0);
      };
      window.addEventListener('pointerdown', window.__sbDragDown);
      window.addEventListener('pointermove', window.__sbDragMove);
      window.addEventListener('pointerup', window.__sbDragUp);
      window.addEventListener('pointercancel', window.__sbDragUp);

      window.__sbClickReady = 'ready';
    } catch (err) { window.__sbClickErr = String(err); }
  })();
  return 'init';
})()";

        public static string ModeJs(string mode)
        {
            return "(function(){ if(!window.__sbClick) window.__sbClick={mode:'shock'}; window.__sbClick.mode='" + mode +
                   "'; return window.__sbClick.mode + (window.__sbClickErr ? ' ERR ' + window.__sbClickErr : ''); })()";
        }
    }
}
