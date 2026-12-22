<script>
  // Quedas e avisos: o que fazer quando um link cai e por onde avisar.
  import { app, run, fire, toast } from '../../state/app.svelte.js';
  import Toggle from '../../components/Toggle.svelte';
  import SettingField from './SettingField.svelte';
  import NeedsAdmin from './NeedsAdmin.svelte';
  import { setSetting, setAdminSetting } from './settings.js';

  const settings = $derived(app.state.settings);

  const setAutoRoute = (enabled) => setAdminSetting('autoRoute', enabled,
    'Para tirar um link caído do roteamento, o MultiLink precisa mudar as rotas do Windows, o que exige permissão de administrador.');

  let urlField = $state();
  let testing = $state(false);
  async function testPanel() {
    testing = true;
    try {
      if (!(await urlField.commit())) return; // endereço recusado: o erro já está no campo
      await run('panel.test');
      toast('O painel do celular recebeu o aviso de teste.');
    } catch {} finally { testing = false; }
  }
</script>

<section>
  <h2>Quando um link cai</h2>
  <Toggle checked={settings.autoRoute} onchange={setAutoRoute}
    label="Tirar link caído do roteamento do Windows"
    description="O computador inteiro usa os outros links até a internet dele voltar." />
  {#if settings.autoRoute && !app.state.admin}<NeedsAdmin />{/if}
</section>

<section>
  <h2>Avisos do Windows</h2>
  <Toggle checked={settings.notify} onchange={(value) => setSetting('notify', value)}
    label="Avisar quando um link cair ou voltar"
    description="Mesmo com a janela fechada. Avisa também quando um download acelerado termina." />
  <Toggle checked={settings.notifySound} onchange={(value) => setSetting('notifySound', value)} disabled={!settings.notify}
    label="Tocar som quando um link cair" />
</section>

<section>
  <h2>Painel do celular</h2>
  <Toggle checked={settings.panelNotify} onchange={(value) => setSetting('panelNotify', value)}
    label="Enviar avisos para o painel do celular"
    description="Quedas, links instáveis e downloads.">
    O MultiLink manda um POST com o título e o texto do aviso para o endereço do painel. Uma queda chega como erro, vibrando e acendendo a tela. Avisos que chegam juntos vão num só.
  </Toggle>
  {#if settings.panelNotify}
    <div class="panel-address">
      <SettingField bind:this={urlField} setting="panelUrl" label="Endereço do painel do celular" type="url" mono value={settings.panelUrl} />
      <button class="btn" onclick={testPanel} disabled={testing}>{testing ? 'Enviando…' : 'Enviar teste'}</button>
    </div>
  {/if}
</section>

<section>
  <h2>Adaptadores de rede</h2>
  <div class="row">
    <button class="btn" onclick={() => fire('adapters.refresh')}>Atualizar adaptadores</button>
    <button class="btn" onclick={() => fire('app.openNetworkConnections')}>Abrir Conexões de Rede</button>
  </div>
</section>

<style>
  .panel-address { display: grid; gap: 8px; }
  .panel-address .btn { justify-self: start; }
</style>
