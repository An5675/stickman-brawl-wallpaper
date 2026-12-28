using System;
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

        static string B(string key, bool v)
        {
            return key + ":{value:" + (v ? "true" : "false") + "},";
        }

        string BuildJs()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append("(function(){try{var L=window.wallpaperPropertyListener;");
            sb.Append("if(!L||!L.applyUserProperties)return 'no-api';");
            sb.Append("L.applyUserProperties({");
            sb.Append("fightercount:{value:" + opt.Fighters + "},");
            sb.Append("gamemode:{value:'" + opt.Mode + "'},");
            sb.Append("roundrules:{value:'" + opt.Rules + "'},");
            sb.Append("gamespeed:{value:" + opt.Speed + "},");
            sb.Append("figurescale:{value:" + opt.Scale + "},");
            sb.Append("backgroundtheme:{value:'" + opt.Bg + "'},");
            sb.Append("weather:{value:'" + opt.Weather + "'},");
            sb.Append(B("platforms", opt.Platforms));
            sb.Append(B("props", opt.Props));
            sb.Append(B("movingplatforms", opt.Moving));
            sb.Append(B("items", opt.Items));
            sb.Append(B("stylesuper", opt.Super));
            sb.Append(B("stylemagic", opt.Magic));
            sb.Append(B("styleninjutsu", opt.Ninja));
            sb.Append(B("showhealth", opt.Hp));
            sb.Append(B("colorful", opt.Colorful));
            sb.Append(B("showscore", opt.Score));
            sb.Append(B("soundeffects", opt.Sound));
            sb.Append(B("slowmofinish", opt.Slowmo));
            sb.Append(B("knockoutreplay", opt.Replay));
            sb.Append(B("reducemotion", opt.ReduceMotion));
            sb.Append(B("clickblast", opt.ClickBlast));
            sb.Append("soundvolume:{value:" + opt.Volume + "}");
            sb.Append("});return 'ok';}catch(e){return 'err '+e;}})()");
            return sb.ToString();
        }

        void ApplyOptions()
        {
            if (!pageReady || view == null || view.CoreWebView2 == null) return;
            try
            {
                view.CoreWebView2.ExecuteScriptAsync(BuildJs());
            }
            catch (Exception ex) { Program.Log("apply: " + ex.Message); }
        }

        // ---------------------------------------------------------------- menu

        MenuStrip BuildMenu()
        {
            var m = new MenuStrip();
            m.BackColor = Color.FromArgb(24, 28, 36);
            m.ForeColor = Color.White;
            m.Renderer = new ToolStripProfessionalRenderer(new DarkColors());
            ToolStripManager.Renderer = new ToolStripProfessionalRenderer(new DarkColors());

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
            extra.DropDownItems.Add(Toggle("Clic = esplosione", delegate { return opt.ClickBlast; }, delegate (bool v) { opt.ClickBlast = v; }));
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
