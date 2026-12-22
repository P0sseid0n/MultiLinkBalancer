<script>
  // Campo de texto de um ajuste: salva ao sair dele (ou com Enter), e Esc desfaz. O que o app recusar
  // continua no campo, com o erro logo abaixo.
  import { onDestroy } from 'svelte';
  import { call } from '../../api/bridge.js';
  import { toast } from '../../state/app.svelte.js';

  let { setting, label, help = '', value, type = 'text', multiline = false, mono = false, disabled = false,
    normalize = (text) => text.trim(), validate = () => '' } = $props();

  const SETTLE_MS = 1500; // o valor salvo volta no próximo estado do app; até lá o campo mostra o que foi digitado
  const id = $props.id();

  let draft = $state(null); // null = mostrando o valor salvo
  let error = $state('');
  let saving = null;
  let settleTimer;
  let alive = true;
  onDestroy(() => { alive = false; clearTimeout(settleTimer); });

  function edit(event) {
    clearTimeout(settleTimer);
    draft = event.currentTarget.value;
    error = '';
  }

  /** Salva o que foi digitado. Resolve false se o valor foi recusado. */
  export function commit() {
    saving ??= save().finally(() => (saving = null));
    return saving;
  }

  async function save() {
    if (draft === null) return true;
    const sent = normalize(draft);
    if (sent === normalize(String(value))) {
      draft = null;
      return true;
    }
    error = validate(sent);
    if (error) return refused(error);
    const typed = draft;
    try {
      await call('settings.set', { key: setting, value: sent });
    } catch (failure) {
      if (draft === typed) error = failure.message;
      return refused(failure.message);
    }
    if (draft === typed) settleTimer = setTimeout(() => (draft = null), SETTLE_MS);
    return true;
  }

  function refused(message) {
    if (!alive) toast(`${label}: ${message}`, 'error'); // a página já foi fechada: não há campo para mostrar o erro
    return false;
  }

  function onKeyDown(event) {
    if (event.key === 'Enter' && !multiline) commit();
    if (event.key === 'Escape') {
      event.preventDefault(); // desfaz, mas não volta de tela
      clearTimeout(settleTimer);
      draft = null;
      error = '';
      event.currentTarget.blur();
    }
  }

  const attributes = $derived({
    id, disabled, spellcheck: false, autocomplete: 'off', class: mono ? 'mono' : 'num',
    'aria-invalid': error ? 'true' : undefined,
    'aria-describedby': [error && `${id}-error`, help && `${id}-help`].filter(Boolean).join(' ') || undefined,
    oninput: edit, onblur: () => commit(), onkeydown: onKeyDown,
  });
</script>

<div class="field">
  <label for={id}>{label}</label>
  {#if help}<p class="help" id="{id}-help">{help}</p>{/if}
  {#if multiline}
    <textarea rows="5" {...attributes} value={draft ?? value}></textarea>
  {:else}
    <input {type} {...attributes} value={draft ?? value} />
  {/if}
  {#if error}
    <p class="error" id="{id}-error" role="alert">
      <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="12" cy="12" r="9" /><path d="M12 7.5v5M12 16.2v.1" /></svg>
      <span>{error}</span>
    </p>
  {/if}
</div>

<style>
  .field { display: grid; gap: 2px; }
  label { font-weight: 500; }
  input, textarea { width: 100%; margin-top: 6px; }
  input[type="number"] { width: 120px; }
  textarea { height: auto; padding: 8px 10px; resize: vertical; }
  .mono { font: 12.5px/1.5 'Cascadia Mono', ui-monospace, monospace; }
  [aria-invalid] { border-color: var(--critical); }
  .error { display: flex; gap: 6px; margin-top: 4px; color: var(--critical-ink); font-size: 12.5px; }
  .error svg { flex: none; margin-top: 2px; }
  .error span { min-width: 0; overflow-wrap: anywhere; }
</style>
