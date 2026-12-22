<script>
  // Tela de ajustes: todos os ajustes, em seções.
  import PageHeader from '../../components/PageHeader.svelte';
  import { app } from '../../state/app.svelte.js';
  import DevBanner from './DevBanner.svelte';
  import SettingsForm from './SettingsForm.svelte';

  let { onBack } = $props();
</script>

<PageHeader title="Ajustes" {onBack} />

<div class="sections">
  {#if app.state.dev}<DevBanner />{/if}
  <SettingsForm />
</div>

<style>
  .sections { display: grid; gap: 48px; }
</style>
