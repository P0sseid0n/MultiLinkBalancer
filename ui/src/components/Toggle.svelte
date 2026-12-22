<script>
  // Liga e desliga. O conteúdo (children), se houver, vira um "Saiba mais" abaixo da descrição.
  import MoreInfo from './MoreInfo.svelte';

  let { checked = false, label, description = '', disabled = false, onchange, children } = $props();
  const id = $props.id();
</script>

<div class="toggle">
  <label for={id}>
    <span class="label">{label}</span>
    {#if description}<span class="desc" id="{id}-desc">{description}</span>{/if}
  </label>
  <button {id} role="switch" aria-checked={checked} aria-label={label}
    aria-describedby={description ? `${id}-desc` : undefined} {disabled}
    onclick={() => onchange?.(!checked)}>
    <span class="knob"></span>
  </button>
  {#if children}<div class="more"><MoreInfo about={label}>{@render children()}</MoreInfo></div>{/if}
</div>

<style>
  .toggle { display: grid; grid-template-columns: 1fr auto; column-gap: 20px; align-items: start; }
  button {
    position: relative;
    width: 38px; height: 22px; margin-top: 1px; padding: 0;
    border: 1px solid var(--line); border-radius: 11px;
    background: var(--surface-3); cursor: pointer;
    transition: background-color .18s, border-color .18s;
  }
  /* área de clique maior que o desenho, sem invadir a chave vizinha */
  button::before { content: ""; position: absolute; inset: -9px -8px; }
  button:hover:not(:disabled):not([aria-checked="true"]) { border-color: var(--hover-line); }
  button[aria-checked="true"] { background: var(--on); border-color: var(--on); }
  button:disabled { opacity: .45; cursor: default; }
  .knob {
    position: absolute; top: 2px; left: 2px;
    width: 16px; height: 16px; border-radius: 50%;
    background: var(--ink-2);
    transition: transform .22s var(--ease-out), width .12s;
  }
  button:active:not(:disabled) .knob { width: 19px; }
  button[aria-checked="true"]:active:not(:disabled) .knob { transform: translateX(13px); }
  button[aria-checked="true"] .knob { transform: translateX(16px); background: var(--page); }
  label { cursor: pointer; display: grid; gap: 2px; }
  .label { font-weight: 500; }
  .desc { color: var(--ink-3); font-size: 12.5px; }
  .more { grid-column: 1; }
</style>
