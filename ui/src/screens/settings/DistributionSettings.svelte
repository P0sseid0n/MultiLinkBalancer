<script>
  // Como as conexões são divididas entre os links: modo, pesos e testes de velocidade.
  import { app, fire } from '../../state/app.svelte.js';
  import Toggle from '../../components/Toggle.svelte';
  import OptionList from '../../components/OptionList.svelte';
  import { since, clock } from '../../lib/format.js';
  import { MODES, setSetting } from './settings.js';

  const settings = $derived(app.state.settings);
  const sumTest = $derived(app.state.sumTest);
  const sumResult = $derived(sumTest.result); // null até o primeiro teste da soma
  const measurePausedUntil = $derived(app.state.measurePausedUntil); // ms; null se o servidor de medição não bloqueou há pouco
  const busyMeasuring = $derived(app.state.measuring || sumTest.running || measurePausedUntil != null);
</script>

<section>
  <h2>Modo</h2>
  <OptionList name="mode" legend="Modo de distribuição" options={MODES} value={settings.mode}
    onselect={(value) => setSetting('mode', value)} />
</section>

<section>
  <h2>Pesos</h2>
  <Toggle checked={settings.autoWeights} onchange={(value) => setSetting('autoWeights', value)}
    label="Pesos automáticos"
    description={settings.autoWeights ? 'Seguem o quanto cada link já rendeu no seu tráfego.' : 'Valem os pesos que você define em cada link, na tela inicial.'} />
  <Toggle checked={settings.quality} onchange={(value) => setSetting('quality', value)}
    label="Poupar link que perde pacotes"
    description="Ele recebe menos conexões até melhorar.">
    No modo Menor latência, a perda de pacotes e o jitter (a variação do ping) também contam, não só o ping.
  </Toggle>
</section>

<section>
  <h2>Velocidade</h2>
  {#if measurePausedUntil != null}
    <p class="note bad" role="status">O servidor de medição (speed.cloudflare.com) bloqueou este PC por um tempo, depois de muitos testes seguidos. Dá para medir de novo às <span class="num">{clock(measurePausedUntil)}</span>.</p>
  {/if}
  <div class="action">
    <button class="btn" onclick={() => fire('measure')} disabled={busyMeasuring}>{app.state.measuring ? 'Medindo…' : settings.autoWeights ? 'Medir velocidade' : 'Medir velocidade e ajustar pesos'}</button>
    <p class="help">{settings.autoWeights
      ? 'Cerca de 8 segundos. Só adianta o ponto de partida: o tráfego já ajusta os pesos.'
      : 'Cerca de 8 segundos. Define cada peso pela velocidade do link.'}</p>
  </div>
  <div class="action">
    <button class="btn" onclick={() => fire('measure.sum')} disabled={busyMeasuring}>{sumTest.running ? 'Testando a soma…' : 'Testar a soma dos links'}</button>
    <p class="help">Cerca de 16 segundos. Compara todos os links juntos com o melhor deles sozinho.</p>
    {#if sumResult}
      <div class="sum" aria-live="polite">
        <p><strong class="num">Soma: {sumResult.totalMbps} Mbps</strong> · melhor link sozinho ({sumResult.bestName}): <span class="num">{sumResult.bestAloneMbps > 0 ? `${sumResult.bestAloneMbps} Mbps` : 'não mediu'}</span></p>
        {#if sumResult.gainPct != null}
          <p class="gain num" class:small={sumResult.gainPct < 5}>{sumResult.gainPct >= 0 ? '+' : ''}{sumResult.gainPct}% com a soma</p>
        {/if}
        <p class="help">Juntos: {sumResult.perLink.map((link) => `${link.name} ${link.mbps} Mbps`).join(' · ')}. Testado {since(sumResult.at)}.</p>
      </div>
    {/if}
  </div>
</section>

<style>
  .sum { display: grid; gap: 6px; width: 100%; margin-top: 4px; padding: 12px 14px; background: var(--surface); border-radius: var(--radius-m); font-size: 13px; }
  .gain { font-weight: 600; color: var(--good-ink); }
  .gain.small { color: var(--ink-2); }
</style>
