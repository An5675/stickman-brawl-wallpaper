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
