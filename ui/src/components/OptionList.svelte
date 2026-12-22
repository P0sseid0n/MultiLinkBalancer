<script>
  // Escolha única entre poucas opções, todas à vista. options: [[valor, título, descrição]]
  let { name, legend, options, value, onselect } = $props();
</script>

<fieldset>
  <legend class="sr-only">{legend}</legend>
  {#each options as [optionValue, title, description] (optionValue)}
    <label>
      <input type="radio" {name} value={optionValue} checked={value === optionValue} aria-label={title}
        aria-describedby="{name}-{optionValue}" onchange={() => onselect(optionValue)} />
      <span class="title">{title}</span>
      <span class="description" id="{name}-{optionValue}">{description}</span>
    </label>
  {/each}
</fieldset>

<style>
  fieldset { display: grid; gap: 4px; margin: 0; padding: 0; border: 0; min-width: 0; }
  label { display: grid; grid-template-columns: 16px 1fr; gap: 2px 12px; padding: 8px 0; cursor: pointer; }
  input {
    appearance: none; width: 16px; height: 16px; margin: 2px 0 0;
    border: 1.5px solid var(--field-line); border-radius: 50%;
    cursor: pointer; transition: border-color .15s;
  }
  label:hover input:not(:checked) { border-color: var(--ink-2); }
  input:checked { border: 5px solid var(--on); }
  .title { font-weight: 500; }
  .description { grid-column: 2; color: var(--ink-3); font-size: 12.5px; }
  @media (forced-colors: active) { input { appearance: auto; } }
</style>
