// As regras da tela de conferência da ata, fora do navegador.
//
//     node --test tools/web/conferencia-regras.test.mjs

import { test } from "node:test";
import assert from "node:assert/strict";

const R = await import(new URL("../../app-net/App/web/conferencia-regras.js", import.meta.url));

const item = (id, tipo, extra = {}) => ({
  id, tipo, tema: "", texto: `texto ${id}`, lado: "", responsavel: "", prazo: "", motivo: "",
  falas: [], avisos: [], revisao: "a_conferir", origem: "modelo", ...extra,
});

const EXEMPLO = {
  escrita_por: "claude", estado: "rascunho", envios: [],
  itens: [
    item("i1", "resolvido", { tema: "Corte de volume", texto: "500 caixas por mês.", revisao: "aprovado" }),
    item("i2", "pendente", { texto: "Margem por cliente", responsavel: "Carla", prazo: "hoje", lado: "cliente" }),
    item("i3", "pendente", { texto: "Lista das lojas novas", prazo: "28/10/2026",
                             avisos: [{ tipo: "prazo", texto: "não foi dito" }] }),
    item("i4", "a_confirmar", { texto: "O cálculo usa a média de três meses" }),
    item("i5", "resolvido", { revisao: "retirado" }),
  ],
};

test("as contagens deixam o retirado de fora", () => {
  assert.deepEqual(R.contagens(EXEMPLO), { itens: 4, vistos: 1, atencao: 2, faltam: 3 });
});

test("o filtro de atenção traz só o que tem aviso ou está a confirmar, e ainda não foi visto", () => {
  assert.deepEqual(R.filtrar(EXEMPLO.itens, "atencao").map((i) => i.id), ["i3", "i4"]);
  assert.deepEqual(R.filtrar(EXEMPLO.itens, "faltam").map((i) => i.id), ["i2", "i3", "i4"]);
  assert.equal(R.filtrar(EXEMPLO.itens, "todos").length, 5);
});

test("os bloqueios são os do núcleo, e o resto vai em bloco", () => {
  assert.deepEqual(R.bloqueios(EXEMPLO), [
    "«Lista das lojas novas» tem aviso e ainda não foi visto",
    "«Lista das lojas novas» está sem lado",
    "«O cálculo usa a média de três meses» ainda está a confirmar",
  ]);
  assert.equal(R.emBloco(EXEMPLO), 1);   // só o i2: sem aviso, não visto
});

test("o topo diz quem escreveu e o que falta", () => {
  assert.equal(R.estadoDoTopo(EXEMPLO),
    "Rascunho · escrito pelo Claude · 4 itens · 1 visto · 2 pedem a sua atenção");
  assert.equal(R.estadoDoTopo({ ...EXEMPLO, escrita_por: "local", estado: "conferida",
    concluida_em: "2026-10-21T12:19:00-03:00" }), "Conferida em 21/10 · 4 itens");
  assert.equal(R.estadoDoTopo({ ...EXEMPLO, estado: "conferida", concluida_em: "2026-10-21T12:19:00-03:00",
    envios: [{ em: "2026-10-21T14:02:00-03:00", modo: "manual" }] }), "Enviada em 21/10 · 4 itens");
});

test("a linha do item é a do ata.md", () => {
  const nomes = { cliente: "Acme Bebidas", casa: "Casa" };
  assert.equal(R.linhaDoItem(EXEMPLO.itens[0], nomes), "Corte de volume: 500 caixas por mês.");
  assert.equal(R.linhaDoItem(EXEMPLO.itens[1], nomes), "Margem por cliente: Carla, hoje");
  assert.equal(R.linhaDoItem(EXEMPLO.itens[2], nomes), "Lista das lojas novas");   // prazo com aviso, não visto
  assert.equal(R.linhaDoItem({ ...EXEMPLO.itens[2], lado: "nosso", revisao: "aprovado" }, nomes),
    "Lista das lojas novas: Casa, 28/10/2026");
  assert.equal(R.linhaDoItem(EXEMPLO.itens[3], nomes), "Confirmar: O cálculo usa a média de três meses");
});

test("a fala longa é cortada na palavra, e a curta não", () => {
  const longa = "palavra ".repeat(100).trim();
  const r = R.resumoDaFala(longa, 280);
  assert.equal(r.cortado, true);
  assert.ok(r.texto.length <= 281 && r.texto.endsWith("…") && !r.texto.endsWith(" …"));
  assert.deepEqual(R.resumoDaFala("curta"), { texto: "curta", cortado: false });
});

test("os minutos saem do começo e do fim, ou não saem", () => {
  assert.equal(R.minutosDaConferencia({ comecou_em: "2026-10-21T12:15:00-03:00",
    concluida_em: "2026-10-21T12:19:30-03:00" }), 4.5);
  assert.equal(R.minutosDaConferencia({ comecou_em: "2026-10-21T12:15:00-03:00" }), null);
});

test("a abertura sem prova precisa ser vista antes de concluir", () => {
  const com = { ...EXEMPLO, abertura: "A rodada ficou com 312 lojas.", abertura_revisao: "a_conferir" };
  assert.equal(R.bloqueios(com)[0], "A abertura ainda não foi vista");
  assert.equal(R.aberturaPedeAtencao(com), true);
  assert.equal(R.aberturaPedeAtencao({ ...com, abertura_revisao: "aprovado" }), false);
  assert.equal(R.aberturaPedeAtencao({ ...EXEMPLO, abertura: "" }), false);
  assert.ok(!R.bloqueios({ ...com, abertura_revisao: "corrigido" }).includes("A abertura ainda não foi vista"));
});

test("a abertura não vista conta entre os que pedem atenção", () => {
  const com = { ...EXEMPLO, abertura: "A rodada ficou com 312 lojas.", abertura_revisao: "a_conferir" };
  assert.equal(R.contagens(com).atencao, 3);
  assert.equal(R.contagens({ ...com, abertura_revisao: "aprovado" }).atencao, 2);
});

test("a ligação diz o que parece fazer, e depois de confirmada diz o que faz", () => {
  const liga = { reuniao: "2026-10-14_11-30-00", item: "i2", como: "fecha", confirmada: false,
                 texto_do_alvo: "Enviar a base atualizada" };
  assert.equal(R.fraseDaLigacao(liga), "parece fechar: «Enviar a base atualizada», de 14/10");
  assert.equal(R.fraseDaLigacao({ ...liga, como: "continua", confirmada: true }),
    "continua: «Enviar a base atualizada», de 14/10");
});

test("a data do prazo sai com o dia da semana", () => {
  assert.equal(R.dataPorExtenso("2026-10-23"), "23/10 (sexta)");
});
