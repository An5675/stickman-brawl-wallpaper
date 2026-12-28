using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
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

        public Shell()
        {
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
            view.Dock = DockStyle.Fill;
            view.DefaultBackgroundColor = Color.FromArgb(17, 19, 24);
            Controls.Add(view);
            view.BringToFront();
            await view.EnsureCoreWebView2Async(env);
            var core = view.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.SetVirtualHostNameToFolderMapping("stickbrawl.local", WwwDir, CoreWebView2HostResourceAccessKind.Allow);
            core.NavigationCompleted += delegate
            {
                pageReady = true;
                sent.Clear();
                try { core.ExecuteScriptAsync(ClickFx.Js); } catch (Exception ex) { Program.Log("clickfx: " + ex.Message); }
                ApplyOptions();
            };
            core.Navigate("https://stickbrawl.local/index.html?count=" + opt.Fighters + "&mode=" + opt.Mode +
                          "&speed=" + (opt.Speed / 100.0).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture));
            Program.Log("webview ready");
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

        readonly Dictionary<string, string> sent = new Dictionary<string, string>();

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
                var all = new List<KeyValuePair<string, string>>();
                Put(all, "fightercount", opt.Fighters.ToString());
                Put(all, "gamemode", Q(opt.Mode));
                Put(all, "roundrules", Q(opt.Rules));
                Put(all, "gamespeed", opt.Speed.ToString());
                Put(all, "figurescale", opt.Scale.ToString());
                Put(all, "backgroundtheme", Q(opt.Bg));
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

        // ---------------------------------------------------------------- menu

        MenuStrip BuildMenu()
        {
            var m = new MenuStrip();
            m.BackColor = Color.FromArgb(24, 28, 36);
            m.ForeColor = Color.White;
            m.Renderer = new DarkMenu();
            ToolStripManager.Renderer = new DarkMenu();

            var fighters = new ToolStripMenuItem("Lottatori");
            for (int i = 2; i <= 16; i++)
            {
                int n = i;
                var it = new ToolStripMenuItem(n.ToString());
                it.Checked = opt.Fighters == n;
                it.Click += delegate { opt.Fighters = n; RefreshChecks(); Changed(); };
                fighters.DropDownItems.Add(it);
            }
            m.Items.Add(fighters);

            m.Items.Add(Combo("Modalità", new string[] { "Tutti contro tutti|ffa", "Squadre 2|teams", "Squadre 3|teams3", "Squadre 4|teams4" },
                delegate (string v) { opt.Mode = v; }, delegate { return opt.Mode; }));

            m.Items.Add(Combo("Regole", new string[] { "Normale|normal", "Re|king", "Boss|boss", "Scala|ladder", "Sopravvivenza|survival", "Torneo|tournament" },
                delegate (string v) { opt.Rules = v; }, delegate { return opt.Rules; }));

            m.Items.Add(Combo("Velocità", new string[] { "50%|50", "75%|75", "100%|100", "125%|125", "150%|150", "200%|200" },
                delegate (string v) { opt.Speed = int.Parse(v); }, delegate { return opt.Speed.ToString(); }));

            m.Items.Add(Combo("Dimensione", new string[] { "75%|75", "100%|100", "125%|125", "150%|150" },
                delegate (string v) { opt.Scale = int.Parse(v); }, delegate { return opt.Scale.ToString(); }));

            m.Items.Add(Combo("Sfondo", new string[] { "Semplice|plain", "Dojo|dojo", "Tetto|rooftop", "Comic|comic", "Giorno/Notte|daynight", "Arena|arena" },
                delegate (string v) { opt.Bg = v; }, delegate { return opt.Bg; }));

            m.Items.Add(Combo("Meteo", new string[] { "No|off", "Pioggia|rain", "Neve|snow", "Casuale|random" },
                delegate (string v) { opt.Weather = v; }, delegate { return opt.Weather; }));

            m.Items.Add(Combo("Click", new string[] { "Onda d'urto|shock", "Fulmine|bolt", "Congelamento|freeze", "Nessuno|off" },
                delegate (string v) { opt.ClickFx = v; }, delegate { return opt.ClickFx; }));

            var extra = new ToolStripMenuItem("Extra");
            extra.DropDownItems.Add(Toggle("Piattaforme", delegate { return opt.Platforms; }, delegate (bool v) { opt.Platforms = v; }));
            extra.DropDownItems.Add(Toggle("Piattaforme mobili", delegate { return opt.Moving; }, delegate (bool v) { opt.Moving = v; }));
            extra.DropDownItems.Add(Toggle("Casse e barili", delegate { return opt.Props; }, delegate (bool v) { opt.Props = v; }));
            extra.DropDownItems.Add(Toggle("Oggetti (bastone, boomerang, cuore)", delegate { return opt.Items; }, delegate (bool v) { opt.Items = v; }));
            extra.DropDownItems.Add(Toggle("Colpi speciali", delegate { return opt.Super; }, delegate (bool v) { opt.Super = v; }));
            extra.DropDownItems.Add(Toggle("Magia", delegate { return opt.Magic; }, delegate (bool v) { opt.Magic = v; }));
            extra.DropDownItems.Add(Toggle("Ninjutsu", delegate { return opt.Ninja; }, delegate (bool v) { opt.Ninja = v; }));
            extra.DropDownItems.Add(Toggle("Barre della vita", delegate { return opt.Hp; }, delegate (bool v) { opt.Hp = v; }));
            extra.DropDownItems.Add(Toggle("Colore diverso a testa", delegate { return opt.Colorful; }, delegate (bool v) { opt.Colorful = v; }));
            extra.DropDownItems.Add(Toggle("Punteggio", delegate { return opt.Score; }, delegate (bool v) { opt.Score = v; }));
            extra.DropDownItems.Add(Toggle("Suoni", delegate { return opt.Sound; }, delegate (bool v) { opt.Sound = v; }));
            extra.DropDownItems.Add(Toggle("Finale al rallentatore", delegate { return opt.Slowmo; }, delegate (bool v) { opt.Slowmo = v; }));
            extra.DropDownItems.Add(Toggle("Replay del KO", delegate { return opt.Replay; }, delegate (bool v) { opt.Replay = v; }));
            extra.DropDownItems.Add(Toggle("Riduci lampeggi e scosse", delegate { return opt.ReduceMotion; }, delegate (bool v) { opt.ReduceMotion = v; }));
            m.Items.Add(extra);

            var win = new ToolStripMenuItem("Finestra");
            var reset = new ToolStripMenuItem("Ripristina dimensione");
            reset.Click += delegate { Bounds = new Rectangle(120, 120, 1000, 620); };
            win.DropDownItems.Add(reset);
            var top = new ToolStripMenuItem("Sempre in primo piano");
            top.CheckOnClick = true;
            top.Click += delegate { TopMost = top.Checked; };
            win.DropDownItems.Add(top);
            var quit = new ToolStripMenuItem("Esci");
            quit.Click += delegate { Close(); };
            win.DropDownItems.Add(quit);
            m.Items.Add(win);
            foreach (ToolStripItem it in m.Items) PaintItems(it);
            return m;
        }

        // White text on the dark dropdowns, all the way down.
        static void PaintItems(ToolStripItem root)
        {
            var t = root as ToolStripMenuItem;
            root.ForeColor = Color.White;
            if (t == null) return;
            foreach (ToolStripItem sub in t.DropDownItems) PaintItems(sub);
        }

        ToolStripMenuItem Combo(string title, string[] opts, Action<string> set, Func<string> get)
        {
            var top = new ToolStripMenuItem(title);
            foreach (string entry in opts)
            {
                string[] kv = entry.Split('|');
                string label = kv[0], value = kv[1];
                var it = new ToolStripMenuItem(label);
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

        ToolStripMenuItem Toggle(string label, Func<bool> get, Action<bool> set)
        {
            var it = new ToolStripMenuItem(label);
            it.CheckOnClick = true;
            it.Checked = get();
            it.Click += delegate
            {
                set(it.Checked);
                Changed();
            };
            return it;
        }

        // Re-tick every entry from the current options (cheap: the menu is small).
        void RefreshChecks()
        {
            foreach (ToolStripItem top in bar.Items)
            {
                var t = top as ToolStripMenuItem;
                if (t == null || t.DropDownItems.Count == 0) continue;
                foreach (ToolStripItem sub in t.DropDownItems)
                {
                    var s = sub as ToolStripMenuItem;
                    if (s == null) continue;
                    if (s.CheckOnClick) continue;                       // toggles keep their state
                    if (s.Text == "Ripristina dimensione" || s.Text == "Sempre in primo piano" || s.Text == "Esci") continue;
                    // radio lists: tick when the label matches the current value
                    bool on = false;
                    switch (t.Text)
                    {
                        case "Lottatori": on = s.Text == opt.Fighters.ToString(); break;
                        case "Velocità": on = s.Text == opt.Speed + "%"; break;
                        case "Dimensione": on = s.Text == opt.Scale + "%"; break;
                        case "Modalità": on = ValueOf(s.Text, "Modalità") == opt.Mode; break;
                        case "Regole": on = ValueOf(s.Text, "Regole") == opt.Rules; break;
                        case "Sfondo": on = ValueOf(s.Text, "Sfondo") == opt.Bg; break;
                        case "Meteo": on = ValueOf(s.Text, "Meteo") == opt.Weather; break;
                        case "Click": on = ValueOf(s.Text, "Click") == opt.ClickFx; break;
                    }
                    s.Checked = on;
                }
            }
        }

        static string ValueOf(string label, string group)
        {
            if (group == "Modalità")
            {
                if (label == "Tutti contro tutti") return "ffa";
                if (label == "Squadre 2") return "teams";
                if (label == "Squadre 3") return "teams3";
                if (label == "Squadre 4") return "teams4";
            }
            else if (group == "Regole")
            {
                if (label == "Normale") return "normal";
                if (label == "Re") return "king";
                if (label == "Boss") return "boss";
                if (label == "Scala") return "ladder";
                if (label == "Sopravvivenza") return "survival";
                if (label == "Torneo") return "tournament";
            }
            else if (group == "Sfondo")
            {
                if (label == "Semplice") return "plain";
                if (label == "Dojo") return "dojo";
                if (label == "Tetto") return "rooftop";
                if (label == "Comic") return "comic";
                if (label == "Giorno/Notte") return "daynight";
                if (label == "Arena") return "arena";
            }
            else if (group == "Click")
            {
                if (label == "Onda d'urto") return "shock";
                if (label == "Fulmine") return "bolt";
                if (label == "Congelamento") return "freeze";
                if (label == "Nessuno") return "off";
            }
            else if (group == "Meteo")
            {
                if (label == "No") return "off";
                if (label == "Pioggia") return "rain";
                if (label == "Neve") return "snow";
                if (label == "Casuale") return "random";
            }
            return "";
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
                tray = new NotifyIcon();
                tray.Icon = Icon;
                tray.Text = "Stickman Brawl";
                tray.Visible = true;
                var cm = new ContextMenuStrip();
                cm.Items.Add("Mostra", null, delegate { Show(); WindowState = FormWindowState.Normal; Activate(); });
                cm.Items.Add("Esci", null, delegate { Close(); });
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
            using (var p = new Pen(Edge)) e.Graphics.DrawLine(p, 4, e.Item.Height / 2, e.Item.Width - 4, e.Item.Height / 2);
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
