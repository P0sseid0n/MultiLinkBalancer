<script>
  // Exceções à soma: o que sai sempre por um link só, do alcance mais amplo ao mais restrito.
  import { app } from '../../state/app.svelte.js';
  import Toggle from '../../components/Toggle.svelte';
  import MoreInfo from '../../components/MoreInfo.svelte';
  import SettingField from './SettingField.svelte';
  import { setSetting, pinnedLines } from './settings.js';

  const settings = $derived(app.state.settings);
</script>

<section>
  <p class="note">Alguns sites estranham quando você aparece com mais de um IP. O que sai por um link só evita isso, mas não soma a velocidade dos outros.</p>
  <Toggle checked={settings.browserSession} onchange={(value) => setSetting('browserSession', value)}
    label="Um link por sessão de navegação"
    description="Vale para o navegador inteiro. Evita que sites peçam para desligar VPN ou proxy.">
    Enquanto o navegador está abrindo páginas, tudo o que ele abre sai pelo mesmo link. Ele pode trocar de link depois de 2 minutos parado, ou numa pausa depois de 10 minutos. Os outros programas continuam somando os links.
  </Toggle>
  <Toggle checked={settings.affinity} onchange={(value) => setSetting('affinity', value)}
    label="Manter cada site no mesmo link"
    description="Vale para cada site, em qualquer programa. Use se um banco ou login desconectar você." />
  <div>
    <SettingField setting="pinned" label="Sempre no mesmo link" multiline mono
      value={pinnedLines(settings.pinned)} normalize={pinnedLines}
      help="Vale só para esta lista. Um por linha: domínio, IP ou faixa (17.0.0.0/8)." />
    <MoreInfo about="Sempre no mesmo link">Os destinos da lista saem todos juntos por um link. O domínio vale com os subdomínios. A lista já vem com a Apple, porque o envio do iCloud trava quando sai por links diferentes.</MoreInfo>
  </div>
</section>
