<script>
  // Índice dos ajustes: uma linha por página, com o que está valendo agora.
  import { app, fire, ask } from '../../state/app.svelte.js';
  import DevBanner from './DevBanner.svelte';

  // pages: { chave: { title, summary } }; lastPage: a página de onde se voltou, que recebe o foco de novo
  let { pages, lastPage, onOpen } = $props();

  const focusIfLast = (element, id) => { if (id === lastPage) element.focus({ preventScroll: true }); };

  async function exitApp() {
    const confirmed = await ask({
      title: 'Sair do MultiLink?',
      body: 'O balanceamento e o monitoramento de quedas param. O proxy e as rotas do Windows voltam à configuração anterior.',
      confirm: 'Sair',
    });
    if (confirmed) fire('app.exit');
  }
</script>

{#if app.state.dev}<DevBanner />{/if}

<ul>
  {#each Object.entries(pages) as [id, page] (id)}
    {@const summary = page.summary(app.state)}
    <li>
      <button onclick={() => onOpen(id)} use:focusIfLast={id}>
        <span class="title">{page.title}</span>
        <span class="summary" class:attention={summary.attention}>{summary.text}</span>
        <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6" /></svg>
      </button>
    </li>
  {/each}
</ul>

<div class="exit">
  <button class="btn danger" onclick={exitApp}>Sair do MultiLink</button>
  <p>Fechar a janela só esconde o app na bandeja.</p>
</div>

<style>
  ul { list-style: none; margin: -12px 0 0; padding: 0; }
  li { border-bottom: 1px solid var(--line-soft); }
  /* o fundo sob o cursor passa um pouco da margem; o texto fica alinhado com o resto */
  li button {
    display: grid; grid-template-columns: 1fr auto; align-items: center; gap: 2px 12px;
    width: calc(100% + 24px); margin: 0 -12px; padding: 12px;
    border: 0; border-radius: var(--radius-s); background: none; text-align: left; cursor: pointer;
    transition: background-color .15s;
  }
  li button:hover { background: var(--surface); }
  li button:focus-visible { outline-offset: -2px; }
  .title { font-weight: 500; }
  .summary { grid-row: 2; color: var(--ink-3); font-size: 12.5px; }
  .summary.attention { color: var(--warn-ink); }
  svg { grid-column: 2; grid-row: 1 / 3; color: var(--ink-3); }
  .exit { display: flex; flex-wrap: wrap; align-items: center; gap: 8px 12px; margin-top: 20px; }
  .exit p { color: var(--ink-3); font-size: 12.5px; }
</style>
