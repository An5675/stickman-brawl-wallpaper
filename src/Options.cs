using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace StickBrawl
{
    // What the page remembers between runs: window rectangle and the wallpaper settings
    // (the same properties Wallpaper Engine would hand to the page).
    class Options
    {
        public int Fighters = 8;
        public string Mode = "ffa";            // ffa | teams | teams3 | teams4
        public string Rules = "normal";        // normal | king | boss | ladder | survival | tournament
        public int Speed = 100;                // percent, 25..300
        public int Scale = 100;                // percent, 50..200
        public string Bg = "dojo";             // plain | dojo | rooftop | comic | daynight | arena | picture
        public string Picture = "";            // own picture for the picture background (absolute path)
        public int PictureBright = 100;        // picture brightness, 0..100
        public string Weather = "off";         // off | rain | snow | random
        public bool Platforms = true;
        public bool Props = true;
        public bool Moving = true;
        public bool Items = true;
        public bool Super = true;
        public bool Magic = true;
        public bool Ninja = true;
        public bool Hp = true;
        public bool Colorful = true;
        public bool Score = false;
        public bool Sound = true;
        public bool Slowmo = true;
        public bool Replay = false;
        public bool ReduceMotion = true;
        public string ClickFx = "shock";   // shock | bolt | freeze | off
        public string Lang = "en";          // en | it | es | zh | ja | ko (English at first start)
        public bool Signature = false;      // signature styles (the engine deals a main style each)
        public bool Headgear = false;       // head gear: headbands, masks, caps, topknots
        public int Volume = 50;

        // Window rectangle, saved as "left,top,width,height"; empty = use the default.
        public string Bounds = "";

        public static string FilePath
        {
            get
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StickBrawl");
                try { Directory.CreateDirectory(dir); } catch { }
                return Path.Combine(dir, "settings.txt");
            }
        }

        public static Options Load()
        {
            var o = new Options();
            try
            {
                if (!File.Exists(FilePath)) return o;
                string[] lines = File.ReadAllLines(FilePath);
                foreach (string raw in lines)
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim();
                    string v = raw.Substring(eq + 1).Trim();
                    int n;
                    switch (k)
                    {
                        case "fighters": if (int.TryParse(v, out n)) o.Fighters = Clamp(n, 2, 16); break;
                        case "mode": o.Mode = v; break;
                        case "rules": o.Rules = v; break;
                        case "speed": if (int.TryParse(v, out n)) o.Speed = Clamp(n, 25, 300); break;
                        case "scale": if (int.TryParse(v, out n)) o.Scale = Clamp(n, 50, 200); break;
                        case "bg": o.Bg = v; break;
                        case "weather": o.Weather = v; break;
                        case "platforms": o.Platforms = v == "1"; break;
                        case "props": o.Props = v == "1"; break;
                        case "moving": o.Moving = v == "1"; break;
                        case "items": o.Items = v == "1"; break;
                        case "super": o.Super = v == "1"; break;
                        case "magic": o.Magic = v == "1"; break;
                        case "ninja": o.Ninja = v == "1"; break;
                        case "hp": o.Hp = v == "1"; break;
                        case "colorful": o.Colorful = v == "1"; break;
                        case "score": o.Score = v == "1"; break;
                        case "sound": o.Sound = v == "1"; break;
                        case "slowmo": o.Slowmo = v == "1"; break;
                        case "replay": o.Replay = v == "1"; break;
                        case "reducemotion": o.ReduceMotion = v == "1"; break;
                        case "clickblast": if (v == "1") o.ClickFx = "shock"; break;   // vecchie impostazioni
                        case "clickfx": o.ClickFx = v; break;
                        case "lang": o.Lang = v; break;
                        case "signature": o.Signature = v == "1"; break;
                        case "headgear": o.Headgear = v == "1"; break;
                        case "picture": o.Picture = v; break;
                        case "picturebright": int pb; if (int.TryParse(v, out pb)) o.PictureBright = Math.Max(0, Math.Min(100, pb)); break;
                        case "volume": if (int.TryParse(v, out n)) o.Volume = Clamp(n, 0, 100); break;
                        case "bounds": o.Bounds = v; break;
                    }
                }
            }
            catch (Exception ex) { Program.Log("load settings: " + ex.Message); }
            return o;
        }

        public void Save()
        {
            try
            {
                var sb = new System.Text.StringBuilder();
                sb.AppendLine("fighters=" + Fighters);
                sb.AppendLine("mode=" + Mode);
                sb.AppendLine("rules=" + Rules);
                sb.AppendLine("speed=" + Speed);
                sb.AppendLine("scale=" + Scale);
                sb.AppendLine("bg=" + Bg);
                sb.AppendLine("weather=" + Weather);
                sb.AppendLine("platforms=" + (Platforms ? "1" : "0"));
                sb.AppendLine("props=" + (Props ? "1" : "0"));
                sb.AppendLine("moving=" + (Moving ? "1" : "0"));
                sb.AppendLine("items=" + (Items ? "1" : "0"));
                sb.AppendLine("super=" + (Super ? "1" : "0"));
                sb.AppendLine("magic=" + (Magic ? "1" : "0"));
                sb.AppendLine("ninja=" + (Ninja ? "1" : "0"));
                sb.AppendLine("hp=" + (Hp ? "1" : "0"));
                sb.AppendLine("colorful=" + (Colorful ? "1" : "0"));
                sb.AppendLine("score=" + (Score ? "1" : "0"));
                sb.AppendLine("sound=" + (Sound ? "1" : "0"));
                sb.AppendLine("slowmo=" + (Slowmo ? "1" : "0"));
                sb.AppendLine("replay=" + (Replay ? "1" : "0"));
                sb.AppendLine("reducemotion=" + (ReduceMotion ? "1" : "0"));
                sb.AppendLine("clickfx=" + ClickFx);
                sb.AppendLine("lang=" + Lang);
                sb.AppendLine("signature=" + (Signature ? "1" : "0"));
                sb.AppendLine("headgear=" + (Headgear ? "1" : "0"));
                sb.AppendLine("picture=" + Picture);
                sb.AppendLine("picturebright=" + PictureBright);
                sb.AppendLine("volume=" + Volume);
                sb.AppendLine("bounds=" + Bounds);
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch (Exception ex) { Program.Log("save settings: " + ex.Message); }
        }

        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : (v > hi ? hi : v); }
    }
}
