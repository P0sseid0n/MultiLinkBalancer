<script>
  // Faixa do modo de desenvolvimento (.exe ao lado do build.ps1): fica no topo do índice dos ajustes.
  import { app, fire } from '../../state/app.svelte.js';
  import { since } from '../../lib/format.js';

  const dev = $derived(app.state.dev);
</script>

<div class="banner" role="status">
  <span class="dot" aria-hidden="true"></span>
  <p><strong>Modo de desenvolvimento</strong> · v{app.state.update.current} · compilado {since(dev.builtAt)}</p>
  <button class="btn" onclick={() => fire('dev.rebuild')} disabled={dev.building}>{dev.building ? 'Recompilando…' : 'Recompilar'}</button>
</div>

<style>
  .banner {
    display: flex; align-items: center; gap: 10px;
    /* faixa de ponta a ponta: as margens negativas desfazem o padding do .frame (App.svelte) */
    margin: -16px -16px 16px -24px; padding: 8px 16px 8px 24px;
    background: color-mix(in srgb, var(--warn) 9%, var(--page));
    border-bottom: 1px solid var(--warn-ring);
  }
  .dot { flex: none; width: 7px; height: 7px; border-radius: 50%; background: var(--warn); }
  p { flex: 1; min-width: 0; font-size: 12.5px; color: var(--ink-2); }
  strong { color: var(--warn-ink); font-weight: 600; }
  .btn { flex: none; }
</style>
