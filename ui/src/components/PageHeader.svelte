<script>
  // Topo das telas secundárias: voltar, título e fechar. Fica preso no topo enquanto a tela rola
  // e é também a área de arrastar da janela. Esc volta.
  import { onMount } from 'svelte';
  import { app } from '../state/app.svelte.js';
  import WindowControls from './WindowControls.svelte';

  let { title, onBack, backLabel = 'Voltar para a tela inicial' } = $props();

  let heading;

  // tela nova: começa do topo, e o leitor de tela anuncia o título
  onMount(() => {
    heading.closest('.scroll')?.scrollTo(0, 0);
    heading.focus({ preventScroll: true });
  });

  function onKeyDown(event) {
    if (event.key === 'Escape' && !event.defaultPrevented && !app.confirm) onBack();
  }
</script>

<svelte:window onkeydown={onKeyDown} />

<header>
  <button class="icon-btn back" aria-label={backLabel} title="Voltar (Esc)" onclick={onBack}>
    <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m15 18-6-6 6-6" /></svg>
  </button>
  <h1 bind:this={heading} tabindex="-1">{title}</h1>
  <div class="window-controls"><WindowControls /></div>
</header>

<style>
  /* as margens negativas desfazem o padding do .frame (App.svelte): a faixa cobre o conteúdo que passa por baixo */
  header {
    position: sticky; top: 0; z-index: var(--z-header);
    display: flex; align-items: center; gap: 4px;
    height: 47px; margin: -6px -16px 16px -24px; padding: 6px 8px 0 24px;
    background: var(--page); border-bottom: 1px solid var(--line);
    app-region: drag;
  }
  .back { margin-left: -12px; color: var(--ink-2); }
  .window-controls { margin-left: auto; }
  h1 { font-size: 15px; font-weight: 600; outline: none; }
</style>
