// Proxy local SOCKS4/SOCKS5/HTTP numa única porta. O primeiro byte de cada conexão identifica o
// protocolo; depois do pedido, o destino é aberto pelo link que o Balancer escolher e os bytes
// são copiados nos dois sentidos.
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using MultiLink.Common;
using MultiLink.Links;

namespace MultiLink.Proxy
{
    public class ProxyServer
    {
        const int Backlog = 1024;
        const int HalfCloseGraceMs = 30000; // depois que um lado fecha, espera o outro terminar por até 30 s
        // prazo para o pedido (SOCKS ou cabeçalho HTTP) chegar inteiro: sem ele, uma conexão que manda 1 byte e para
        // ficava aberta para sempre, segurando 64 KiB
        const int HandshakeTimeoutMs = 15000;

        readonly Balancer balancer;
        readonly BalancedConnector connector;
        readonly UdpPorts udpPorts;
        readonly UdpBurstLog udpBursts;
        readonly UdpOversizeLog udpOversize;
        readonly LocalCaptureLog localCapture;
        readonly LanClientGuard lanGuard;
        readonly ClientLimits limits;
        readonly ConcurrentDictionary<Socket, byte> openSockets = new ConcurrentDictionary<Socket, byte>();
        TcpListener listener;
        CancellationTokenSource stopping;

        public ProxyServer(Balancer balancer, ActivityLog log)
        {
            this.balancer = balancer;
            lanGuard = new LanClientGuard(log);
            limits = new ClientLimits(log);
            connector = new BalancedConnector(balancer, log, lanGuard);
            udpBursts = new UdpBurstLog(log);
            udpOversize = new UdpOversizeLog(log);
            udpPorts = new UdpPorts(udpOversize);
            localCapture = new LocalCaptureLog(balancer, log);
        }

        public bool Running { get { return listener != null; } }

        public void Start(int port, bool allowLan)
        {
            var started = new TcpListener(allowLan ? IPAddress.Any : IPAddress.Loopback, port);
            // exclusiva: sem isso outro programa (até de outro usuário) conseguia abrir a mesma porta em 127.0.0.1, mais
            // específico que o 0.0.0.0 do modo rede, e receber o tráfego da captura e do proxy do Windows
            started.ExclusiveAddressUse = true;
            started.Server.DisableInheritance();
            started.Start(Backlog);
            listener = started;
            stopping = new CancellationTokenSource();
            var token = stopping.Token;
            Task.Run(() => AcceptLoop(started, token));
        }

        public void Stop()
        {
            if (listener == null) return;
            stopping.Cancel();
            try { listener.Stop(); } catch { }
            listener = null;
            foreach (var socket in openSockets.Keys.ToList()) Close(socket);
        }

        async Task AcceptLoop(TcpListener acceptor, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await acceptor.AcceptTcpClientAsync(); }
                catch { if (token.IsCancellationRequested) break; continue; }
                IPAddress address;
                try { address = ((IPEndPoint)client.Client.RemoteEndPoint).Address; }
                catch { client.Client.CloseQuietly(); continue; } // fechou antes de ser atendida
                bool lanClient = !LanClientGuard.IsThisPc(address);
                if (!limits.Admit(address, lanClient)) { client.Client.CloseQuietly(); continue; }
                var ignored = HandleClient(client.Client, address, lanClient);
            }
        }

        async Task HandleClient(Socket clientSocket, IPAddress clientAddress, bool lanClient)
        {
            Socket remoteSocket = null;
            openSockets[clientSocket] = 0;
            try
            {
                clientSocket.NoDelay = true;
                var client = new NetworkStream(clientSocket, false);
                var reading = ReadRequest(client);
                if (await Task.WhenAny(reading, Task.Delay(HandshakeTimeoutMs)) != reading)
                {
                    reading.ContinueWith(task => { var ignoredError = task.Exception; }); // termina quando o socket fechar
                    return;
                }
                var request = await reading;
                if (request == null) return;
                if (request.IsUdpAssociate && lanClient)
                {
                    if (!limits.AdmitUdp(clientAddress)) { await request.ReplyFailure(); return; }
                    try { await new UdpAssociation(balancer, udpPorts, udpBursts, udpOversize, request.FromCapture ? localCapture : null, lanGuard, client, clientSocket).Run(); }
                    finally { limits.ReleaseUdp(clientAddress); }
                    return;
                }
                if (request.IsUdpAssociate) { await new UdpAssociation(balancer, udpPorts, udpBursts, udpOversize, request.FromCapture ? localCapture : null, lanGuard, client, clientSocket).Run(); return; }

                if (request.FromCapture && localCapture.RefuseTcp(request.Host, request.Port)) { await request.ReplyFailure(); return; }
                string session = lanClient ? null : SessionOf(request, clientSocket);
                var outbound = await connector.Connect(request.Host, request.Port, lanClient ? clientAddress : null, session);
                if (outbound == null) { await request.ReplyFailure(); return; }
                remoteSocket = outbound.Socket;
                openSockets[remoteSocket] = 0;
                await Relay(client, clientSocket, request, outbound);
            }
            catch { }
            finally
            {
                Close(remoteSocket);
                Close(clientSocket);
                limits.Release(clientAddress, lanClient);
            }
        }

        // Sessão de navegação (BrowserSession): de qual navegador deste PC veio a conexão. Na captura, se o processo não
        // aparece, vale a sessão que conectou ao mesmo endereço há pouco.
        string SessionOf(ProxyRequest request, Socket clientSocket)
        {
            if (!balancer.BrowserSessions) return null;
            if (!request.FromCapture) return BrowserSession.ForProxyClient(clientSocket);
            IPAddress destination;
            return BrowserSession.ForCapture(request.Host, request.Port)
                ?? (IPAddress.TryParse(request.Host, out destination) ? balancer.SessionOf(destination) : null);
        }

        static async Task<ProxyRequest> ReadRequest(NetworkStream client)
        {
            var first = new byte[1];
            if (!await client.ReadExactAsync(first, 1)) return null;
            if (first[0] == 5) return await Socks5Handshake.Read(client);
            if (first[0] == 4) return await Socks4Handshake.Read(client);
            return await HttpProxyHandshake.Read(client, first[0]);
        }

        static async Task Relay(NetworkStream client, Socket clientSocket, ProxyRequest request, OutboundConnection outbound)
        {
            var traffic = outbound.Link != null ? outbound.Link.Traffic : new LinkTraffic(); // a conexão direta não conta para nenhum link
            var remote = new NetworkStream(outbound.Socket, false);
            await request.ReplySuccess();
            if (request.InitialData != null && request.InitialData.Length > 0)
            {
                await remote.WriteAllAsync(request.InitialData);
                Interlocked.Add(ref traffic.BytesUp, request.InitialData.Length);
            }

            Interlocked.Increment(ref traffic.ActiveConnections);
            try
            {
                var upload = Copy(client, remote, outbound.Socket, bytes => Interlocked.Add(ref traffic.BytesUp, bytes));
                var download = Copy(remote, client, clientSocket, bytes => Interlocked.Add(ref traffic.BytesDown, bytes));
                await Task.WhenAny(upload, download);
                await Task.WhenAny(Task.WhenAll(upload, download), Task.Delay(HalfCloseGraceMs));
            }
            finally { Interlocked.Decrement(ref traffic.ActiveConnections); }
        }

        // Copia até a origem fechar e então fecha o envio do destino (meio-fechamento do TCP).
        static async Task Copy(Stream source, Stream destination, Socket destinationSocket, Action<int> countBytes)
        {
            var buffer = BufferPool.Stream.Rent();
            try
            {
                int read;
                while ((read = await source.ReadAsync(buffer, 0, buffer.Length)) > 0)
                {
                    await destination.WriteAsync(buffer, 0, read);
                    countBytes(read);
                }
            }
            catch { }
            BufferPool.Stream.Return(buffer);
            try { destinationSocket.Shutdown(SocketShutdown.Send); } catch { }
        }

        void Close(Socket socket)
        {
            if (socket == null) return;
            byte ignored;
            openSockets.TryRemove(socket, out ignored);
            socket.CloseQuietly();
        }
    }
}
