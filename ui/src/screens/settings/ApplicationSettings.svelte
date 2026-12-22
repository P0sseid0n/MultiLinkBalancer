<script>
  // O próprio app: início com o Windows, atalhos, atualizações (ou desenvolvimento) e instalação.
  import { app, fire, ask } from '../../state/app.svelte.js';
  import Toggle from '../../components/Toggle.svelte';
  import MoreInfo from '../../components/MoreInfo.svelte';
  import { since } from '../../lib/format.js';
  import { setSetting } from './settings.js';

  const settings = $derived(app.state.settings);
  const update = $derived(app.state.update);
  const dev = $derived(app.state.dev); // null fora do modo de desenvolvimento

  const updateStatus = $derived(
    update.state === 'checking' ? 'Procurando…'
    : update.state === 'uptodate' ? `Você está na versão mais recente (${update.current}).`
    : update.state === 'available' ? `Versão ${update.latest} disponível. Você tem a ${update.current}.`
    : update.state === 'downloading' ? `Baixando a versão ${update.latest}… ${update.progress}%`
    : update.state === 'error' ? `Não foi possível procurar: ${update.error}`
    : `Versão ${update.current}.`,
  );

  async function installUpdate() {
    const confirmed = await ask({
      title: `Atualizar para a versão ${update.latest}?`,
      body: 'O MultiLink baixa a versão nova, confere o arquivo e reinicia sozinho. As conexões abertas caem por alguns segundos.',
      confirm: 'Atualizar e reiniciar',
    });
    if (confirmed) fire('update.install');
  }

  async function install() {
    const confirmed = await ask({
      title: 'Instalar no computador?',
      body: `O MultiLink é copiado para C:\\Program Files\\MultiLinkBalancer e reabre de lá${app.state.admin ? '' : '; o Windows vai pedir confirmação de administrador'}. Os ajustes continuam os mesmos, e o arquivo atual pode ser apagado depois.`,
      confirm: 'Instalar',
    });
    if (confirmed) fire('app.install');
  }
</script>

<section>
  <h2>Início e atalhos</h2>
  <Toggle checked={settings.startup} onchange={(value) => setSetting('startup', value)}
    label="Iniciar com o Windows"
    description={!app.state.admin ? 'Abre na bandeja.'
      : app.state.installed ? 'Abre na bandeja, já como administrador.'
      : 'Abre na bandeja, sem administrador. Instalado no computador, abre já como administrador.'} />
  <Toggle checked={settings.hotkeys} onchange={(value) => setSetting('hotkeys', value)}
    label="Atalhos de teclado"
    description="Ctrl+Alt+M liga e desliga o MultiLink. Ctrl+Alt+N abre e fecha esta janela." />
</section>

{#if dev}
  <section>
    <h2>Desenvolvimento</h2>
    <div class="action">
      <p class="help">Versão {update.current} compilada {since(dev.builtAt)} a partir {app.state.installed ? 'do repositório e instalada' : 'desta pasta'}.</p>
      <button class="btn primary" onclick={() => fire('dev.rebuild')} disabled={dev.building}>{dev.building ? 'Recompilando…' : 'Recompilar e reiniciar'}</button>
      <MoreInfo about="Recompilar e reiniciar">
        {app.state.installed
          ? 'Roda o build.ps1 -Install do repositório numa janela do PowerShell, sem administrador; o Windows pede confirmação só para trocar o .exe instalado.'
          : 'Roda o build.ps1 -Restart numa janela do PowerShell.'}
        Se falhar, a janela mostra o erro e o app continua aberto. As atualizações do GitHub ficam desligadas para não trocar este build pelo da release.
      </MoreInfo>
    </div>
    <div class="row">
      <button class="btn" onclick={() => fire('dev.devTools')}>DevTools (F12)</button>
      <button class="btn" onclick={() => fire('dev.reload')}>Recarregar interface (F5)</button>
      <button class="btn" onclick={() => fire('dev.openFolder', { folder: 'logs' })}>Pasta de logs</button>
      <button class="btn" onclick={() => fire('dev.openFolder', { folder: 'settings' })}>Pasta de ajustes</button>
    </div>
  </section>
{:else}
  <section>
    <h2>Atualizações</h2>
    <Toggle checked={settings.autoUpdate} onchange={(value) => setSetting('autoUpdate', value)}
      label="Procurar atualizações automaticamente"
      description="Uma vez por dia, no GitHub. Você escolhe quando instalar." />
    <div class="action">
      <p class="note" class:bad={update.state === 'error'} aria-live="polite">{updateStatus}</p>
      {#if update.state === 'available' && update.error}<p class="note bad">Última tentativa falhou: {update.error}</p>{/if}
      {#if update.state === 'available'}
        <button class="btn primary" onclick={installUpdate}>Atualizar para {update.latest}</button>
      {:else}
        <button class="btn" onclick={() => fire('update.check')} disabled={update.state === 'checking' || update.state === 'downloading'}>Procurar agora</button>
      {/if}
    </div>
  </section>
{/if}

{#if !app.state.installed}
  <section>
    <h2>Instalação</h2>
    <div class="action">
      <button class="btn" onclick={install}>Instalar no computador</button>
      <p class="help">Copia o MultiLink para Arquivos de Programas, com atalho no Menu Iniciar.</p>
      <MoreInfo about="Instalar no computador">Só instalado ele pode iniciar com o Windows já como administrador: fora de Arquivos de Programas, qualquer programa poderia trocar o arquivo. A desinstalação é feita pelo Windows.</MoreInfo>
    </div>
  </section>
{/if}
