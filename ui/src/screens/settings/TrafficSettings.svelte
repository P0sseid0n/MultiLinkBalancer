<script>
  // O que passa pelo MultiLink: proxy do Windows, captura, outros aparelhos e a porta.
  import { app } from '../../state/app.svelte.js';
  import Toggle from '../../components/Toggle.svelte';
  import SettingField from './SettingField.svelte';
  import NeedsAdmin from './NeedsAdmin.svelte';
  import { setSetting, setAdminSetting, captureFailed } from './settings.js';

  const proxy = $derived(app.state.proxy);
  const capture = $derived(app.state.capture);
  const failed = $derived(captureFailed(app.state));

  const setCapture = (enabled) => setAdminSetting('capture', enabled,
    'Para capturar todos os programas, o MultiLink cria um adaptador de rede virtual, o que exige permissão de administrador.');

  const captureStatus = $derived(
    !capture.on ? ''
    : !proxy.running ? 'Começa quando o MultiLink for ligado.'
    : capture.starting ? 'Criando o adaptador virtual…'
    : capture.active ? `Ativa: todo o tráfego ${capture.ipv6 ? 'IPv4 e IPv6' : 'IPv4'} passa pelo MultiLink.`
    : capture.error ? `Não funcionou: ${capture.error}` : '',
  );

  const validatePort = (port) => (Number.isInteger(port) && port >= 1 && port <= 65535 ? '' : 'Digite um número de 1 a 65535.');
</script>

<section>
  <h2>Neste computador</h2>
  <Toggle checked={proxy.system} onchange={(value) => setSetting('system', value)}
    label="Passar o Windows pelo MultiLink"
    description="Navegadores e apps do sistema. Ao desligar, a configuração anterior do Windows volta." />
  <Toggle checked={capture.on} onchange={setCapture}
    label="Capturar todos os programas"
    description="Inclui o que ignora o proxy do Windows, como jogos e chamadas.">
    Apps de chat e a linha de comando também entram, inclusive o que usa UDP. Precisa de administrador e cria um adaptador de rede virtual enquanto está ligado.
  </Toggle>
  {#if capture.on && !app.state.admin}
    <NeedsAdmin />
  {:else if captureStatus}
    <p class="note" class:bad={failed} role="status">{captureStatus}</p>
  {/if}
</section>

<section>
  <h2>Proxy</h2>
  <Toggle checked={proxy.lan} onchange={(value) => setSetting('lan', value)}
    label="Aceitar outros aparelhos da rede"
    description="Celulares e outros computadores podem usar este PC como proxy, na porta {proxy.port}." />
  <SettingField setting="port" label="Porta" type="number" value={proxy.port} disabled={proxy.running}
    normalize={Number} validate={validatePort}
    help={proxy.running ? 'Desligue o MultiLink para mudar a porta.' : 'SOCKS4, SOCKS5 e HTTP na mesma porta.'} />
</section>
