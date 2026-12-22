<script>
  // Ajuste ligado que só funciona como administrador: diz isso e oferece reiniciar.
  import { restartAsAdmin } from './settings.js';
</script>

<div>
  <p>Só funciona com o MultiLink aberto como administrador.</p>
  <button class="btn" onclick={restartAsAdmin}>Reiniciar como administrador</button>
</div>

<style>
  div { display: grid; gap: 12px; justify-items: start; padding: 12px 14px; background: var(--surface); border-radius: var(--radius-m); font-size: 13px; }
</style>
