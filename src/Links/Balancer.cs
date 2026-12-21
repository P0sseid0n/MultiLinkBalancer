// Escolhe por qual link sai cada nova conexão, conforme o modo de distribuição.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;

namespace MultiLink.Links
{
    public enum BalanceMode { WeightedRoundRobin = 0, LeastConnections = 1, Failover = 2, LowestLatency = 3 }

    // O que fazer com conexões IPv6. O IPv6 só sai pelos links que têm IPv6 funcionando; se só parte deles tem,
    // programas que preferem IPv6 (navegadores, apps capturados) mandariam tudo por esses links.
    // Automático: recusa o IPv6 nesse caso, e o programa cai na hora para o IPv4, que usa todos os links.
    public enum Ipv6Mode { Auto = 0, Always = 1, Never = 2 }

    public class Balancer
    {
        static readonly TimeSpan AffinityTtl = TimeSpan.FromMinutes(10);
        const int AffinityCleanupThreshold = 20000;

        readonly object sync = new object();
        readonly List<Link> links = new List<Link>();
        readonly Dictionary<string, AffinityEntry> affinity = new Dictionary<string, AffinityEntry>(StringComparer.OrdinalIgnoreCase);
        Link lowestLatencyChoice;

        public BalanceMode Mode = BalanceMode.WeightedRoundRobin;
        public bool Affinity;              // mantém cada site no mesmo link
        public PinnedDestinations Pinned = PinnedDestinations.None; // destinos que saem todos juntos por um link, mesmo sem a afinidade
        const string PinnedKey = "\u0001destinos fixos"; // não colide com nenhum nome de host
        public bool QualityAware = true;   // perda de pacotes reduz o peso; perda e jitter pesam no modo "menor latência"
        public bool UseAutoWeights = true; // peso pela vazão observada (AutoWeights) em vez do peso manual
        public Ipv6Mode Ipv6 = Ipv6Mode.Auto;

        struct AffinityEntry { public Link Link; public DateTime Expires; }

        // sessão de navegação (Proxy.BrowserSession): um link por navegador enquanto ele está abrindo conexões
        public bool BrowserSessions = true;
        static readonly TimeSpan SessionIdle = TimeSpan.FromMinutes(2);
        static readonly TimeSpan SessionMax = TimeSpan.FromMinutes(10);
        static readonly TimeSpan SessionQuiet = TimeSpan.FromSeconds(15);
        readonly Dictionary<string, SessionEntry> sessions = new Dictionary<string, SessionEntry>();
        readonly Dictionary<IPAddress, SessionAddress> sessionAddresses = new Dictionary<IPAddress, SessionAddress>();
        class SessionEntry { public Link Link; public DateTime Started, LastUse; }
        struct SessionAddress { public string Session; public DateTime Expires; }

        public List<Link> Snapshot()
        {
            lock (sync) return links.ToList();
        }

        public void Mutate(Action<List<Link>> change)
        {
            lock (sync) change(links);
        }

        // host: destino da conexão (para a afinidade). exclude: links que já falharam ou não servem.
        // session: sessão de navegação (Proxy.BrowserSession), ou null se a conexão não veio de um navegador.
        public Link Pick(string host, ICollection<Link> exclude, string session = null)
        {
            lock (sync)
            {
                var candidates = Candidates(exclude);
                if (candidates.Count == 0) return null;
                var now = DateTime.UtcNow;
                bool singleLinkMode = Mode == BalanceMode.Failover || Mode == BalanceMode.LowestLatency;

                // todos os destinos fixos dividem uma chave: login e envio do iCloud, em hosts diferentes, saem pelo mesmo IP
                bool pinned = Pinned.Matches(host);
                string affinityKey = pinned ? PinnedKey : Affinity ? AffinityKey(host) : null;

                // sessão de navegação: tudo o que o navegador abre sai pelo link da sessão (os destinos fixos têm o link deles).
                // Nos modos de um link só, isso já acontece naturalmente.
                string sessionKey = session != null && BrowserSessions && !pinned && !singleLinkMode ? session : null;
                if (sessionKey != null && exclude.Count == 0)
                {
                    var current = LiveSession(sessionKey, now);
                    if (current != null && candidates.Contains(current.Link))
                    {
                        current.LastUse = now;
                        if (affinityKey != null) Remember(affinityKey, current.Link);
                        return current.Link;
                    }
                }

                Link chosen = null;
                if (affinityKey != null && exclude.Count == 0)
                {
                    AffinityEntry entry;
                    if (affinity.TryGetValue(affinityKey, out entry) && entry.Expires > now && candidates.Contains(entry.Link))
                    {
                        Remember(affinityKey, entry.Link);
                        chosen = entry.Link;
                    }
                }
                if (chosen == null)
                {
                    chosen = Choose(candidates);
                    if (affinityKey != null && !singleLinkMode)
                    {
                        if (affinity.Count > AffinityCleanupThreshold) ForgetExpired();
                        Remember(affinityKey, chosen);
                    }
                }
                // começa a sessão (no link que o site já tinha, se a afinidade guardou) ou a muda de link: o dela caiu ou falhou
                if (sessionKey != null) StartOrMoveSession(sessionKey, chosen, now);
                return chosen;
            }
        }

        // Sessão ainda valendo: termina depois de SessionIdle sem conexões novas do navegador. Depois de SessionMax, termina
        // na primeira pausa de SessionQuiet, para o navegador não ficar num link só o tempo todo sem interromper um login.
        SessionEntry LiveSession(string key, DateTime now)
        {
            SessionEntry entry;
            if (!sessions.TryGetValue(key, out entry)) return null;
            bool idle = now - entry.LastUse > SessionIdle;
            bool rotate = now - entry.Started > SessionMax && now - entry.LastUse > SessionQuiet;
            if (!idle && !rotate) return entry;
            sessions.Remove(key);
            return null;
        }

        void StartOrMoveSession(string key, Link link, DateTime now)
        {
            var entry = LiveSession(key, now);
            if (entry == null) sessions[key] = new SessionEntry { Link = link, Started = now, LastUse = now };
            else { entry.Link = link; entry.LastUse = now; }
        }

        // Endereço por onde a sessão conectou: o UDP da captura (QUIC do navegador) para o mesmo destino segue a sessão,
        // porque nele não dá para saber o processo.
        public void RememberSessionAddress(string session, IPAddress address)
        {
            if (session == null || address == null) return;
            lock (sync)
            {
                var now = DateTime.UtcNow;
                if (sessionAddresses.Count > AffinityCleanupThreshold)
                    foreach (var key in sessionAddresses.Where(pair => pair.Value.Expires < now).Select(pair => pair.Key).ToList())
                        sessionAddresses.Remove(key);
                sessionAddresses[address] = new SessionAddress { Session = session, Expires = now + SessionIdle };
            }
        }

        // A sessão que conectou a esse endereço há pouco, ou null.
        public string SessionOf(IPAddress address)
        {
            if (address == null || !BrowserSessions) return null;
            lock (sync)
            {
                SessionAddress entry;
                return sessionAddresses.TryGetValue(address, out entry) && entry.Expires > DateTime.UtcNow ? entry.Session : null;
            }
        }

        // Sobra algum link para tentar fora dos excluídos? (sem escolher: não mexe no rodízio nem na afinidade)
        public bool HasCandidate(ICollection<Link> exclude)
        {
            lock (sync) return Candidates(exclude).Count > 0;
        }

        // Uma nova conexão IPv6 pode sair? No automático, só se todo link em uso tem IPv6 funcionando: aí o IPv6
        // se distribui como o IPv4. Nos modos de um link só não há o que distribuir, e o IPv6 sai pelos links que o têm.
        public bool Ipv6Allowed()
        {
            switch (Ipv6)
            {
                case Ipv6Mode.Never: return false;
                case Ipv6Mode.Always: return true;
            }
            if (Mode == BalanceMode.Failover || Mode == BalanceMode.LowestLatency) return true;
            lock (sync) return Candidates(new Link[0]).All(link => link.Ipv6.Works);
        }

        List<Link> Candidates(ICollection<Link> exclude)
        {
            var usable = links.Where(link => link.Enabled && link.Present && WeightOf(link) > 0 && !exclude.Contains(link)).ToList();
            var online = usable.Where(link => link.InternetUp).ToList();
            // a verificação de saúde pode dar falso negativo: sem nenhum link online, tenta qualquer link ativo
            return online.Count > 0 ? online : usable;
        }

        Link Choose(List<Link> candidates)
        {
            switch (Mode)
            {
                case BalanceMode.LeastConnections:
                    return candidates.OrderBy(link => (Thread.VolatileRead(ref link.Traffic.ActiveConnections) + 1) / (double)EffectiveWeight(link))
                                     .ThenBy(link => Interlocked.Read(ref link.Traffic.TotalConnections)).First();
                case BalanceMode.Failover:
                    return candidates.OrderByDescending(EffectiveWeight).First();
                case BalanceMode.LowestLatency:
                    return ChooseLowestLatency(candidates);
                default:
                    return ChooseWeightedRoundRobin(candidates);
            }
        }

        // Round-robin ponderado suave (algoritmo do nginx): distribui na proporção dos pesos sem rajadas.
        Link ChooseWeightedRoundRobin(List<Link> candidates)
        {
            int totalWeight = 0;
            Link chosen = null;
            foreach (var link in candidates)
            {
                int weight = EffectiveWeight(link);
                link.RoundRobinWeight += weight;
                totalWeight += weight;
                if (chosen == null || link.RoundRobinWeight > chosen.RoundRobinWeight) chosen = link;
            }
            chosen.RoundRobinWeight -= totalWeight;
            return chosen;
        }

        // O link atual só perde a vez se outro for claramente melhor (evita trocar a cada oscilação).
        Link ChooseLowestLatency(List<Link> candidates)
        {
            var best = candidates.OrderBy(LatencyScore).ThenByDescending(WeightOf).First();
            var current = lowestLatencyChoice;
            if (current != null && candidates.Contains(current) && current.LatencyAverage >= 0 &&
                LatencyScore(current) <= LatencyScore(best) * 1.2 + 3)
                best = current;
            lowestLatencyChoice = best;
            return best;
        }

        // O peso que vale agora: o automático ou o manual (com o manual, 0 = não usar).
        public int WeightOf(Link link) { return UseAutoWeights ? link.AutoWeight : link.Weight; }

        // Peso efetivo em décimos, para a redução pela qualidade não sumir no arredondamento de pesos pequenos.
        int EffectiveWeight(Link link)
        {
            int weight = WeightOf(link);
            if (weight <= 0) return 0;
            return QualityAware ? Math.Max(1, (int)Math.Round(weight * 10 * link.Quality.WeightFactor)) : weight * 10;
        }

        // Nota para o modo "menor latência", em ms equivalentes (cada 1% de perda conta como 10 ms).
        double LatencyScore(Link link)
        {
            if (link.LatencyAverage < 0) return double.MaxValue;
            if (!QualityAware) return link.LatencyAverage;
            return link.LatencyAverage + Math.Max(0, link.Quality.JitterMs) + Math.Max(0, link.Quality.LossPct) * 10;
        }

        void Remember(string affinityKey, Link link)
        {
            affinity[affinityKey] = new AffinityEntry { Link = link, Expires = DateTime.UtcNow + AffinityTtl };
        }

        void ForgetExpired()
        {
            var now = DateTime.UtcNow;
            foreach (var key in affinity.Where(pair => pair.Value.Expires < now).Select(pair => pair.Key).ToList())
                affinity.Remove(key);
        }

        // Agrupa subdomínios (www.google.com, mail.google.com -> google.com) para manter sessões no mesmo IP.
        static string AffinityKey(string host)
        {
            if (string.IsNullOrEmpty(host)) return null;
            IPAddress literal;
            if (IPAddress.TryParse(host, out literal)) return host;
            var labels = host.TrimEnd('.').Split('.');
            if (labels.Length <= 2) return host;
            // sufixos de dois níveis, como .com.br e .co.uk
            bool twoLevelSuffix = labels[labels.Length - 1].Length == 2 && labels[labels.Length - 2].Length <= 3;
            int keep = twoLevelSuffix ? 3 : 2;
            return string.Join(".", labels.Skip(Math.Max(0, labels.Length - keep)));
        }
    }
}
