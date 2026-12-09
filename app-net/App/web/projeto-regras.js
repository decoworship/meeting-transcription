// As regras da página do projeto e da lista de projetos, sem DOM
// (projetos.js desenha).
//
//     node --test tools/web/projeto-regras.test.mjs
//
// O painel chega pronto do núcleo (Nucleo/Projeto/ProjetoParaTela.cs): itens com
// os dias já contados, a história de cada um, as séries. Aqui só se agrupa,
// filtra e escreve.

import { estadoDe, quandoDoBriefing } from "./reunioes-regras.js";

const dm = (iso) => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}` : "");
const semAcento = (t) => (t || "").normalize("NFD").replace(/[̀-ͯ]/g, "").toLowerCase().trim();
const chave = (t) => semAcento(t).replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "") || "sem-nome";

/** As pendências abertas por lado, das mais antigas para as mais novas. */
export function abertasPorLado(projeto) {
  const abertas = (projeto.itens || [])
    .filter((i) => i.tipo === "pendencia" && i.estado === "aberta")
    .sort((a, b) => a.nasceu_em.localeCompare(b.nasceu_em));
  return {
    cliente: abertas.filter((i) => i.lado === "cliente"),
    nosso: abertas.filter((i) => i.lado === "nosso"),
    semLado: abertas.filter((i) => i.lado !== "cliente" && i.lado !== "nosso"),
  };
}

const plural = (n, um, varios) => `${n} ${n === 1 ? um : varios}`;

/** "Carla · até sexta (23/10) · vencida há 7 dias · há 16 dias · cobrada em 2 reuniões" — só o que existe. */
export function rotuloDoItem(item) {
  const partes = [];
  if (item.responsavel) partes.push(item.responsavel);
  if (item.prazo_em) partes.push(item.prazo ? `até ${item.prazo} (${dm(item.prazo_em)})` : `até ${dm(item.prazo_em)}`);
  else partes.push(item.prazo ? `${item.prazo}, sem data` : "sem data");
  if (item.dias_vencida != null) partes.push(`vencida há ${plural(item.dias_vencida, "dia", "dias")}`);
  partes.push(`há ${plural(item.dias_aberta, "dia", "dias")}`);
  if (item.mencoes > 1) partes.push(`cobrada em ${item.mencoes} reuniões`);
  return partes.join(" · ");
}

const ORDEM = { concluida: 0, decisao: 1, revista: 2 };

/**
 * Decisões e entregas por data, da mais nova para a mais antiga. Cada entrada
 * leva o `ref` do item, para abrir o rastreio dele.
 */
export function linhaDoTempo(projeto) {
  const l = [];
  for (const i of projeto.itens || []) {
    if (i.tipo === "decisao") {
      l.push({ em: i.nasceu_em, tipo: "decisao", texto: i.texto, tema: i.tema, reuniao: i.reuniao, ref: i.ref });
      if (i.estado === "revista" && i.fechou_em)
        l.push({ em: i.fechou_em, tipo: "revista", texto: i.texto, tema: i.tema, reuniao: i.reuniao, ref: i.ref });
    } else if (i.estado === "concluida" && i.fechou_em) {
      l.push({ em: i.fechou_em, tipo: "concluida", texto: i.texto, reuniao: i.reuniao, ref: i.ref });
    }
  }
  return l.sort((a, b) => b.em.localeCompare(a.em) || ORDEM[a.tipo] - ORDEM[b.tipo]);
}

/** "A reunião de 28/10 ainda não foi conferida; o painel vai até 21/10.", ou nulo. */
export function avisoDoPainel(projeto) {
  const faltam = projeto.nao_conferidas || [];
  if (faltam.length === 0) return null;
  const dias = faltam.map((r) => dm(r.quando));
  const quais = dias.length === 1 ? `A reunião de ${dias[0]} ainda não foi conferida`
    : `As reuniões de ${dias.slice(0, -1).join(", ")} e ${dias[dias.length - 1]} ainda não foram conferidas`;
  return projeto.vai_ate ? `${quais}; o painel vai até ${dm(projeto.vai_ate)}.` : `${quais}; o painel ainda está vazio.`;
}

export const enderecoDoProjeto = (cliente, projeto) =>
  "#projeto=" + encodeURIComponent(cliente || "") + "/" + encodeURIComponent(projeto || "");

export function lerEndereco(arg) {
  const [c, p] = (arg || "").split("/");
  return { cliente: decodeURIComponent(c || ""), projeto: decodeURIComponent(p || "") };
}

const FRASE = {
  criado: "Criada", cobrado: "Cobrada de novo", concluido: "Concluída", cancelado: "Cancelada",
  reaberto: "Reaberta", prazo: "Prazo", responsavel: "Responsável", revista: "Revista", revisou: "Revisou",
  nota: "Nota interna",
};
const FORA = new Set(["concluido", "cancelado", "reaberto", "prazo", "responsavel"]);

/** Um passo da história, em português. */
export function frasePasso(p) {
  let f = FRASE[p.tipo] || p.tipo;
  if (p.detalhe && p.tipo !== "criado" && p.tipo !== "cobrado" && p.tipo !== "concluido") f += `: ${p.detalhe}`;
  if (!p.reuniao && FORA.has(p.tipo)) f += ", fora de reunião";
  return f;
}

/** O filtro de série: "Todas", as séries de mais de uma reunião, e as de uma só juntas em "Avulsas". */
export function opcoesDeSerie(series) {
  const s = series || [];
  const varias = s.filter((x) => x.reunioes > 1);
  const avulsas = s.filter((x) => x.reunioes <= 1).reduce((n, x) => n + x.reunioes, 0);
  const total = s.reduce((n, x) => n + x.reunioes, 0);
  const opcoes = [{ chave: "todas", nome: "Todas", reunioes: total }, ...varias.map((x) => ({ ...x }))];
  if (avulsas > 0) opcoes.push({ chave: "avulsas", nome: "Avulsas", reunioes: avulsas });
  return opcoes;
}

/** Os itens da série escolhida; "avulsas" inclui os de reunião avulsa e os acrescentados à mão. */
export function filtrarPorSerie(itens, escolhida, series) {
  if (!escolhida || escolhida === "todas") return itens.slice();
  if (escolhida === "avulsas") {
    const varias = new Set((series || []).filter((x) => x.reunioes > 1).map((x) => x.chave));
    return itens.filter((i) => !i.serie || !varias.has(i.serie));
  }
  return itens.filter((i) => i.serie === escolhida);
}

/**
 * Os projetos, da lista de gravações: o mesmo par sem acento e sem caixa é um
 * projeto só. As abertas somam o que nasceu nas atas conferidas — o rascunho
 * não conta, porque não alimenta o registro.
 */
export function listaDeProjetos(gravacoes) {
  const porChave = new Map();
  const ordenadas = (gravacoes || []).slice().sort((a, b) => a.nome.localeCompare(b.nome));
  for (const g of ordenadas) {
    if (!g.cliente && !g.projeto) continue;
    const k = chave(g.cliente) + "--" + chave(g.projeto);
    const p = porChave.get(k) || { cliente: "", projeto: "", reunioes: 0, abertas: 0, conferidas: 0, ultima: "" };
    p.cliente = g.cliente || "";
    p.projeto = g.projeto || "";
    p.reunioes += 1;
    p.ultima = g.nome.slice(0, 10);
    if (g.ata_estado === "conferida") {
      p.conferidas += 1;
      p.abertas += g.pendencias || 0;
    }
    porChave.set(k, p);
  }
  return [...porChave.values()].sort((a, b) => b.ultima.localeCompare(a.ultima));
}

/** Quantos itens do registro nasceram numa reunião, e quantos deles são pendências abertas. */
export function itensDaReuniao(projeto, reuniao) {
  const dela = (projeto.itens || []).filter((i) => i.reuniao === reuniao);
  return { todos: dela.length, abertas: dela.filter((i) => i.tipo === "pendencia" && i.estado === "aberta").length };
}

/**
 * O que a reunião tem no registro do projeto dela, perguntado ao núcleo. Nunca
 * rejeita: sem projeto, ou sem resposta, é zero — o aviso é um conforto.
 */
export async function noRegistro(pedir, g) {
  if (!g.cliente || !g.projeto) return { todos: 0, abertas: 0 };
  try {
    const { painel } = await pedir("projeto", { cliente: g.cliente, projeto: g.projeto });
    return itensDaReuniao(painel, g.nome);
  } catch {
    return { todos: 0, abertas: 0 };
  }
}

// ── o estado que o Claude propôs para um projeto em andamento

/** "2 abertas, 2 entregues ou canceladas, 1 decisão" — só o que existe. */
export function resumoDoEstadoProposto(estado) {
  const g = gruposDoEstadoProposto(estado);
  const n = (titulo) => g.find(([t]) => t === titulo)?.[1].length || 0;
  const partes = [];
  if (n("Abertas")) partes.push(n("Abertas") === 1 ? "1 aberta" : `${n("Abertas")} abertas`);
  if (n("Entregues ou canceladas")) partes.push(`${n("Entregues ou canceladas")} entregue${n("Entregues ou canceladas") > 1 ? "s" : ""} ou cancelada${n("Entregues ou canceladas") > 1 ? "s" : ""}`);
  if (n("Decisões")) partes.push(n("Decisões") === 1 ? "1 decisão" : `${n("Decisões")} decisões`);
  return partes.join(", ");
}

/** Os itens propostos em três grupos, cada um com a posição na proposta (`indice`), que é como se aceitam. */
export function gruposDoEstadoProposto(estado) {
  const itens = (estado?.itens || []).map((x, indice) => ({ ...x, indice }));
  return [
    ["Abertas", itens.filter((x) => x.tipo === "pendente" && x.estado === "aberta")],
    ["Entregues ou canceladas", itens.filter((x) => x.tipo === "pendente" && x.estado !== "aberta")],
    ["Decisões", itens.filter((x) => x.tipo === "resolvido")],
  ].filter(([, l]) => l.length > 0);
}

/** Os tipos de reunião já usados no projeto, do mais usado para o menos — as sugestões do campo. */
export function tiposDoProjeto(gravacoes, cliente, projeto) {
  if (!cliente && !projeto) return [];
  const k = chave(cliente) + "--" + chave(projeto);
  const conta = new Map();
  for (const g of gravacoes || []) {
    if (!g.tipo_de_reuniao || chave(g.cliente) + "--" + chave(g.projeto) !== k) continue;
    conta.set(g.tipo_de_reuniao, (conta.get(g.tipo_de_reuniao) || 0) + 1);
  }
  return [...conta.entries()].sort((a, b) => b[1] - a[1]).map(([t]) => t);
}

/**
 * O tipo sugerido ao juntar um projeto em outro: o que o nome da origem tem a
 * mais ("Faturamento B2B semanal" em "Faturamento B2B" → "Semanal"); sem nada em
 * comum, o nome inteiro da origem.
 */
export function tipoSugeridoNaJuncao(origem, destino) {
  const o = (origem || "").trim();
  if (semAcento(o) === semAcento(destino)) return "";
  const resto = semAcento(o).startsWith(semAcento(destino)) ? o.slice((destino || "").trim().length) : o;
  const limpo = resto.replace(/^[\s\-–—:·]+|[\s\-–—:·]+$/g, "").replace(/^\((.*)\)$/, "$1").trim();
  return limpo ? limpo[0].toUpperCase() + limpo.slice(1) : o;
}

// ── o painel: a lista agrupada pelo que precisa de você (spec §5.6)

const DIA_EM_MS = 24 * 3600 * 1000;
const TITULO_DO_GRUPO = { precisa: "Precisa de você", "em-dia": "Em dia", "sem-reuniao": "Sem reunião marcada" };

/**
 * Os projetos em três grupos, do que mais pede você ao que não pede nada.
 *
 * `resumo` é a resposta de `painel-de-projetos` ({ agenda, projetos }) ou nulo
 * enquanto ela não chegou. **O que não se sabe não vira afirmação**: com a agenda
 * "desconectada", "falhou" ou ainda sem resposta, a próxima reunião é "—", o
 * critério de menos de 24 h não conta e não existe o grupo "Sem reunião marcada"
 * — um projeto sem reunião só é "sem reunião marcada" se a agenda disse que não há.
 *
 * Só vencida, ata a conferir e reunião em menos de 24 h puxam para "Precisa de
 * você". "Não transcrita" e "ata desatualizada" só avisam: viram texto em
 * `atencao`, vindos de `estadoDe` da última reunião do projeto.
 */
export function painelDeProjetos(gravacoes, resumo, agora = new Date()) {
  const comAgenda = resumo?.agenda === "ok";
  const doNucleo = new Map();
  for (const x of resumo?.projetos || []) doNucleo.set(chave(x.cliente) + "--" + chave(x.projeto), x);

  // A última gravação de cada projeto: é ela que diz se falta transcrever ou conferir.
  const ultimas = new Map();
  for (const g of gravacoes || []) {
    if (!g.cliente && !g.projeto) continue;
    const k = chave(g.cliente) + "--" + chave(g.projeto);
    if (!ultimas.has(k) || g.nome > ultimas.get(k).nome) ultimas.set(k, g);
  }

  // Projetos criados em Ajustes e ainda sem reunião só existem para o núcleo.
  const base = new Map(listaDeProjetos(gravacoes).map((p) => [chave(p.cliente) + "--" + chave(p.projeto), p]));
  for (const [k, x] of doNucleo)
    if (!base.has(k)) base.set(k, { cliente: x.cliente, projeto: x.projeto, ultima: "" });

  const linhas = [];
  for (const [k, p] of base) {
    const n = doNucleo.get(k);
    const ultimaGravacao = ultimas.get(k);
    const estado = ultimaGravacao ? estadoDe(ultimaGravacao).chave : null;
    const quando = comAgenda && n?.proxima ? new Date(n.proxima) : null;
    const proximaValida = quando && !Number.isNaN(quando.getTime()) ? quando : null;

    const atencao = [];
    const vencidas = n?.vencidas || 0;
    if (vencidas > 0) atencao.push(plural(vencidas, "vencida", "vencidas"));
    if (estado === "ata-a-conferir") atencao.push("ata a conferir");
    if (estado === "nao-transcrita") atencao.push("não transcrita");
    if (estado === "ata-velha") atencao.push("ata desatualizada");

    const emBreve = proximaValida && proximaValida.getTime() - agora.getTime() < DIA_EM_MS;
    const precisa = vencidas > 0 || estado === "ata-a-conferir" || Boolean(emBreve);
    const grupo = precisa ? "precisa" : comAgenda && !proximaValida ? "sem-reuniao" : "em-dia";
    const abertas = n && (n.abertas_cliente || n.abertas_nossas) ? `${n.abertas_cliente} · ${n.abertas_nossas}` : "";

    linhas.push({
      grupo, quando: proximaValida, ultimaIso: p.ultima || "",
      linha: {
        cliente: p.cliente, projeto: p.projeto,
        proxima: proximaValida ? quandoDoBriefing(proximaValida.toISOString(), agora) : "—",
        abertas, atencao, ultima: p.ultima ? dm(p.ultima) : "—",
      },
    });
  }

  // Quem tem reunião mais cedo vem antes; sem reunião, a última mais recente.
  const cedo = (a, b) => (a.quando && b.quando ? a.quando - b.quando : a.quando ? -1 : b.quando ? 1 : 0);
  linhas.sort((a, b) => cedo(a, b) || b.ultimaIso.localeCompare(a.ultimaIso)
    || (a.linha.cliente + a.linha.projeto).localeCompare(b.linha.cliente + b.linha.projeto));

  const grupos = ["precisa", "em-dia", "sem-reuniao"]
    .map((id) => ({ id, titulo: TITULO_DO_GRUPO[id], linhas: linhas.filter((l) => l.grupo === id).map((l) => l.linha) }))
    .filter((g) => g.linhas.length > 0);

  const precisam = grupos.find((g) => g.id === "precisa")?.linhas.length || 0;
  const quem = precisam === 0 ? "nenhum precisa de você" : precisam === 1 ? "1 precisa de você" : `${precisam} precisam de você`;
  const primeiro = comAgenda ? `${linhas.filter((l) => l.quando).length} com reunião`
    : plural(linhas.length, "projeto", "projetos");
  return { cabecalho: `${primeiro} · ${quem}`, grupos };
}
