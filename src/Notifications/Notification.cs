// Um aviso do app: o tipo decide para onde ele vai (NotificationCenter) e com que cor e urgência.
namespace MultiLink.Notifications
{
    public enum NotificationKind { LinkDown, LinkUp, LinkUnstable, LinkStable, DownloadDone, DownloadFailed, Update }

    public class Notification
    {
        public readonly NotificationKind Kind;
        public readonly string Subject; // o link do aviso, para juntar os nomes no título; null nos outros
        public readonly string Text;    // frase completa, já com o nome do link
        public readonly System.DateTime At = System.DateTime.UtcNow;

        public Notification(NotificationKind kind, string subject, string text)
        {
            Kind = kind;
            Subject = subject;
            Text = text;
        }

        // nível do painel: "error", "warn" ou "ok"
        public static string LevelOf(NotificationKind kind)
        {
            switch (kind)
            {
                case NotificationKind.LinkDown: case NotificationKind.DownloadFailed: return "error";
                case NotificationKind.LinkUnstable: case NotificationKind.Update: return "warn";
                default: return "ok";
            }
        }

        // Na tela: balão com ícone de alerta e som (se ligado em Ajustes); com o painel aberto, só esses aparecem.
        public static bool AlertsScreen(NotificationKind kind) { return kind == NotificationKind.LinkDown || kind == NotificationKind.DownloadFailed; }

        // No painel: vibra o celular e acende a tela de noite. Só a queda de link: o resto pode esperar.
        public static bool AlertsPanel(NotificationKind kind) { return kind == NotificationKind.LinkDown; }

        // Título de um ou mais avisos do mesmo tipo.
        public static string TitleOf(NotificationKind kind, int count)
        {
            bool one = count == 1;
            switch (kind)
            {
                case NotificationKind.LinkDown: return one ? "Link fora do ar" : "Links fora do ar";
                case NotificationKind.LinkUp: return one ? "Link de volta" : "Links de volta";
                case NotificationKind.LinkUnstable: return one ? "Link instável" : "Links instáveis";
                case NotificationKind.LinkStable: return one ? "Link estável de novo" : "Links estáveis de novo";
                case NotificationKind.DownloadDone: return one ? "Download concluído" : "Downloads concluídos";
                case NotificationKind.DownloadFailed: return one ? "Download falhou" : "Downloads falharam";
                default: return "Atualização do MultiLink";
            }
        }
    }
}
