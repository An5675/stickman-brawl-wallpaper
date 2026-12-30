using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace StickBrawl
{
    // The page window: a resizable, draggable window that hosts the Stickman Brawl wallpaper
    // (an HTML/JavaScript engine) in Chromium through WebView2. The menu drives the page's own
    // settings (the same properties Wallpaper Engine would send with applyUserProperties).
    class Shell : Form
    {
        Options opt = Options.Load();
        WebView2 view;
        MenuStrip bar;
        NotifyIcon tray;
        WebServer server;
        bool pageReady;
        bool pausedNow;
        ToolStripMenuItem brightMenu;
        string picSentTo;
        readonly Dictionary<string, string> sent = new Dictionary<string, string>();

        public Shell()
        {
            Loc.Lang = opt.Lang;
            Text = "Stickman Brawl";
            StartPosition = FormStartPosition.Manual;
            MinimumSize = new Size(480, 320);
            BackColor = Color.FromArgb(17, 19, 24);
            DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            ApplyBounds();

            bar = BuildMenu();
            Controls.Add(bar);
            MainMenuStrip = bar;

            BuildTray();
        }

        static string WwwDir
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "www"); }
        }

        void ApplyBounds()
        {
            Rectangle r = Screen.PrimaryScreen.WorkingArea;
            Rectangle want = new Rectangle(r.Left + (r.Width - 1000) / 2, r.Top + (r.Height - 620) / 2, 1000, 620);
            if (!string.IsNullOrEmpty(opt.Bounds))
            {
                string[] p = opt.Bounds.Split(',');
                int l, t, w, h;
                if (p.Length == 4 && int.TryParse(p[0], out l) && int.TryParse(p[1], out t)
                    && int.TryParse(p[2], out w) && int.TryParse(p[3], out h) && w >= 480 && h >= 320)
                {
                    want = new Rectangle(l, t, w, h);
                    // keep it reachable even if the monitor layout changed
                    if (!Screen.AllScreens.Any2(want))
                    {
                        want.X = r.Left + 40; want.Y = r.Top + 40;
                    }
                }
            }
            Bounds = want;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                InitWebView();
            }
            catch (Exception ex)
            {
                Program.Log("webview: " + ex.Message);
                FallbackEdge();
            }
        }

        async void InitWebView()
        {
            string udf = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StickBrawl", "wv2");
            Directory.CreateDirectory(udf);
            var env = await CoreWebView2Environment.CreateAsync(null, udf);
            view = new WebView2();
            view.DefaultBackgroundColor = Color.FromArgb(17, 19, 24);
            // Not Dock = Fill: the page must start below the menu bar, or the top of the canvas
            // (score line and tournament bracket) ends up hidden behind it.
            view.Dock = DockStyle.None;
            Controls.Add(view);
            LayoutView();
            await view.EnsureCoreWebView2Async(env);
            var core = view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.SetVirtualHostNameToFolderMapping("stickbrawl.local", WwwDir, CoreWebView2HostResourceAccessKind.Allow);
            try
            {
                Directory.CreateDirectory(PicDir);
                core.SetVirtualHostNameToFolderMapping("brawlpics.local", PicDir, CoreWebView2HostResourceAccessKind.Allow);
            }
            catch (Exception ex) { Program.Log("pics host: " + ex.Message); }
            // The picture background asks for file:///<path>: the page lives on https, where Chromium
            // refuses local files, so these requests are served here.
            core.AddWebResourceRequestedFilter("file:///*", CoreWebView2WebResourceContext.All);
            core.AddWebResourceRequestedFilter("https://stickbrawl.local/__pic/*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += OnLocalFileRequest;
            core.NavigationCompleted += OnNavigated;
            core.Navigate("https://stickbrawl.local/index.html?count=" + opt.Fighters + "&mode=" + opt.Mode +
                          "&speed=" + (opt.Speed / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            Program.Log("webview ready");
        }

        async void OnNavigated(object sender, CoreWebView2NavigationCompletedEventArgs args)
        {
            pageReady = true;
            sent.Clear();
            picSentTo = null;    // a fresh page has no picture URL yet
            // The picture shim must be in place before the settings reach the page, or the engine
            // asks for 'file:///' before it is rewritten.
            try
            {
                string r = await view.CoreWebView2.ExecuteScriptAsync(ClickFx.Js);
                Program.Log("inject: " + r);
            }
            catch (Exception ex) { Program.Log("inject ERR: " + ex.Message); }
            ApplyOptions();
            ApplyPause();
            var probe = new Timer();
            probe.Interval = 2500;
            probe.Tick += delegate { probe.Stop(); probe.Dispose(); ProbePicture(); };
            probe.Start();
        }

        // The chosen picture is copied here and served by a second virtual host: Chromium refuses
        // file:// under an https page, and the www host would answer for /__pic/ itself.
        static string PicDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StickBrawl", "pics"); }
        }

        string PicUrlFor(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            try
            {
                Directory.CreateDirectory(PicDir);
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext.Length < 2 || ext.Length > 6) ext = ".png";
                string name = "bg" + ext;
                foreach (string old in Directory.GetFiles(PicDir, "bg.*"))
                {
                    if (Path.GetFileName(old) != name) { try { File.Delete(old); } catch { } }
                }
                string dest = Path.Combine(PicDir, name);
                File.Copy(path, dest, true);
                return "https://brawlpics.local/" + name;
            }
            catch (Exception ex)
            {
                Program.Log("pic copy: " + ex.Message);
                return "";
            }
        }

        // Runs a script and leaves its answer in the log: the only window we have on the page
        // when something does not work on the user's PC.
        async void RunScript(string js, string tag)
        {
            try
            {
                string r = await view.CoreWebView2.ExecuteScriptAsync(js);
                if (!string.IsNullOrEmpty(r) && r != "null") Program.Log("js " + tag + ": " + (r.Length > 400 ? r.Substring(0, 400) + "..." : r));
            }
            catch (Exception ex) { Program.Log("js " + tag + " ERR: " + ex.Message); }
        }

        void ProbePicture()
        {
            string p = opt.Picture ?? "";
            bool exists = false;
            try { exists = p.Length > 0 && File.Exists(p); } catch { }
            Program.Log("picture: theme=" + opt.Bg + " file=" + p + " exists=" + exists + " bright=" + opt.PictureBright +
                        " value=" + PicturePath());
            RunScript(@"(async function(){try{
                var B = await import('/background.js');
                var p = B.bg.picture;
                return JSON.stringify({ shim: !!window.__sbPicShim, pic: !!p, src: p ? p.src : null,
                  complete: p ? p.complete : null, nw: p ? p.naturalWidth : null,
                  shown: B.shownTheme(), err: window.__sbPicErr || null });
              }catch(e){ return 'probe err ' + e; }})()", "picture");
        }

        void LayoutView()
        {
            if (view == null) return;
            int top = bar != null ? bar.Height : 0;
            view.Bounds = new Rectangle(0, top, ClientSize.Width, Math.Max(1, ClientSize.Height - top));
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutView();
        }

        // When WebView2 (or its runtime) is missing the page is opened by Edge in app mode.
        void FallbackEdge()
        {
            try
            {
                string edge = FindEdge();
                if (edge == null)
                {
                    MessageBox.Show("Serve Microsoft Edge o il runtime WebView2 per mostrare la pagina.",
                        "Stickman Brawl", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                server = new WebServer(WwwDir);
                if (!server.Start())
                {
                    MessageBox.Show("Non riesco ad aprire una porta locale per la pagina.", "Stickman Brawl");
                    return;
                }
                string url = "http://127.0.0.1:" + server.Port + "/index.html?count=" + opt.Fighters + "&mode=" + opt.Mode +
                             "&speed=" + (opt.Speed / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
                var psi = new System.Diagnostics.ProcessStartInfo(edge,
                    "--app=" + url + " --window-size=" + Bounds.Width + "," + Bounds.Height + " --disable-features=Translate");
                System.Diagnostics.Process.Start(psi);
                Program.Log("edge fallback " + url);
                Close();
            }
            catch (Exception ex)
            {
                Program.Log("edge fallback: " + ex.Message);
                MessageBox.Show("Errore nell'apertura della pagina: " + ex.Message, "Stickman Brawl");
            }
        }

        static string FindEdge()
        {
            string[] cand = {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Microsoft\Edge\Application\msedge.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"Microsoft\Edge\Application\msedge.exe")
            };
            for (int i = 0; i < cand.Length; i++) if (File.Exists(cand[i])) return cand[i];
            return null;
        }

        // ---------------------------------------------------------------- settings → page

        static string B(bool v) { return v ? "true" : "false"; }
        static string Q(string s) { return "'" + s + "'"; }

        static void Put(List<KeyValuePair<string, string>> l, string key, string literal)
        {
            l.Add(new KeyValuePair<string, string>(key, literal));
        }

        // Only the properties whose value really changed are sent to the page. The engine starts
        // a new round whenever fightercount, gamemode, roundrules or figurescale arrive: sending
        // the whole set again on every menu click restarted the fight even for weather or click.
        void ApplyOptions()
        {
            if (!pageReady || view == null || view.CoreWebView2 == null) return;
            try
            {
                // The page maps file:/// pictures to a URL it can load: refreshed before the
                // properties, so the engine's image request finds it ready.
                if (opt.Picture != picSentTo)
                {
                    picSentTo = opt.Picture;
                    view.CoreWebView2.ExecuteScriptAsync("window.__sbPicUrl=" + Q(PicUrlFor(opt.Picture)) + ";'pic'");
                }
                var all = new List<KeyValuePair<string, string>>();
                Put(all, "fightercount", opt.Fighters.ToString());
                Put(all, "gamemode", Q(opt.Mode));
                Put(all, "roundrules", Q(opt.Rules));
                Put(all, "gamespeed", opt.Speed.ToString());
                Put(all, "figurescale", opt.Scale.ToString());
                Put(all, "backgroundtheme", Q(opt.Bg));
                Put(all, "picturefile", Q(PicturePath()));
                Put(all, "picturebrightness", opt.PictureBright.ToString());
                Put(all, "weather", Q(opt.Weather));
                Put(all, "platforms", B(opt.Platforms));
                Put(all, "movingplatforms", B(opt.Moving));
                Put(all, "props", B(opt.Props));
                Put(all, "items", B(opt.Items));
                Put(all, "stylesuper", B(opt.Super));
                Put(all, "stylemagic", B(opt.Magic));
                Put(all, "styleninjutsu", B(opt.Ninja));
                Put(all, "showhealth", B(opt.Hp));
                Put(all, "colorful", B(opt.Colorful));
                Put(all, "showscore", B(opt.Score));
                Put(all, "soundeffects", B(opt.Sound));
                Put(all, "slowmofinish", B(opt.Slowmo));
                Put(all, "knockoutreplay", B(opt.Replay));
                Put(all, "reducemotion", B(opt.ReduceMotion));
                Put(all, "clickblast", B(opt.ClickFx == "shock"));
                Put(all, "dragthrow", B(opt.ClickFx == "drag"));      // the engine's own grab and throw
                Put(all, "signaturestyles", B(opt.Signature));
                Put(all, "headgear", B(opt.Headgear));
                Put(all, "soundvolume", opt.Volume.ToString());

                var sb = new System.Text.StringBuilder();
                sb.Append("(function(){try{var L=window.wallpaperPropertyListener;if(!L||!L.applyUserProperties)return 'no-api';var p={");
                var changed = new List<KeyValuePair<string, string>>();
                for (int i = 0; i < all.Count; i++)
                {
                    string k = all[i].Key, v = all[i].Value, old;
                    if (sent.TryGetValue(k, out old) && old == v) continue;
                    sb.Append(k + ":{value:" + v + "},");
                    changed.Add(all[i]);
                }
                if (changed.Count > 0)
                {
                    sb.Append("};L.applyUserProperties(p);return 'ok';}catch(e){return 'err '+e;}})()");
                    view.CoreWebView2.ExecuteScriptAsync(sb.ToString());
                    for (int i = 0; i < changed.Count; i++) sent[changed[i].Key] = changed[i].Value;
                }
                view.CoreWebView2.ExecuteScriptAsync(ClickFx.ModeJs(opt.ClickFx));
            }
            catch (Exception ex) { Program.Log("apply: " + ex.Message); }
        }

        // The engine does img.src = 'file:///' + cfg.picture, so the value has no leading slash and
        // is URL-encoded (spaces, accents).
        string PicturePath()
        {
            if (string.IsNullOrEmpty(opt.Picture)) return "";
            string p = opt.Picture.Replace('\\', '/');
            while (p.StartsWith("/")) p = p.Substring(1);
            string[] parts = p.Split('/');
            for (int i = 0; i < parts.Length; i++) parts[i] = Uri.EscapeDataString(parts[i]);
            return string.Join("/", parts);
        }

        void OnLocalFileRequest(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            try
            {
                string uri = e.Request.Uri;
                if (uri == null) return;
                const string picPrefix = "https://stickbrawl.local/__pic/";
                string path;
                if (uri.StartsWith(picPrefix, StringComparison.OrdinalIgnoreCase))
                    path = Uri.UnescapeDataString(uri.Substring(picPrefix.Length));
                else if (uri.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                    path = new Uri(uri).LocalPath;
                else return;
                if (path.Length > 3 && path[0] == '/' && path[2] == ':') path = path.Substring(1);   // /C:/... -> C:/...
                if (!File.Exists(path) && path.Length > 3 && path[0] == '/') path = path.Substring(1);
                Program.Log("picreq " + uri + " -> " + path + (File.Exists(path) ? " OK" : " MISSING"));
                if (!File.Exists(path))
                {
                    e.Response = view.CoreWebView2.Environment.CreateWebResourceResponse(null, 404, "Not Found", "");
                    return;
                }
                var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                e.Response = view.CoreWebView2.Environment.CreateWebResourceResponse(fs, 200, "OK", "Content-Type: " + MimeOf(path));
            }
            catch (Exception ex) { Program.Log("localfile: " + ex.Message); }
        }

        static string MimeOf(string path)
        {
            string e = Path.GetExtension(path).ToLowerInvariant();
            if (e == ".png") return "image/png";
            if (e == ".jpg" || e == ".jpeg") return "image/jpeg";
            if (e == ".gif") return "image/gif";
            if (e == ".bmp") return "image/bmp";
            if (e == ".webp") return "image/webp";
            return "application/octet-stream";
        }

        // The page holds the fight while Wallpaper Engine (here: the Pause menu) says so.
        void ApplyPause()
        {
            if (!pageReady || view == null || view.CoreWebView2 == null) return;
            try
            {
                view.CoreWebView2.ExecuteScriptAsync(
                    "(function(){try{window.wallpaperPropertyListener.setPaused(" + B(pausedNow) + ");return 'ok';}catch(e){return 'err '+e;}})()");
            }
            catch (Exception ex) { Program.Log("pause: " + ex.Message); }
        }

        // ---------------------------------------------------------------- menu

        MenuStrip BuildMenu()
        {
            var m = new MenuStrip();
            m.BackColor = Color.FromArgb(24, 28, 36);
            m.ForeColor = Color.White;
            m.Renderer = new DarkMenu();
            ToolStripManager.Renderer = new DarkMenu();

            var fighters = new ToolStripMenuItem(Loc.T("fighters"));
            fighters.Tag = "fighters";
            for (int i = 2; i <= 16; i++)
            {
                int n = i;
                var it = new ToolStripMenuItem(n.ToString());
                it.Tag = n.ToString();
                it.Click += delegate { opt.Fighters = n; RefreshChecks(); Changed(); };
                fighters.DropDownItems.Add(it);
            }
            m.Items.Add(fighters);

            m.Items.Add(Combo("mode", new string[] { "m.ffa|ffa", "m.teams2|teams", "m.teams3|teams3", "m.teams4|teams4" },
                delegate (string v) { opt.Mode = v; }));

            m.Items.Add(Combo("rules", new string[] { "r.normal|normal", "r.king|king", "r.boss|boss", "r.ladder|ladder", "r.survival|survival", "r.tournament|tournament", "r.random|random" },
                delegate (string v) { opt.Rules = v; }));

            m.Items.Add(Combo("speed", new string[] { "=50%|50", "=75%|75", "=100%|100", "=125%|125", "=150%|150", "=200%|200" },
                delegate (string v) { opt.Speed = int.Parse(v); }));

            m.Items.Add(Combo("size", new string[] { "=75%|75", "=100%|100", "=125%|125", "=150%|150" },
                delegate (string v) { opt.Scale = int.Parse(v); }));

            var bgMenu = Combo("bg", new string[] { "b.plain|plain", "b.dojo|dojo", "b.rooftop|rooftop", "b.comic|comic", "b.daynight|daynight", "b.arena|arena", "b.picture|picture", "b.random|random" },
                delegate (string v) { opt.Bg = v; });
            var picIt = new ToolStripMenuItem(Loc.T("pic.choose"));
            picIt.Click += delegate { ChoosePicture(); };
            bgMenu.DropDownItems.Add(picIt);
            brightMenu = new ToolStripMenuItem(Loc.T("pic.bright"));
            string[] bl = { "=25%|25", "=50%|50", "=75%|75", "=100%|100" };
            for (int i = 0; i < bl.Length; i++)
            {
                string[] kv = bl[i].Split('|');
                string val = kv[1];
                var bit = new ToolStripMenuItem(kv[0].Substring(1));
                bit.Tag = "bright:" + val;
                bit.Click += delegate { opt.PictureBright = int.Parse(val); RefreshChecks(); Changed(); };
                brightMenu.DropDownItems.Add(bit);
            }
            bgMenu.DropDownItems.Add(brightMenu);
            m.Items.Add(bgMenu);

            m.Items.Add(Combo("weather", new string[] { "w.off|off", "w.rain|rain", "w.snow|snow", "w.random|random" },
                delegate (string v) { opt.Weather = v; }));

            m.Items.Add(Combo("hand", new string[] { "h.shock|shock", "h.bolt|bolt", "h.freeze|freeze", "h.life|life", "h.drag|drag", "h.off|off" },
                delegate (string v) { opt.ClickFx = v; }));

            var extra = new ToolStripMenuItem(Loc.T("extras"));
            extra.DropDownItems.Add(Toggle("x.platforms", delegate { return opt.Platforms; }, delegate (bool v) { opt.Platforms = v; }));
            extra.DropDownItems.Add(Toggle("x.moving", delegate { return opt.Moving; }, delegate (bool v) { opt.Moving = v; }));
            extra.DropDownItems.Add(Toggle("x.props", delegate { return opt.Props; }, delegate (bool v) { opt.Props = v; }));
            extra.DropDownItems.Add(Toggle("x.items", delegate { return opt.Items; }, delegate (bool v) { opt.Items = v; }));
            extra.DropDownItems.Add(Toggle("x.signature", delegate { return opt.Signature; }, delegate (bool v) { opt.Signature = v; }));
            extra.DropDownItems.Add(Toggle("x.headgear", delegate { return opt.Headgear; }, delegate (bool v) { opt.Headgear = v; }));
            extra.DropDownItems.Add(Toggle("x.super", delegate { return opt.Super; }, delegate (bool v) { opt.Super = v; }));
            extra.DropDownItems.Add(Toggle("x.magic", delegate { return opt.Magic; }, delegate (bool v) { opt.Magic = v; }));
            extra.DropDownItems.Add(Toggle("x.ninja", delegate { return opt.Ninja; }, delegate (bool v) { opt.Ninja = v; }));
            extra.DropDownItems.Add(Toggle("x.hp", delegate { return opt.Hp; }, delegate (bool v) { opt.Hp = v; }));
            extra.DropDownItems.Add(Toggle("x.colorful", delegate { return opt.Colorful; }, delegate (bool v) { opt.Colorful = v; }));
            extra.DropDownItems.Add(Toggle("x.score", delegate { return opt.Score; }, delegate (bool v) { opt.Score = v; }));
            extra.DropDownItems.Add(Toggle("x.sound", delegate { return opt.Sound; }, delegate (bool v) { opt.Sound = v; }));
            extra.DropDownItems.Add(Toggle("x.slowmo", delegate { return opt.Slowmo; }, delegate (bool v) { opt.Slowmo = v; }));
            extra.DropDownItems.Add(Toggle("x.replay", delegate { return opt.Replay; }, delegate (bool v) { opt.Replay = v; }));
            extra.DropDownItems.Add(Toggle("x.reducemotion", delegate { return opt.ReduceMotion; }, delegate (bool v) { opt.ReduceMotion = v; }));
            m.Items.Add(extra);

            // Pause: holds the fight through the page's own setPaused (as Wallpaper Engine does)
            var pause = new ToolStripMenuItem(Loc.T("pause"));
            pause.CheckOnClick = true;
            pause.Checked = pausedNow;
            pause.Click += delegate { pausedNow = pause.Checked; ApplyPause(); };
            m.Items.Add(pause);

            m.Items.Add(Combo("lang", new string[] { "=English|en", "=Italiano|it", "=Español|es", "=中文|zh", "=日本語|ja", "=한국어|ko" },
                delegate (string v) { opt.Lang = v; Loc.Lang = v; RebuildMenu(); }));

            var win = new ToolStripMenuItem(Loc.T("window"));
            var reset = new ToolStripMenuItem(Loc.T("n.reset"));
            reset.Click += delegate { Bounds = new Rectangle(120, 120, 1000, 620); };
            win.DropDownItems.Add(reset);
            var top = new ToolStripMenuItem(Loc.T("n.top"));
            top.CheckOnClick = true;
            top.Click += delegate { TopMost = top.Checked; };
            win.DropDownItems.Add(top);
            var quit = new ToolStripMenuItem(Loc.T("n.quit"));
            quit.Click += delegate { Close(); };
            win.DropDownItems.Add(quit);
            m.Items.Add(win);

            foreach (ToolStripItem it in m.Items) PaintItems(it, m.Font);
            return m;
        }

        // White text on the dark dropdowns, all the way down, with the strip font carried over so
        // the CJK entries keep their own script shapes.
        static void PaintItems(ToolStripItem root, Font font)
        {
            var t = root as ToolStripMenuItem;
            root.ForeColor = Color.White;
            root.Font = font;
            if (t == null) return;
            // Each dropdown carries its own colours: the separator keeps its light system
            // background unless the dropdown itself is dark.
            if (t.DropDownItems.Count > 0)
            {
                t.DropDown.BackColor = Color.FromArgb(28, 32, 42);
                t.DropDown.ForeColor = Color.White;
            }
            foreach (ToolStripItem sub in t.DropDownItems) PaintItems(sub, font);
        }

        ToolStripMenuItem Combo(string key, string[] pairs, Action<string> set)
        {
            var top = new ToolStripMenuItem(Loc.T(key));
            top.Tag = key;
            foreach (string entry in pairs)
            {
                string[] kv = entry.Split('|');
                string label = kv[0].StartsWith("=") ? kv[0].Substring(1) : Loc.T(kv[0]);
                string value = kv[1];
                var it = new ToolStripMenuItem(label);
                it.Tag = value;
                it.Click += delegate
                {
                    set(value);
                    RefreshChecks();
                    Changed();
                };
                top.DropDownItems.Add(it);
            }
            return top;
        }

        ToolStripMenuItem Toggle(string key, Func<bool> get, Action<bool> set)
        {
            var it = new ToolStripMenuItem(Loc.T(key));
            it.CheckOnClick = true;
            it.Checked = get();
            it.Click += delegate
            {
                set(it.Checked);
                Changed();
            };
            return it;
        }

        // The value the ticked entry must have for a given menu.
        string CurrentOf(string key)
        {
            switch (key)
            {
                case "fighters": return opt.Fighters.ToString();
                case "mode": return opt.Mode;
                case "rules": return opt.Rules;
                case "speed": return opt.Speed.ToString();
                case "size": return opt.Scale.ToString();
                case "bg": return opt.Bg;
                case "weather": return opt.Weather;
                case "hand": return opt.ClickFx;
                case "lang": return opt.Lang;
            }
            return null;
        }

        // Re-tick every radio entry from the current options (the values live in each Tag).
        void RefreshChecks()
        {
            foreach (ToolStripItem top0 in bar.Items)
            {
                var top = top0 as ToolStripMenuItem;
                if (top == null || top.DropDownItems.Count == 0) continue;
                var key = top.Tag as string;
                string cur = key != null ? CurrentOf(key) : null;
                if (cur == null) continue;
                foreach (ToolStripItem sub in top.DropDownItems)
                {
                    var s = sub as ToolStripMenuItem;
                    if (s == null || s.CheckOnClick) continue;          // toggles keep their own state
                    s.Checked = (s.Tag as string) == cur;
                }
            }
            if (brightMenu != null)
            {
                foreach (ToolStripItem sub in brightMenu.DropDownItems)
                {
                    var s = sub as ToolStripMenuItem;
                    if (s != null) s.Checked = (s.Tag as string) == "bright:" + opt.PictureBright;
                }
            }
        }

        // The language changed: rebuild the bar with the new labels.
        void RebuildMenu()
        {
            SuspendLayout();
            Controls.Remove(bar);
            bar.Dispose();
            bar = BuildMenu();
            RefreshChecks();
            Controls.Add(bar);
            MainMenuStrip = bar;
            bar.BringToFront();
            ResumeLayout();
            LayoutView();
            BuildTray();
            Changed();
        }

        // A picture of the user as background: the engine shows it dark under its veil so the
        // fighters stay readable.
        void ChoosePicture()
        {
            try
            {
                string chosen = null;
                using (var dlg = new OpenFileDialog())
                {
                    dlg.Title = Loc.T("pic.choose");
                    dlg.Filter = "Images|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp";
                    // Path.GetDirectoryName throws on an empty or malformed path
                    string dir = "";
                    try { if (!string.IsNullOrEmpty(opt.Picture)) dir = Path.GetDirectoryName(opt.Picture) ?? ""; } catch { }
                    if (dir.Length > 0 && Directory.Exists(dir)) dlg.InitialDirectory = dir;
                    if (dlg.ShowDialog(this) != DialogResult.OK) return;
                    chosen = dlg.FileName;
                }
                if (string.IsNullOrEmpty(chosen)) return;
                opt.Picture = chosen;
                opt.Bg = "picture";
                RefreshChecks();
                Changed();
            }
            catch (Exception ex)
            {
                Program.Log("picture: " + ex.Message);
                MessageBox.Show("Could not open the picture: " + ex.Message, "Stickman Brawl");
            }
        }

        void Changed()
        {
            ApplyOptions();
            SaveNow();
        }

        void BuildTray()
        {
            try
            {
                if (tray != null) { tray.Visible = false; tray.Dispose(); tray = null; }
                tray = new NotifyIcon();
                tray.Icon = Icon;
                tray.Text = "Stickman Brawl";
                tray.Visible = true;
                var cm = new ContextMenuStrip();
                cm.Items.Add(Loc.T("tray.show"), null, delegate { Show(); WindowState = FormWindowState.Normal; Activate(); });
                cm.Items.Add(Loc.T("n.quit"), null, delegate { Close(); });
                tray.ContextMenuStrip = cm;
                tray.DoubleClick += delegate { Show(); WindowState = FormWindowState.Normal; Activate(); };
            }
            catch (Exception ex) { Program.Log("tray: " + ex.Message); }
        }

        void SaveNow()
        {
            opt.Bounds = Bounds.Left + "," + Bounds.Top + "," + Bounds.Width + "," + Bounds.Height;
            opt.Save();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            SaveNow();
            try { if (tray != null) { tray.Visible = false; tray.Dispose(); } } catch { }
            try { if (server != null) server.Stop(); } catch { }
            try { if (view != null) view.Dispose(); } catch { }
        }
    }

    // Explicit dark renderer: the colour table alone leaves some parts (the open top-level
    // entry, the check column) light on Windows, so backgrounds, text, border and tick are
    // painted here.
    class DarkMenu : ToolStripProfessionalRenderer
    {
        static readonly Color Bar = Color.FromArgb(24, 28, 36);
        static readonly Color Drop = Color.FromArgb(28, 32, 42);
        static readonly Color Hot = Color.FromArgb(60, 70, 92);
        static readonly Color Edge = Color.FromArgb(60, 68, 86);

        public DarkMenu() : base(new DarkColors()) { RoundedEdges = false; }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            Color c = (e.ToolStrip is MenuStrip) ? Bar : Drop;
            using (var b = new SolidBrush(c)) e.Graphics.FillRectangle(b, new Rectangle(0, 0, e.ToolStrip.Width, e.ToolStrip.Height));
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (var p = new Pen(Edge)) e.Graphics.DrawRectangle(p, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            bool hot = e.Item.Selected || e.Item.Pressed;
            Color c = hot ? Hot : (e.Item.Owner is MenuStrip ? Bar : Drop);
            using (var b = new SolidBrush(c)) e.Graphics.FillRectangle(b, new Rectangle(0, 0, e.Item.Width, e.Item.Height));
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = Color.White;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e)
        {
            using (var b = new SolidBrush(Drop)) e.Graphics.FillRectangle(b, e.AffectedBounds);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle r = e.ImageRectangle;
            using (var b = new SolidBrush(Color.FromArgb(70, 84, 112))) e.Graphics.FillRectangle(b, r);
            using (var p = new Pen(Color.White, 2f))
            {
                Point[] pts = new Point[] {
                    new Point(r.Left + r.Width / 5, r.Top + r.Height / 2),
                    new Point(r.Left + r.Width * 45 / 100, r.Bottom - r.Height / 4),
                    new Point(r.Right - r.Width / 6, r.Top + r.Height / 4)
                };
                e.Graphics.DrawLines(p, pts);
            }
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            // The separator keeps its light system background unless it is filled here too.
            using (var b = new SolidBrush(e.Item.Owner is MenuStrip ? Bar : Drop))
                e.Graphics.FillRectangle(b, new Rectangle(0, 0, e.Item.Width, e.Item.Height));
            using (var p = new Pen(Edge)) e.Graphics.DrawLine(p, 6, e.Item.Height / 2, e.Item.Width - 6, e.Item.Height / 2);
        }
    }

    // Dark colours for the menu strip (the default renderer is light grey).
    class DarkColors : ProfessionalColorTable
    {
        public override Color MenuItemSelected { get { return Color.FromArgb(60, 70, 92); } }
        public override Color MenuItemBorder { get { return Color.FromArgb(80, 92, 118); } }
        public override Color MenuStripGradientBegin { get { return Color.FromArgb(24, 28, 36); } }
        public override Color MenuStripGradientEnd { get { return Color.FromArgb(24, 28, 36); } }
        public override Color ToolStripDropDownBackground { get { return Color.FromArgb(28, 32, 42); } }
        public override Color ImageMarginGradientBegin { get { return Color.FromArgb(28, 32, 42); } }
        public override Color ImageMarginGradientMiddle { get { return Color.FromArgb(28, 32, 42); } }
        public override Color ImageMarginGradientEnd { get { return Color.FromArgb(28, 32, 42); } }
        public override Color MenuBorder { get { return Color.FromArgb(60, 68, 86); } }
        // The open/active top-level entry: without these it keeps the light system gradient
        // and the white text disappears on it.
        public override Color MenuItemPressedGradientBegin { get { return Color.FromArgb(60, 70, 92); } }
        public override Color MenuItemPressedGradientEnd { get { return Color.FromArgb(60, 70, 92); } }
        public override Color MenuItemPressedGradientMiddle { get { return Color.FromArgb(60, 70, 92); } }
        public override Color MenuItemSelectedGradientBegin { get { return Color.FromArgb(60, 70, 92); } }
        public override Color MenuItemSelectedGradientEnd { get { return Color.FromArgb(60, 70, 92); } }
        public override Color CheckBackground { get { return Color.FromArgb(40, 46, 60); } }
        public override Color CheckSelectedBackground { get { return Color.FromArgb(70, 84, 112); } }
        public override Color CheckPressedBackground { get { return Color.FromArgb(70, 84, 112); } }
        public override Color SeparatorDark { get { return Color.FromArgb(60, 68, 86); } }
        public override Color SeparatorLight { get { return Color.FromArgb(60, 68, 86); } }
        public override Color RaftingContainerGradientBegin { get { return Color.FromArgb(24, 28, 36); } }
        public override Color RaftingContainerGradientEnd { get { return Color.FromArgb(24, 28, 36); } }
    }

    static class ScreenExt
    {
        public static bool Any2(this Screen[] screens, Rectangle r)
        {
            for (int i = 0; i < screens.Length; i++)
            {
                Rectangle w = screens[i].WorkingArea;
                if (r.Left < w.Right && r.Right > w.Left && r.Top < w.Bottom && r.Bottom > w.Top) return true;
            }
            return false;
        }
    }
}
