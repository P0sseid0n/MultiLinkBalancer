// Central de avisos: todo aviso do app passa por aqui, que decide para onde ele vai e junta os que chegam juntos.
//
// Para onde vai cada tipo:
//   tela (balão do Windows): queda e volta de link, download concluído ou com falha (com "Avisar" ligado em
//     Ajustes) e atualização disponível (sempre, uma vez por versão)
//   painel (POST no endereço de Ajustes, com "Enviar avisos para o painel do celular" ligado): queda e volta de link, link instável e
//     estável de novo, download concluído ou com falha
//
// Agrupamento: cada destino espera GroupWindow depois do primeiro aviso e manda o que chegou nesse tempo num aviso
// só. Quando a internet cai, os links caem quase juntos: em vez de um aviso por link, vai "Links fora do ar: A, B".
// O Tick (chamado pela janela a cada segundo, na thread dela) é quem entrega; Post pode vir de qualquer thread.
using System;
using System.Collections.Generic;
using System.Linq;
using MultiLink.Storage;

namespace MultiLink.Notifications
{
    public class NotificationCenter
    {
        static readonly TimeSpan GroupWindow = TimeSpan.FromSeconds(2);
        const int MaxScreenTitle = 63, MaxScreenText = 255; // limites do balão do Windows

        static readonly HashSet<NotificationKind> ScreenKinds = new HashSet<NotificationKind> {
            NotificationKind.LinkDown, NotificationKind.LinkUp, NotificationKind.DownloadDone, NotificationKind.DownloadFailed, NotificationKind.Update };
        static readonly HashSet<NotificationKind> PanelKinds = new HashSet<NotificationKind> {
            NotificationKind.LinkDown, NotificationKind.LinkUp, NotificationKind.LinkUnstable, NotificationKind.LinkStable,
            NotificationKind.DownloadDone, NotificationKind.DownloadFailed };

        readonly AppSettings settings;
        readonly Func<List<string>> workingLinks; // nomes dos links no ar agora, para dizer por onde o tráfego segue
        readonly object sync = new object();
        readonly Destination screen, panel;

        // showOnScreen: título, texto, é alerta? (balão da bandeja)
        public NotificationCenter(AppSettings settings, PanelNotifier panelNotifier, Action<string, string, bool> showOnScreen, Func<List<string>> workingLinks)
        {
            this.settings = settings;
            this.workingLinks = workingLinks;
            screen = new Destination(group => showOnScreen(Cut(group.Title, MaxScreenTitle), Cut(group.Text, MaxScreenText), group.Kinds.Any(Notification.AlertsScreen)));
            panel = new Destination(group => panelNotifier.Send(settings.PanelNotifyUrl, group.Title, group.Text, group.Level, group.Kinds.Any(Notification.AlertsPanel)));
        }

        public void Post(NotificationKind kind, string subject, string text)
        {
            var notification = new Notification(kind, subject, text);
            lock (sync)
            {
                if (ScreenKinds.Contains(kind) && (kind == NotificationKind.Update || settings.Notify)) screen.Add(notification);
                if (PanelKinds.Contains(kind) && settings.PanelNotify) panel.Add(notification);
            }
        }

        public void Tick()
        {
            var due = new List<KeyValuePair<Destination, List<Notification>>>();
            lock (sync)
            {
                foreach (var destination in new[] { screen, panel })
                {
                    var taken = destination.TakeDue(DateTime.UtcNow);
                    if (taken != null) due.Add(new KeyValuePair<Destination, List<Notification>>(destination, taken));
                }
            }
            foreach (var entry in due) entry.Key.Deliver(Merge(entry.Value));
        }

        // Junta os avisos por tipo, na ordem em que chegaram. Um tipo só: o título leva os nomes dos links
        // ("Links fora do ar: A, B"). Tipos diferentes: o título é o do mais grave, e o texto traz uma frase por aviso.
        Group Merge(List<Notification> items)
        {
            var byKind = items.GroupBy(item => item.Kind).ToList();
            var lines = new List<string>();
            foreach (var kind in byKind)
            {
                lines.AddRange(kind.Select(item => item.Text));
                if (kind.Key == NotificationKind.LinkDown) lines.Add(Remaining(kind.Select(item => item.Subject)));
            }
            var worst = byKind.OrderBy(kind => Severity(kind.Key)).First();
            string title = TitleWithNames(worst.Key, worst.ToList());
            if (byKind.Count > 1) title += " e mais " + (items.Count - worst.Count()) + (items.Count - worst.Count() == 1 ? " aviso" : " avisos");
            return new Group
            {
                Title = title,
                Text = string.Join(byKind.Count > 1 ? "\n" : " ", lines),
                Level = Notification.LevelOf(worst.Key),
                Kinds = byKind.Select(kind => kind.Key).ToList(),
            };
        }

        static string TitleWithNames(NotificationKind kind, List<Notification> items)
        {
            var names = items.Where(item => item.Subject != null).Select(item => item.Subject).Distinct().ToList();
            var title = Notification.TitleOf(kind, Math.Max(names.Count, items.Count));
            return names.Count > 0 ? title + ": " + string.Join(", ", names) : title;
        }

        // Depois das quedas: por onde o tráfego segue agora (medido na hora de enviar, com todas as quedas já vistas).
        string Remaining(IEnumerable<string> fallen)
        {
            var down = new HashSet<string>(fallen);
            var working = workingLinks().Where(name => !down.Contains(name)).ToList();
            return working.Count > 0 ? "Tráfego seguindo por " + string.Join(", ", working) + "." : "Nenhum outro link disponível.";
        }

        static int Severity(NotificationKind kind)
        {
            var level = Notification.LevelOf(kind);
            return level == "error" ? 0 : level == "warn" ? 1 : 2;
        }

        static string Cut(string text, int max) { return text.Length <= max ? text : text.Substring(0, max - 1) + "…"; }

        class Group
        {
            public string Title, Text, Level;
            public List<NotificationKind> Kinds;
        }

        class Destination
        {
            readonly Action<Group> deliver;
            readonly List<Notification> pending = new List<Notification>();

            public Destination(Action<Group> deliver) { this.deliver = deliver; }

            public void Add(Notification notification) { pending.Add(notification); }

            // Os avisos esperando, se o primeiro já esperou o bastante; senão null.
            public List<Notification> TakeDue(DateTime now)
            {
                if (pending.Count == 0 || now - pending[0].At < GroupWindow) return null;
                var taken = new List<Notification>(pending);
                pending.Clear();
                return taken;
            }

            public void Deliver(Group group) { deliver(group); }
        }
    }
}
