// O texto do briefing, sem DOM (projetos.js desenha o painel).
//
//     node --test tools/web/briefing-regras.test.mjs
//
// O conteúdo chega pronto do núcleo (Nucleo/Projeto/Briefing.cs). Aqui só se
// escreve o Markdown no formato da ata de formalização — o mesmo que o Copiar
// passa por htmlParaEmail — e se tira o que a pessoa desmarcou. Os avisos nunca
// entram: eles são para quem manda, e não para quem recebe.

/**
 * O Markdown do briefing. `tirados` são as refs que a pessoa desmarcou só para
 * este texto; a seção que esvazia some com o título.
 */
export function markdownDoBriefing(briefing, { tirados = new Set(), abertura = "" } = {}) {
  const linhas = [];
  if (abertura.trim()) linhas.push(abertura.trim(), "");
  linhas.push(`**${briefing.projeto} — posição em ${briefing.posicao_em}**`, "");
  for (const s of briefing.secoes || []) {
    const itens = s.itens.filter((i) => !tirados.has(i.ref));
    if (itens.length === 0) continue;
    if (s.id === "proxima") {
      linhas.push(`Próxima reunião: ${itens[0].texto}`, "");
      continue;
    }
    linhas.push(`**${s.titulo}**`, "", ...itens.map((i) => `- ${i.texto}`), "");
  }
  return linhas.join("\n");
}

/** "Briefing — Semanal do Portal — 05/11/2026". */
export function assuntoDoBriefing(titulo, dataIso) {
  const [a, m, d] = (dataIso || "").slice(0, 10).split("-");
  return `Briefing — ${titulo} — ${d}/${m}/${a}`;
}
