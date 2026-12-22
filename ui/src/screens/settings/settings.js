// O que as páginas de ajustes têm em comum: opções, comandos e o resumo de cada página no índice.
import { run, fire, ask } from '../../state/app.svelte.js';

export const MODES = [ // [valor, título, descrição]; o valor é o BalanceMode do app
  [0, 'Proporcional aos pesos', 'Soma os links conforme o peso de cada um.'],
  [1, 'Menos conexões', 'Prefere o link com menos conexões abertas, levando o peso em conta.'],
  [2, 'Só um link, com reserva', 'Usa o de maior peso. Os outros entram só se ele cair.'],
  [3, 'Menor latência', 'Usa o link com o menor ping. Bom para jogos e chamadas, mas não soma os links.'],
];

export const IPV6_MODES = [ // [valor, título, descrição]; o valor é o Ipv6Mode do app
  [0, 'Automático', 'Usa IPv6 só quando todos os links têm. Senão, tudo vai por IPv4.'],
  [1, 'Sempre', 'Usa IPv6 nos links que têm. Programas que preferem IPv6 ficam só nesses links.'],
  [2, 'Nunca', 'Tudo vai por IPv4. Sites que só têm IPv6 ficam sem conexão.'],
];

const titleOf = (options, value) => options.find(([option]) => option === value)?.[1] ?? '';

export const setSetting = (key, value) => fire('settings.set', { key, value });
export const restartAsAdmin = () => fire('app.restartElevated');

/** Ajustes que mexem na rede do Windows: sem administrador, oferece reiniciar elevado. */
export async function setAdminSetting(key, enabled, reason) {
  try {
    const result = await run('settings.set', { key, value: enabled });
    if (!result?.needsAdmin) return;
    const confirmed = await ask({
      title: 'Reiniciar como administrador?',
      body: `${reason} O app fecha e abre de novo; o Windows vai pedir confirmação.`,
      confirm: 'Reiniciar como administrador',
    });
    if (confirmed) restartAsAdmin();
  } catch {}
}

export const captureFailed = (state) => !!state.capture.error && !state.capture.active && !state.capture.starting;

/** Destinos fixos: guardados separados por vírgula, mostrados um por linha. */
export const pinnedLines = (text) => (text || '').split(/[\s,;]+/).filter(Boolean).join('\n');

// Resumo de cada página no índice: { text, attention }.
// attention: algo ligado que não está funcionando, ou uma versão nova.
const calm = (text) => ({ text, attention: false });
const attention = (text) => ({ text, attention: true });

export function trafficSummary(state) {
  if (state.capture.on && !state.admin) return attention('A captura precisa de administrador');
  if (state.capture.on && captureFailed(state)) return attention('A captura não funcionou');
  const what = state.capture.on ? 'Todos os programas' : state.proxy.system ? 'Navegadores e apps do sistema' : 'Só programas que você configurar';
  return calm(state.proxy.lan ? `${what}, e outros aparelhos` : what);
}

export function distributionSummary(state) {
  return calm(`${titleOf(MODES, state.settings.mode)}, pesos ${state.settings.autoWeights ? 'automáticos' : 'manuais'}`);
}

export function sameLinkSummary(state) {
  const { browserSession, affinity, pinned } = state.settings;
  const count = pinnedLines(pinned).split('\n').filter(Boolean).length;
  const parts = [
    browserSession && 'navegador',
    affinity && 'cada site',
    count > 0 && (count === 1 ? '1 destino da lista' : `${count} destinos da lista`),
  ].filter(Boolean);
  if (!parts.length) return calm('Desligado');
  const text = parts.length === 1 ? parts[0] : `${parts.slice(0, -1).join(', ')} e ${parts.at(-1)}`;
  return calm(text.charAt(0).toUpperCase() + text.slice(1));
}

export function ipv6Summary(state) {
  const title = titleOf(IPV6_MODES, state.settings.ipv6);
  return calm(state.settings.ipv6 !== 0 ? title : `${title}: ${state.settings.ipv6Allowed ? 'em uso' : 'sem uso'} agora`);
}

export function alertsSummary(state) {
  const { autoRoute, notify, notifySound, panelNotify } = state.settings;
  if (autoRoute && !state.admin) return attention('Tirar link caído precisa de administrador');
  if (!notify) return calm(panelNotify ? 'Avisos só no celular' : 'Avisos desligados');
  return calm(`Avisos do Windows${notifySound ? ' com som' : ''}${panelNotify ? ' e no celular' : ''}`);
}

export function applicationSummary(state) {
  if (state.dev) return calm('Início com o Windows, atalhos e desenvolvimento');
  if (state.update.state === 'available') return attention(`Versão ${state.update.latest} disponível`);
  return calm(`Versão ${state.update.current}, início com o Windows e atalhos`);
}
