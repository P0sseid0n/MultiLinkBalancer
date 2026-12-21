// Descobre o processo dono de uma conexão TCP pela tabela do Windows (GetExtendedTcpTable).
// Usado pela sessão de navegação (Proxy.BrowserSession) para saber se a conexão veio de um navegador.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;

namespace MultiLink.Platform
{
    static class ConnectionOwner
    {
        const int AF_INET = 2, AF_INET6 = 23, TCP_TABLE_OWNER_PID_CONNECTIONS = 4;
        const int ERROR_INSUFFICIENT_BUFFER = 122;

        [DllImport("iphlpapi.dll", SetLastError = true)]
        static extern int GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int family, int tableClass, int reserved);

        struct Row
        {
            public byte[] LocalAddress, RemoteAddress;
            public int LocalPort, RemotePort, Pid;
        }

        // Programa deste PC conectado ao proxy: a conexão dele sai da porta do cliente para a porta do proxy.
        // 0 se não achar (a conexão já fechou).
        public static int ProxyClient(IPEndPoint client, int proxyPort)
        {
            int found = 0;
            Scan(client.AddressFamily == AddressFamily.InterNetworkV6 ? AF_INET6 : AF_INET, row =>
            {
                if (row.LocalPort != client.Port || row.RemotePort != proxyPort) return false;
                found = row.Pid;
                return true;
            });
            return found;
        }

        // Programa capturado: a conexão dele vai do endereço do adaptador da captura para o destino.
        // Devolve os processos com conexão para esse destino (vários programas podem estar falando com ele).
        public static List<int> Captured(IPAddress captureAddress, IPAddress destination, int port)
        {
            var pids = new List<int>();
            var local = captureAddress.GetAddressBytes();
            var remote = destination.GetAddressBytes();
            if (local.Length != remote.Length) return pids;
            Scan(remote.Length == 16 ? AF_INET6 : AF_INET, row =>
            {
                if (row.RemotePort == port && SameBytes(row.RemoteAddress, remote) && SameBytes(row.LocalAddress, local) && !pids.Contains(row.Pid))
                    pids.Add(row.Pid);
                return false;
            });
            return pids;
        }

        // Percorre a tabela até visit devolver true.
        static void Scan(int family, Func<Row, bool> visit)
        {
            int size = 0;
            GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, TCP_TABLE_OWNER_PID_CONNECTIONS, 0);
            for (int attempt = 0; attempt < 3; attempt++)
            {
                size += 4096; // a tabela pode crescer entre as duas chamadas
                var buffer = Marshal.AllocHGlobal(size);
                try
                {
                    int error = GetExtendedTcpTable(buffer, ref size, false, family, TCP_TABLE_OWNER_PID_CONNECTIONS, 0);
                    if (error == ERROR_INSUFFICIENT_BUFFER) continue;
                    if (error != 0) return;
                    int count = Marshal.ReadInt32(buffer);
                    for (int i = 0; i < count; i++)
                        if (visit(family == AF_INET ? ReadV4(buffer + 4 + i * 24) : ReadV6(buffer + 4 + i * 56))) return;
                    return;
                }
                finally { Marshal.FreeHGlobal(buffer); }
            }
        }

        // MIB_TCPROW_OWNER_PID: state, localAddr, localPort, remoteAddr, remotePort, pid (24 bytes)
        static Row ReadV4(IntPtr row)
        {
            return new Row
            {
                LocalAddress = BitConverter.GetBytes(Marshal.ReadInt32(row, 4)), LocalPort = Port(Marshal.ReadInt32(row, 8)),
                RemoteAddress = BitConverter.GetBytes(Marshal.ReadInt32(row, 12)), RemotePort = Port(Marshal.ReadInt32(row, 16)),
                Pid = Marshal.ReadInt32(row, 20)
            };
        }

        // MIB_TCP6ROW_OWNER_PID: localAddr[16], localScope, localPort, remoteAddr[16], remoteScope, remotePort, state, pid (56 bytes)
        static Row ReadV6(IntPtr row)
        {
            var local = new byte[16];
            var remote = new byte[16];
            Marshal.Copy(row, local, 0, 16);
            Marshal.Copy(row + 24, remote, 0, 16);
            return new Row
            {
                LocalAddress = local, LocalPort = Port(Marshal.ReadInt32(row, 20)),
                RemoteAddress = remote, RemotePort = Port(Marshal.ReadInt32(row, 44)),
                Pid = Marshal.ReadInt32(row, 52)
            };
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
            return true;
        }

        // a porta vem em ordem de rede nos 16 bits baixos
        static int Port(int value) { return ((value & 0xFF) << 8) | ((value >> 8) & 0xFF); }
    }
}
