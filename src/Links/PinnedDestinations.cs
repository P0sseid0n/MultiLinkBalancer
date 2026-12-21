// Destinos que sempre saem juntos pelo mesmo link, com o balanceamento ligado para o resto.
// Serviços que abrem várias conexões para hosts diferentes e conferem o IP de origem (iCloud: login num host,
// envio em partes noutros) travam quando cada conexão sai por um link: o envio fica parado sem erro.
// Cada linha: um domínio (vale para ele e os subdomínios), um IP ou uma faixa no formato 17.0.0.0/8.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;

namespace MultiLink.Links
{
    public class PinnedDestinations
    {
        // a lista padrão (Apple) está em Storage.AppSettings.DefaultPinnedDestinations

        readonly string[] domains;
        readonly Range[] ranges;

        struct Range { public byte[] Network; public int Bits; }

        PinnedDestinations(string[] domains, Range[] ranges)
        {
            this.domains = domains;
            this.ranges = ranges;
        }

        public static readonly PinnedDestinations None = new PinnedDestinations(new string[0], new Range[0]);

        public int Count { get { return domains.Length + ranges.Length; } }

        // Linhas inválidas vão para invalid (o chamador decide se recusa).
        public static PinnedDestinations Parse(IEnumerable<string> entries, out List<string> invalid)
        {
            invalid = new List<string>();
            var domainList = new List<string>();
            var rangeList = new List<Range>();
            foreach (var raw in entries)
            {
                var entry = (raw ?? "").Trim().TrimStart('*').TrimStart('.').TrimEnd('.').ToLowerInvariant();
                if (entry.Length == 0) continue;
                Range range;
                if (TryParseRange(entry, out range)) rangeList.Add(range);
                else if (IsDomain(entry)) { if (!domainList.Contains(entry)) domainList.Add(entry); }
                else invalid.Add(raw.Trim());
            }
            return new PinnedDestinations(domainList.ToArray(), rangeList.ToArray());
        }

        public static string[] Split(string text)
        {
            return (text ?? "").Split(new[] { '\n', '\r', ',', ';', ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        }

        // host: nome ou IP literal (a captura e o UDP só têm o IP).
        public bool Matches(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            IPAddress address;
            if (IPAddress.TryParse(host, out address))
            {
                if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
                var bytes = address.GetAddressBytes();
                return ranges.Any(range => InRange(bytes, range));
            }
            var name = host.TrimEnd('.').ToLowerInvariant();
            return domains.Any(domain => name == domain || name.EndsWith("." + domain, StringComparison.Ordinal));
        }

        static bool IsDomain(string entry)
        {
            if (entry.Length > 253 || !entry.Contains('.')) return false;
            return entry.Split('.').All(label => label.Length > 0 && label.Length <= 63 &&
                label.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-'));
        }

        static bool TryParseRange(string entry, out Range range)
        {
            range = new Range();
            int slash = entry.IndexOf('/');
            string addressText = slash < 0 ? entry : entry.Substring(0, slash);
            IPAddress address;
            if (!IPAddress.TryParse(addressText, out address)) return false;
            if (address.AddressFamily != AddressFamily.InterNetwork && address.AddressFamily != AddressFamily.InterNetworkV6) return false;
            var bytes = address.GetAddressBytes();
            int bits = bytes.Length * 8;
            if (slash >= 0 && (!int.TryParse(entry.Substring(slash + 1), out bits) || bits < 0 || bits > bytes.Length * 8)) return false;
            range.Network = bytes;
            range.Bits = bits;
            return true;
        }

        static bool InRange(byte[] address, Range range)
        {
            if (address.Length != range.Network.Length) return false;
            int full = range.Bits / 8, rest = range.Bits % 8;
            for (int i = 0; i < full; i++) if (address[i] != range.Network[i]) return false;
            if (rest == 0) return true;
            int mask = 0xFF << (8 - rest) & 0xFF;
            return (address[full] & mask) == (range.Network[full] & mask);
        }
    }
}
