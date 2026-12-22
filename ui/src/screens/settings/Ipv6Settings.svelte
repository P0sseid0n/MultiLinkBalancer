<script>
  // Quando usar IPv6 (ver Ipv6Mode no app).
  import { app } from '../../state/app.svelte.js';
  import OptionList from '../../components/OptionList.svelte';
  import { IPV6_MODES, setSetting } from './settings.js';

  const settings = $derived(app.state.settings);
</script>

<section>
  <OptionList name="ipv6" legend="Uso do IPv6" options={IPV6_MODES} value={settings.ipv6}
    onselect={(value) => setSetting('ipv6', value)} />
  {#if settings.ipv6 === 0}
    <p class="note" role="status">{settings.ipv6Allowed
      ? 'Agora todos os links têm IPv6, então ele está em uso.'
      : 'Agora nem todo link tem IPv6 funcionando, então tudo vai por IPv4.'}</p>
  {/if}
</section>
