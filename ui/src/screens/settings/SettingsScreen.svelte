<script>
  // Tela de ajustes: um índice com o que está valendo e, em cada linha, uma página curta.
  import PageHeader from '../../components/PageHeader.svelte';
  import SettingsIndex from './SettingsIndex.svelte';
  import TrafficSettings from './TrafficSettings.svelte';
  import DistributionSettings from './DistributionSettings.svelte';
  import SameLinkSettings from './SameLinkSettings.svelte';
  import Ipv6Settings from './Ipv6Settings.svelte';
  import AlertsSettings from './AlertsSettings.svelte';
  import ApplicationSettings from './ApplicationSettings.svelte';
  import { trafficSummary, distributionSummary, sameLinkSummary, ipv6Summary, alertsSummary, applicationSummary } from './settings.js';

  let { onBack } = $props();

  const PAGES = {
    traffic: { title: 'O que passa pelo MultiLink', summary: trafficSummary, component: TrafficSettings },
    distribution: { title: 'Distribuição', summary: distributionSummary, component: DistributionSettings },
    sameLink: { title: 'Mesmo link para um site', summary: sameLinkSummary, component: SameLinkSettings },
    ipv6: { title: 'IPv6', summary: ipv6Summary, component: Ipv6Settings },
    alerts: { title: 'Quedas e avisos', summary: alertsSummary, component: AlertsSettings },
    application: { title: 'Aplicativo', summary: applicationSummary, component: ApplicationSettings },
  };

  let page = $state(null); // null = índice
  let lastPage = $state(null);

  const open = (id) => (page = id);
  function backToIndex() {
    lastPage = page;
    page = null;
  }
</script>

{#if page}
  {@const Page = PAGES[page].component}
  <PageHeader title={PAGES[page].title} onBack={backToIndex} backLabel="Voltar para os ajustes" />
  <div class="page"><Page /></div>
{:else}
  <PageHeader title="Ajustes" {onBack} />
  <SettingsIndex pages={PAGES} {lastPage} onOpen={open} />
{/if}

<style>
  /* estilo comum das páginas: seções separadas só por espaço, menor dentro do grupo que entre grupos */
  .page { display: grid; gap: 36px; padding-bottom: 12px; }
  .page :global(section) { display: grid; gap: 20px; min-width: 0; }
  .page :global(h2) { font-size: 16px; font-weight: 600; margin-bottom: -6px; }
  .page :global(.help) { color: var(--ink-3); font-size: 12.5px; }
  .page :global(.note) { color: var(--ink-2); font-size: 13px; }
  .page :global(.note.bad) { color: var(--critical-ink); }
  .page :global(.action) { display: grid; gap: 8px; justify-items: start; }
  .page :global(.row) { display: flex; flex-wrap: wrap; gap: 8px; }
</style>
