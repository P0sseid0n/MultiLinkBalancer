// Sessão de navegação: identifica o navegador que abriu a conexão, para o Balancer mandar tudo o que ele abre
// por um link só enquanto a sessão durar (ver Balancer.Pick). Um site abre conexões para vários domínios (a página,
// o login, o captcha, o antifraude) e alguns comparam o IP de cada uma: IPs diferentes parecem VPN ou proxy.
// A chave é o nome do navegador: o mesmo navegador, pelo proxy do Windows ou pela captura, divide a sessão.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using MultiLink.Platform;

namespace MultiLink.Proxy
{
    static class BrowserSession
    {
        // nome do processo (sem .exe) dos navegadores; WebView2 (msedgewebview2) fica de fora: é de outros apps
        static readonly HashSet<string> Browsers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "firefox", "brave", "opera", "opera_gx", "vivaldi", "arc", "zen", "librewolf",
            "waterfox", "floorp", "thorium", "chromium", "comet", "iexplore"
        };

        static readonly TimeSpan NameTtl = TimeSpan.FromMinutes(1);
        static readonly object sync = new object();
        static readonly Dictionary<int, CachedName> names = new Dictionary<int, CachedName>();
        static readonly IPAddress CaptureAddress = IPAddress.Parse(TrafficCapture.TunAddress);

        struct CachedName { public string Name; public DateTime Expires; }

        // Programa configurado para usar o proxy (proxy do Windows ou o próprio navegador). null se não é navegador.
        public static string ForProxyClient(Socket clientSocket)
        {
            try
            {
                var client = (IPEndPoint)clientSocket.RemoteEndPoint;
                var proxy = (IPEndPoint)clientSocket.LocalEndPoint;
                return KeyFor(ConnectionOwner.ProxyClient(client, proxy.Port));
            }
            catch { return null; }
        }

        // Conexão da captura: o tun2socks só passa o destino; o processo vem da conexão do programa para esse destino.
        // Se mais de um programa fala com o destino e só parte deles é navegador, fica sem sessão.
        public static string ForCapture(string host, int port)
        {
            IPAddress destination;
            if (!IPAddress.TryParse(host, out destination) || destination.AddressFamily != AddressFamily.InterNetwork) return null;
            try
            {
                string key = null;
                foreach (var pid in ConnectionOwner.Captured(CaptureAddress, destination, port))
                {
                    var candidate = KeyFor(pid);
                    if (candidate == null || (key != null && key != candidate)) return null;
                    key = candidate;
                }
                return key;
            }
            catch { return null; }
        }

        static string KeyFor(int pid)
        {
            if (pid <= 0) return null;
            var name = ProcessName(pid);
            return name != null && Browsers.Contains(name) ? "navegador:" + name.ToLowerInvariant() : null;
        }

        static string ProcessName(int pid)
        {
            var now = DateTime.UtcNow;
            lock (sync)
            {
                CachedName cached;
                if (names.TryGetValue(pid, out cached) && cached.Expires > now) return cached.Name;
            }
            string name = null;
            try { using (var process = Process.GetProcessById(pid)) name = process.ProcessName; }
            catch { } // o processo já saiu
            lock (sync)
            {
                if (names.Count > 500) names.Clear();
                names[pid] = new CachedName { Name = name, Expires = now + NameTtl };
            }
            return name;
        }
    }
}
