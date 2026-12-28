using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace StickBrawl
{
    // Minimal static HTTP server on 127.0.0.1, used only when WebView2 is not available: the
    // page is then opened by Microsoft Edge in "app" mode (a chromeless window). A plain
    // TcpListener is used because HttpListener needs an administrator URL reservation.
    class WebServer
    {
        readonly string root;
        TcpListener listener;
        Thread thread;
        public int Port;

        public WebServer(string rootDir)
        {
            root = Path.GetFullPath(rootDir);
        }

        public bool Start()
        {
            for (int attempt = 0; attempt < 12; attempt++)
            {
                try
                {
                    int port = 53120 + attempt;
                    listener = new TcpListener(IPAddress.Loopback, port);
                    listener.Start();
                    Port = port;
                    thread = new Thread(Loop);
                    thread.IsBackground = true;
                    thread.Start();
                    return true;
                }
                catch (SocketException) { }
            }
            return false;
        }

        public void Stop()
        {
            try { if (listener != null) listener.Stop(); } catch { }
        }

        void Loop()
        {
            while (true)
            {
                TcpClient c;
                try { c = listener.AcceptTcpClient(); }
                catch { return; }
                try { Handle(c); }
                catch (Exception ex) { Program.Log("server: " + ex.Message); }
                finally { try { c.Close(); } catch { } }
            }
        }

        static readonly string[] Mime = { ".html", ".js", ".css", ".json", ".png", ".jpg", ".svg", ".ico", ".txt", ".mp3", ".wav" };
        static readonly string[] Type = { "text/html; charset=utf-8", "application/javascript; charset=utf-8", "text/css; charset=utf-8",
            "application/json; charset=utf-8", "image/png", "image/jpeg", "image/svg+xml", "image/x-icon", "text/plain; charset=utf-8",
            "audio/mpeg", "audio/wav" };

        static string ContentType(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            for (int i = 0; i < Mime.Length; i++) if (Mime[i] == ext) return Type[i];
            return "application/octet-stream";
        }

        void Handle(TcpClient client)
        {
            client.ReceiveTimeout = 3000;
            client.SendTimeout = 5000;
            using (var stream = client.GetStream())
            {
                var buf = new byte[4096];
                int n = stream.Read(buf, 0, buf.Length);
                if (n <= 0) return;
                string req = Encoding.ASCII.GetString(buf, 0, n);
                int sp = req.IndexOf(' ');
                if (sp < 0) return;
                int sp2 = req.IndexOf(' ', sp + 1);
                if (sp2 < 0) return;
                string rawPath = req.Substring(sp + 1, sp2 - sp - 1);
                int qm = rawPath.IndexOf('?');
                if (qm >= 0) rawPath = rawPath.Substring(0, qm);
                rawPath = Uri.UnescapeDataString(rawPath);
                if (rawPath == "/" || rawPath.Length == 0) rawPath = "/index.html";
                string rel = rawPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                string full = Path.GetFullPath(Path.Combine(root, rel));
                byte[] body;
                string head;
                if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(full))
                {
                    body = Encoding.UTF8.GetBytes("not found");
                    head = "HTTP/1.1 404 Not Found\r\nContent-Type: text/plain\r\nContent-Length: " + body.Length + "\r\nConnection: close\r\n\r\n";
                }
                else
                {
                    body = File.ReadAllBytes(full);
                    head = "HTTP/1.1 200 OK\r\nContent-Type: " + ContentType(full) + "\r\nContent-Length: " + body.Length +
                           "\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n";
                }
                byte[] h = Encoding.ASCII.GetBytes(head);
                stream.Write(h, 0, h.Length);
                stream.Write(body, 0, body.Length);
                stream.Flush();
            }
        }
    }
}
