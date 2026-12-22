<script>
  // Explicação longa, fechada até a pessoa pedir.
  let { about, children } = $props();
</script>

<details>
  <summary>Saiba mais<span class="sr-only"> sobre {about}</span></summary>
  <p>{@render children()}</p>
</details>

<style>
  details { font-size: 12.5px; }
  summary {
    position: relative; width: fit-content; padding: 4px 0; list-style: none; cursor: pointer;
    color: var(--ink-2); text-decoration: underline; text-decoration-color: var(--field-line); text-underline-offset: 3px;
    border-radius: var(--radius-s); transition: color .15s;
  }
  summary::-webkit-details-marker { display: none; }
  summary:hover { color: var(--ink); }
  p { padding: 4px 0; color: var(--ink-2); }
</style>
