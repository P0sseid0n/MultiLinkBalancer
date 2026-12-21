// Envia avisos para um painel externo (POST JSON, como o /api/notify do painel do celular). Quais avisos vão
// para ele é decidido pela NotificationCenter. Não espera a resposta e não trava quem chamou. Uma falha (painel fechado, URL errada) vai para o
// registro de eventos no máximo uma vez a cada 10 minutos, para não encher o registro enquanto o painel está fora.
using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using MultiLink.Common;

namespace MultiLink.Notifications
{
    public class PanelNotifier
    {
        public const string DefaultUrl = Storage.AppSettings.DefaultPanelNotifyUrl;
        static readonly TimeSpan FailureLogInterval = TimeSpan.FromMinutes(10);

        readonly ActivityLog log;
        readonly object gate = new object();
        DateTime lastFailureLogged = DateTime.MinValue;

        public PanelNotifier(ActivityLog log) { this.log = log; }

        // URL aceita: http ou https, absoluta.
        public static bool IsValidUrl(string url)
        {
            Uri uri;
            return Uri.TryCreate(url, UriKind.Absolute, out uri) && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
        }

        // level: "ok", "warn" ou "error". alert: vibra o celular e acende a tela de noite.
        public void Send(string url, string title, string text, string level, bool alert)
        {
            var payload = new Dictionary<string, object> { { "title", title }, { "text", text }, { "level", level } };
            if (alert) { payload["vibrate"] = true; payload["wake"] = true; }
            var ignored = Post(url, payload, false);
        }

        // Para o botão de teste: devolve o erro em vez de só registrar.
        public Task Test(string url)
        {
            return Post(url, new Dictionary<string, object> {
                { "title", "MultiLink" }, { "text", "Teste: os avisos do MultiLink vão chegar aqui." }, { "level", "ok" } }, true);
        }

        async Task Post(string url, Dictionary<string, object> payload, bool throwOnError)
        {
            try
            {
                if (!IsValidUrl(url)) throw new Exception("URL inválida: " + url);
                var body = Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(payload));
                var request = (HttpWebRequest)WebRequest.Create(url);
                request.Method = "POST";
                request.ContentType = "application/json; charset=utf-8";
                request.Timeout = 5000;
                request.ReadWriteTimeout = 5000;
                // direto, sem o proxy do Windows: com ele apontado para o próprio MultiLink, um painel em outro aparelho
                // da rede sairia por um link de internet
                request.Proxy = null;
                using (var stream = await request.GetRequestStreamAsync()) await stream.WriteAsync(body, 0, body.Length);
                using (var response = (HttpWebResponse)await request.GetResponseAsync()) { }
            }
            catch (Exception ex)
            {
                var message = Describe(ex);
                if (throwOnError) throw new Exception("O painel não recebeu o aviso: " + message);
                lock (gate)
                {
                    if (DateTime.Now - lastFailureLogged < FailureLogInterval) return;
                    lastFailureLogged = DateTime.Now;
                }
                log.Add("Aviso não chegou ao painel (" + url + "): " + message, ActivityLog.Error);
            }
        }

        static string Describe(Exception ex)
        {
            var web = ex as WebException;
            var response = web != null ? web.Response as HttpWebResponse : null;
            if (response != null) return "resposta " + (int)response.StatusCode + " " + response.StatusDescription;
            return ex.Message;
        }
    }
}
