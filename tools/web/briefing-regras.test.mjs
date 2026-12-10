// O texto do briefing, fora do navegador.
//
//     node --test tools/web/briefing-regras.test.mjs

import { test } from "node:test";
import assert from "node:assert/strict";

const R = await import(new URL("../../app-net/App/web/briefing-regras.js", import.meta.url));

const BRIEFING = {
  projeto: "Portal de Pedidos", posicao_em: "30/10",
  avisos: ["A reunião de 28/10 deste projeto ainda não foi conferida. O briefing vai até 21/10."],
  secoes: [
    { id: "cliente", titulo: "Pendentes — Acme Bebidas", itens: [
      { ref: "r1#i2", texto: "Enviar a base atualizada: Carla, sexta (vencida)" },
      { ref: "r2#i4", texto: "Definir o rateio" }] },
    { id: "nosso", titulo: "Pendentes — Casa", itens: [{ ref: "r2#i5", texto: "Item sem alvo" }] },
    { id: "proxima", titulo: "Próxima reunião", itens: [{ ref: "proxima", texto: "quinta, 05/11" }] },
  ],
};

test("o texto sai no formato da ata, sem os avisos", () => {
  assert.equal(R.markdownDoBriefing(BRIEFING), [
    "**Portal de Pedidos — posição em 30/10**", "",
    "**Pendentes — Acme Bebidas**", "",
    "- Enviar a base atualizada: Carla, sexta (vencida)", "- Definir o rateio", "",
    "**Pendentes — Casa**", "",
    "- Item sem alvo", "",
    "Próxima reunião: quinta, 05/11", "",
  ].join("\n"));
});

test("tirar um item o tira do texto, e a seção que esvazia some com o título", () => {
  const md = R.markdownDoBriefing(BRIEFING, { tirados: new Set(["r2#i5", "r2#i4"]) });
  assert.ok(!md.includes("Definir o rateio"));
  assert.ok(!md.includes("Pendentes — Casa"));
  assert.ok(md.includes("Enviar a base atualizada"));
});

test("a abertura vem antes de tudo, e vazia não deixa linha", () => {
  assert.ok(R.markdownDoBriefing(BRIEFING, { abertura: "Segue a posição para amanhã." })
    .startsWith("Segue a posição para amanhã.\n\n**Portal de Pedidos"));
  assert.ok(R.markdownDoBriefing(BRIEFING, { abertura: "   " }).startsWith("**Portal de Pedidos"));
});

test("o assunto leva o título e a data por extenso", () => {
  assert.equal(R.assuntoDoBriefing("Semanal do Portal", "2026-11-05"), "Briefing — Semanal do Portal — 05/11/2026");
});
