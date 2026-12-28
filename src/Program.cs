using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace StickBrawl
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            Log("avvio build=" + BuildStamp.Value + " exe=" + Application.ExecutablePath);

            bool created;
            using (var mutex = new Mutex(true, "Local\\StickBrawl.9f21", out created))
            {
                if (!created) return;                 // one page window only
                try
                {
                    Application.Run(new Shell());
                }
                catch (Exception ex)
                {
                    Log(ex.ToString());
                    MessageBox.Show("Errore: " + ex.Message, "Stickman Brawl", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        public static void Log(string s)
        {
            try
            {
                File.AppendAllText(Path.Combine(Path.GetTempPath(), "stickbrawl.log"),
                    DateTime.Now.ToString("HH:mm:ss.fff") + " " + s + "\r\n");
            }
            catch { }
        }
    }
}
