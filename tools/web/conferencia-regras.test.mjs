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

// A conferência um item por vez: a ordem é a do mapa, e o retirado fica no lugar dele.
const SEQ = {
  abertura: "Reunião sobre o corte de volume.", abertura_revisao: "aprovado",
  itens: [
    item("p1", "pendente"),
    item("r1", "resolvido", { revisao: "aprovado" }),
    item("p2", "pendente", { revisao: "retirado" }),
    item("a1", "a_confirmar"),
    item("r2", "resolvido"),
    item("p3", "pendente", { revisao: "editado" }),
  ],
};

test("a sequência põe a abertura primeiro e agrupa na ordem do mapa", () => {
  assert.deepEqual(R.sequencia(SEQ), ["abertura", "r1", "r2", "p1", "p2", "p3", "a1"]);
  assert.deepEqual(R.sequencia({ ...SEQ, abertura: "  " }), ["r1", "r2", "p1", "p2", "p3", "a1"]);
});

test("o mapa conta vistos e total por grupo, e só mostra a confirmar quando há item", () => {
  const mapa = R.mapaDaConferencia(SEQ);
  assert.deepEqual(mapa.map((g) => [g.tipo, g.titulo, g.vistos, g.total]),
    [["resolvido", "Resolvidos", 1, 2], ["pendente", "Pendentes", 2, 3], ["a_confirmar", "A confirmar", 0, 1]]);
  assert.deepEqual(mapa[1].itens.map((i) => [i.id, i.visto, i.fora]),
    [["p1", false, false], ["p2", true, true], ["p3", true, false]]);
  const sem = R.mapaDaConferencia({ ...SEQ, itens: SEQ.itens.filter((i) => i.tipo !== "a_confirmar") });
  assert.deepEqual(sem.map((g) => g.tipo), ["resolvido", "pendente"]);
});

test("o mapa corta o texto em 60 caracteres com reticências", () => {
  const longo = "x".repeat(70);
  const g = R.mapaDaConferencia({ itens: [item("l", "pendente", { texto: longo }), item("c", "pendente")] })[0];
  assert.equal(g.itens[0].texto, "x".repeat(60) + "…");
  assert.equal(g.itens[1].texto, "texto c");
});

test("primeiroAVer pula a abertura aprovada e o retirado, e volta ao começo se tudo foi visto", () => {
  assert.equal(R.primeiroAVer(SEQ), "r2");
  assert.equal(R.primeiroAVer({ ...SEQ, abertura_revisao: "a_conferir" }), "abertura");
  const tudo = { ...SEQ, itens: SEQ.itens.map((i) => ({ ...i, revisao: "aprovado" })) };
  assert.equal(R.primeiroAVer(tudo), "abertura");
  assert.equal(R.primeiroAVer({ ...tudo, abertura: "" }), "r1");
  assert.equal(R.primeiroAVer({ itens: [], abertura: "" }), null);
});

test("vizinho anda pela sequência e devolve null fora dela", () => {
  assert.equal(R.vizinho(SEQ, "r1", +1), "r2");
  assert.equal(R.vizinho(SEQ, "r1", -1), "abertura");
  assert.equal(R.vizinho(SEQ, "abertura", -1), null);
  assert.equal(R.vizinho(SEQ, "a1", +1), null);
  assert.equal(R.vizinho(SEQ, "nenhum", +1), null);
});

test("o andamento da sequência conta a abertura vista e o retirado como vistos", () => {
  assert.deepEqual(R.andamentoDaSequencia(SEQ), { total: 7, vistos: 4 });
  assert.deepEqual(R.andamentoDaSequencia({ ...SEQ, abertura_revisao: "a_conferir" }), { total: 7, vistos: 3 });
  assert.deepEqual(R.andamentoDaSequencia({ itens: [], abertura: "" }), { total: 0, vistos: 0 });
});

test("andar pela sequência pula o retirado", () => {
  assert.equal(R.vizinhoSemRetirado(SEQ, "p1", +1), "p3");
  assert.equal(R.vizinhoSemRetirado(SEQ, "p3", -1), "p1");
  assert.equal(R.vizinhoSemRetirado(SEQ, "r1", -1), "abertura");
  assert.equal(R.vizinhoSemRetirado(SEQ, "a1", +1), null);
  const tudoFora = { abertura: "", itens: [item("x", "pendente"), item("y", "pendente", { revisao: "retirado" })] };
  assert.equal(R.vizinhoSemRetirado(tudoFora, "x", +1), null);
});
