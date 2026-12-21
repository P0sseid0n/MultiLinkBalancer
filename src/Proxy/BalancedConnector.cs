// Abre a conexão com o destino pelo link que o Balancer escolher. Se o link falhar, tenta outro. Destinos do próprio PC
// ou de outro adaptador vão direto (DirectDestination).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using MultiLink.Common;
using MultiLink.Links;

namespace MultiLink.Proxy
{
    class OutboundConnection
    {
        public Socket Socket;
        public Link Link; // null na conexão direta (DirectDestination)
    }

    class BalancedConnector
    {
        const int MaxAttempts = 3;
        const int AddressesPerAttempt = 2;
        const int ConnectTimeoutMs = 8000;
        const int LocalConnectTimeoutMs = 3000; // aparelho da rede local responde rápido ou não está lá
        const int DnsRetryDelayMs = 1000;
        const int StaggerMs = 300; // espera pelo primeiro endereço antes de tentar o próximo em paralelo
        const int KeepAliveIdleMs = 30000, KeepAliveIntervalMs = 3000; // conexão morta detectada em ~1 min

        readonly Balancer balancer;
        readonly ActivityLog log;
        int warnedNoIpv6; // o aviso de "sem IPv6" sai uma vez só
        int warnedIpv6Refused;

        readonly LanClientGuard lanGuard;

        public BalancedConnector(Balancer balancer, ActivityLog log, LanClientGuard lanGuard) { this.balancer = balancer; this.log = log; this.lanGuard = lanGuard; }

        // Devolve null se nenhum link conseguiu conectar (o motivo vai para o registro de eventos).
        // lanClient: o aparelho da rede que fez o pedido; null se foi um programa deste PC (ver LanClientGuard).
        // session: sessão de navegação (BrowserSession), ou null.
        public async Task<OutboundConnection> Connect(string host, int port, IPAddress lanClient, string session = null)
        {
            IPAddress[] resolved = DirectDestination.ForName(host);
            try
            {
                IPAddress literal;
                if (resolved == null) resolved = IPAddress.TryParse(host, out literal) ? new[] { DirectDestination.Literal(literal) } : await Resolve(host);
            }
            catch (Exception ex)
            {
                // o nome não existe ou não tem endereço: problema do destino, não dos links (o programa recebe o erro igual)
                if (!IsMissingName(ex)) log.Add("DNS falhou para " + host + ": " + ex.Message);
                return null;
            }

            if (resolved.All(DirectDestination.IsUnspecified)) return null;
            var links = balancer.Snapshot();
            var direct = DirectDestination.Find(resolved, links);
            if (direct != null && lanClient != null) { lanGuard.Refused(lanClient, host, port, "TCP"); return null; }
            if (direct != null) return await ConnectDirect(host, port, direct);

            // IPv4 é o padrão; IPv6 só para destinos sem IPv4, e apenas em links cujo IPv6 passou no teste
            var targets = resolved.Where(address => address.AddressFamily == AddressFamily.InterNetwork).Take(AddressesPerAttempt).ToArray();
            bool useIpv6 = targets.Length == 0;
            if (useIpv6) targets = resolved.Where(address => address.AddressFamily == AddressFamily.InterNetworkV6).Take(AddressesPerAttempt).ToArray();
            if (targets.Length == 0) { log.Add("Nenhum endereço para " + host); return null; }
            if (useIpv6 && !Ipv6Allowed(host)) return null;

            // destino na rede local de um link (modem, aparelho da casa): só ele alcança, nada de balancear
            var local = useIpv6 ? null : links.FirstOrDefault(link => link.Present && link.OnLocalNetwork(targets[0]));
            var pinned = local ?? (useIpv6 ? null : DirectDestination.RouteLink(targets[0], links));
            int maxAttempts = pinned != null ? 1 : MaxAttempts;

            var tried = new List<Link>();
            if (useIpv6) tried.AddRange(balancer.Snapshot().Where(link => !link.Ipv6.Works));
            for (int attempt = 0; attempt < maxAttempts; attempt++)
            {
                var link = pinned ?? balancer.Pick(host, tried, session);
                if (link == null)
                {
                    if (useIpv6 && attempt == 0 && Interlocked.Exchange(ref warnedNoIpv6, 1) == 0)
                        log.Add("Nenhum link com IPv6 funcionando: destinos só IPv6 (ex.: " + host + ") ficam sem conexão.");
                    break;
                }
                tried.Add(link);
                string error;
                try
                {
                    var socket = await ConnectStaggered(link, targets, port, useIpv6, local != null ? LocalConnectTimeoutMs : ConnectTimeoutMs);
                    Interlocked.Increment(ref link.Traffic.TotalConnections);
                    if (session != null && pinned == null) balancer.RememberSessionAddress(session, RemoteAddress(socket));
                    if (useIpv6) link.Ipv6.ConnectSucceeded();
                    return new OutboundConnection { Socket = socket, Link = link };
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    // sem resposta em vários destinos IPv6: testa o IPv6 do link já (ver LinkIpv6.ConnectTimedOut)
                    if (useIpv6 && ex is TimeoutException) link.Ipv6.ConnectTimedOut(host, DateTime.UtcNow);
                }
                if (local != null) break; // aparelho da rede local desligado: não é falha do link
                // "tentando outro link" só se sobra algum (no IPv6, só os links com IPv6 funcionando contam)
                bool retrying = attempt < maxAttempts - 1 && balancer.HasCandidate(tried);
                log.Add(string.Format("[{0}] falha ao conectar {1}:{2} ({3}){4}", link.Name, host, port, error, retrying ? " - tentando outro link" : ""));
                if (!retrying) break;
            }
            return null;
        }

        // Destino do próprio PC ou de outro adaptador (DirectDestination): sem link, pela rota do Windows.
        async Task<OutboundConnection> ConnectDirect(string host, int port, IPAddress[] targets)
        {
            try { return new OutboundConnection { Socket = await ConnectStaggered(null, targets, port, false, LocalConnectTimeoutMs) }; }
            catch (Exception ex)
            {
                log.Add(string.Format("Falha ao conectar {0}:{1} direto, sem passar por um link ({2})", host, port, ex.Message));
                return null;
            }
        }

        // Recusada na hora: o programa configurado para usar o proxy recebe "host inalcançável" e tenta o IPv4. Os
        // capturados já são recusados antes, no firewall (Platform.Ipv6Block): aqui a conexão deles já estaria aberta. Avisa ao começar a recusar e de novo
        // só depois de o IPv6 voltar a ser aceito, para não repetir a cada conexão.
        bool Ipv6Allowed(string host)
        {
            if (balancer.Ipv6Allowed()) { Interlocked.Exchange(ref warnedIpv6Refused, 0); return true; }
            if (Interlocked.Exchange(ref warnedIpv6Refused, 1) == 0)
                log.Add(balancer.Ipv6 == Ipv6Mode.Never
                    ? "IPv6 desligado em Ajustes: conexões IPv6 (ex.: " + host + ") são recusadas e os programas usam o IPv4."
                    : "Nem todo link tem IPv6 funcionando: conexões IPv6 (ex.: " + host + ") são recusadas para os programas usarem o IPv4, que sai por todos os links. Destinos só IPv6 ficam sem conexão (mude em Ajustes > IPv6).");
            return false;
        }

        // Endereços do destino em sequência escalonada (como o Happy Eyeballs, RFC 8305): se um não responde em
        // StaggerMs, o próximo começa junto, sem esperar o tempo esgotar. Vale o que conectar primeiro; os outros são fechados.
        static async Task<Socket> ConnectStaggered(Link link, IPAddress[] targets, int port, bool useIpv6, int timeoutMs)
        {
            var pending = new List<Task<Socket>>();
            Exception lastError = null;
            int next = 0;
            while (true)
            {
                if (next < targets.Length) pending.Add(ConnectOne(link, targets[next++], port, useIpv6, timeoutMs));
                if (pending.Count == 0) throw lastError;
                var waitFor = new List<Task>(pending);
                if (next < targets.Length) waitFor.Add(Task.Delay(StaggerMs));
                var attempt = await Task.WhenAny(waitFor) as Task<Socket>;
                if (attempt == null) continue; // ainda sem resposta: o próximo endereço entra na disputa
                pending.Remove(attempt);
                if (attempt.Status == TaskStatus.RanToCompletion)
                {
                    foreach (var loser in pending) CloseWhenDone(loser);
                    return attempt.Result;
                }
                lastError = attempt.Exception.InnerException;
            }
        }

        static async Task<Socket> ConnectOne(Link link, IPAddress target, int port, bool useIpv6, int timeoutMs)
        {
            var socket = new Socket(target.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
            try
            {
                if (link != null) // sem link: conexão direta, o Windows escolhe a saída
                {
                    socket.BindForConnect(useIpv6 ? link.AddressV6 : link.Address);
                    if (useIpv6) socket.UseInterfaceV6(link.InterfaceIndexV6);
                    else socket.UseInterfaceV4(link.InterfaceIndex);
                }
                socket.NoDelay = true;
                socket.EnableKeepAlive(KeepAliveIdleMs, KeepAliveIntervalMs);
                await socket.ConnectWithTimeout(new IPEndPoint(target, port), timeoutMs);
                return socket;
            }
            catch { socket.CloseQuietly(); throw; }
        }

        // Tentativa que perdeu a disputa: se ainda conectar, fecha.
        static void CloseWhenDone(Task<Socket> attempt)
        {
            attempt.ContinueWith(task => { if (task.Status == TaskStatus.RanToCompletion) task.Result.CloseQuietly(); else { var ignored = task.Exception; } });
        }

        static IPAddress RemoteAddress(Socket socket)
        {
            try { return ((IPEndPoint)socket.RemoteEndPoint).Address; }
            catch { return null; }
        }

        // Logo que a captura liga, o DNS do Windows passa a sair pelo adaptador virtual e as primeiras
        // consultas podem falhar ("no data of the requested type"). Uma segunda tentativa resolve.
        static bool IsMissingName(Exception ex)
        {
            var socketError = ex as SocketException;
            return socketError != null && (socketError.SocketErrorCode == SocketError.HostNotFound || socketError.SocketErrorCode == SocketError.NoData);
        }

        static async Task<IPAddress[]> Resolve(string host)
        {
            try { return await ProxyDns.Resolve(host); }
            catch (SocketException ex) { if (ex.SocketErrorCode == SocketError.HostNotFound) throw; }
            await Task.Delay(DnsRetryDelayMs);
            return await ProxyDns.Resolve(host);
        }
    }
}
