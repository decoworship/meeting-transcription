// As regras da página do projeto, fora do navegador.
//
//     node --test tools/web/projeto-regras.test.mjs

import { test } from "node:test";
import assert from "node:assert/strict";

const R = await import(new URL("../../app-net/App/web/projeto-regras.js", import.meta.url));

const item = (ref, extra = {}) => ({
  ref, reuniao: ref.split("#")[0], tipo: "pendencia", tema: "", texto: `texto ${ref}`, lado: "cliente",
  responsavel: "", prazo: "", prazo_em: null, estado: "aberta", nasceu_em: "2026-10-14T11:30:00",
  fechou_em: null, mencoes: 1, dias_aberta: 16, dias_vencida: null, historia: [], ...extra,
});

const PROJETO = {
  vai_ate: "2026-10-21",
  nao_conferidas: [{ reuniao: "2026-10-28_11-30-00", quando: "2026-10-28T11:30:00", titulo: "Semanal" }],
  perdidas: [],
  itens: [
    item("r2#i4", { texto: "Definir o rateio", nasceu_em: "2026-10-21T11:30:00", dias_aberta: 9 }),
    item("r1#i2", { texto: "Enviar a base atualizada", responsavel: "Carla", prazo: "sexta",
                    prazo_em: "2026-10-23", dias_vencida: 7, mencoes: 2 }),
    item("r2#i5", { texto: "Item sem alvo", lado: "nosso" }),
    item("r1#i3", { texto: "Montar o painel de ruptura", lado: "nosso", estado: "concluida",
                    fechou_em: "2026-10-21T11:30:00" }),
    item("r2#i2", { tipo: "decisao", texto: "Corte de 400 caixas por mês.", estado: "vigente",
                    nasceu_em: "2026-10-21T11:30:00" }),
  ],
};

test("as abertas saem por lado, da mais antiga para a mais nova", () => {
  const a = R.abertasPorLado(PROJETO);
  assert.deepEqual(a.cliente.map((i) => i.ref), ["r1#i2", "r2#i4"]);
  assert.deepEqual(a.nosso.map((i) => i.ref), ["r2#i5"]);
});

test("o rótulo só traz o que existe", () => {
  assert.equal(R.rotuloDoItem(PROJETO.itens[1]),
    "Carla · até sexta (23/10) · vencida há 7 dias · há 16 dias · cobrada em 2 reuniões");
  assert.equal(R.rotuloDoItem(PROJETO.itens[0]), "sem data · há 9 dias");
});

test("a linha do tempo junta decisões e conclusões, da mais nova para a mais antiga", () => {
  assert.deepEqual(R.linhaDoTempo(PROJETO).map((l) => [l.tipo, l.texto]), [
    ["concluida", "Montar o painel de ruptura"],
    ["decisao", "Corte de 400 caixas por mês."],
  ]);
});

test("o aviso diz qual reunião falta e até onde o painel vai", () => {
  assert.equal(R.avisoDoPainel(PROJETO), "A reunião de 28/10 ainda não foi conferida; o painel vai até 21/10.");
  assert.equal(R.avisoDoPainel({ ...PROJETO, nao_conferidas: [] }), null);
});

test("o endereço aguenta barra e acento no nome", () => {
  const e = R.enderecoDoProjeto("A/B Testes", "Operação São Paulo");
  assert.deepEqual(R.lerEndereco(e.slice("#projeto=".length)), { cliente: "A/B Testes", projeto: "Operação São Paulo" });
});

// ── o que o dono pediu ao ver o protótipo (13/11/2026)

test("cada entrada da linha do tempo aponta o item, para abrir o rastreio", () => {
  const l = R.linhaDoTempo(PROJETO);
  assert.deepEqual(l.map((x) => x.ref), ["r1#i3", "r2#i2"]);
});

test("a decisão revista entra na linha do tempo no dia em que foi revista", () => {
  const p = { ...PROJETO, itens: [...PROJETO.itens,
    item("r1#i1", { tipo: "decisao", texto: "Corte de 500 caixas por mês.", estado: "revista",
                    nasceu_em: "2026-10-14T11:30:00", fechou_em: "2026-10-21T11:30:00" })] };
  const tipos = R.linhaDoTempo(p).map((x) => [x.tipo, x.em.slice(0, 10)]);
  assert.deepEqual(tipos, [["concluida", "2026-10-21"], ["decisao", "2026-10-21"], ["revista", "2026-10-21"], ["decisao", "2026-10-14"]]);
});

test("o rastreio diz cada passo em português, com a fala quando há", () => {
  const passo = { em: "2026-10-21T11:30:00", tipo: "revisou", reuniao: "r1", detalhe: "Corte de 500 caixas por mês.", falas: [] };
  assert.equal(R.frasePasso(passo), "Revisou: Corte de 500 caixas por mês.");
  assert.equal(R.frasePasso({ ...passo, tipo: "cobrado", detalhe: "" }), "Cobrada de novo");
  assert.equal(R.frasePasso({ ...passo, tipo: "concluido", reuniao: null, detalhe: "" }), "Concluída, fora de reunião");
});

test("as séries de uma reunião só viram o grupo das avulsas", () => {
  const series = [{ chave: "evento:a", nome: "Semanal", reunioes: 8 }, { chave: "evento:b", nome: "Demo", reunioes: 1 },
                  { chave: "titulo:x", nome: "Alinhamento", reunioes: 1 }];
  assert.deepEqual(R.opcoesDeSerie(series), [
    { chave: "todas", nome: "Todas", reunioes: 10 },
    { chave: "evento:a", nome: "Semanal", reunioes: 8 },
    { chave: "avulsas", nome: "Avulsas", reunioes: 2 },
  ]);
  const itens = [{ serie: "evento:a" }, { serie: "evento:b" }, { serie: null }];
  assert.equal(R.filtrarPorSerie(itens, "evento:a", series).length, 1);
  assert.equal(R.filtrarPorSerie(itens, "avulsas", series).length, 2);
  assert.equal(R.filtrarPorSerie(itens, "todas", series).length, 3);
});

test("a lista de projetos sai das gravações, com as abertas das atas conferidas", () => {
  const g = (nome, cliente, projeto, extra = {}) => ({ nome, cliente, projeto, pendencias: 0, ata_estado: null, ...extra });
  const lista = R.listaDeProjetos([
    g("2026-10-21_11-30-00", "Acme Bebidas", "Portal", { ata_estado: "conferida", pendencias: 2 }),
    g("2026-10-14_11-30-00", "acme bebidas", "PORTAL", { ata_estado: "conferida", pendencias: 1 }),
    g("2026-10-28_11-30-00", "Acme Bebidas", "Portal", { ata_estado: "rascunho", pendencias: 9 }),
    g("2026-09-01_10-00-00", "Zeta", "Rede"),
    g("2026-09-02_10-00-00", null, null),
  ]);
  assert.deepEqual(lista.map((p) => [p.cliente, p.projeto, p.reunioes, p.abertas, p.conferidas, p.ultima]), [
    ["Acme Bebidas", "Portal", 3, 3, 2, "2026-10-28"],
    ["Zeta", "Rede", 1, 0, 0, "2026-09-01"],
  ]);
});

test("o que uma reunião tem no registro, para os avisos de refazer e apagar", () => {
  assert.deepEqual(R.itensDaReuniao(PROJETO, "r2"), { todos: 3, abertas: 2 });
  assert.deepEqual(R.itensDaReuniao(PROJETO, "nada"), { todos: 0, abertas: 0 });
});

test("o resumo do estado que o Claude propôs", () => {
  const estado = { itens: [
    { tipo: "pendente", estado: "aberta" }, { tipo: "pendente", estado: "aberta" },
    { tipo: "pendente", estado: "concluida" }, { tipo: "pendente", estado: "cancelada" },
    { tipo: "resolvido", estado: "vigente" },
  ] };
  assert.equal(R.resumoDoEstadoProposto(estado), "2 abertas, 2 entregues ou canceladas, 1 decisão");
  assert.deepEqual(R.gruposDoEstadoProposto(estado).map(([t, l]) => [t, l.map((x) => x.indice)]),
    [["Abertas", [0, 1]], ["Entregues ou canceladas", [2, 3]], ["Decisões", [4]]]);
});

test("os tipos de reunião que o projeto já usa, para sugerir", () => {
  const g = (cliente, projeto, tipo) => ({ nome: "x", cliente, projeto, tipo_de_reuniao: tipo });
  const gs = [g("Vivo", "Faturamento B2B", "Diária"), g("vivo", "faturamento b2b", "Semanal"), g("Vivo", "Faturamento B2B", "Diária"),
              g("Vivo", "Outro", "Comitê"), g("Vivo", "Faturamento B2B", null)];
  assert.deepEqual(R.tiposDoProjeto(gs, "Vivo", "Faturamento B2B"), ["Diária", "Semanal"]);
  assert.deepEqual(R.tiposDoProjeto(gs, "", ""), []);
});

test("ao juntar, o tipo sugerido é o que o nome da origem tem a mais", () => {
  assert.equal(R.tipoSugeridoNaJuncao("Faturamento B2B semanal", "Faturamento B2B"), "Semanal");
  assert.equal(R.tipoSugeridoNaJuncao("Agentes (Interno)", "Agentes"), "Interno");
  assert.equal(R.tipoSugeridoNaJuncao("RTM Merchan", "Pedido Sugerido"), "RTM Merchan");
  assert.equal(R.tipoSugeridoNaJuncao("faturamento b2b", "Faturamento B2B"), "");
});
