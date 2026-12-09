// As regras da tela de conferência da ata, sem DOM (conferencia.js desenha).
//
//     node --test tools/web/conferencia-regras.test.mjs
//
// O registro é o conferencia.json, com os nomes de Nucleo/Atas/Conferencia.cs.
// O que decide a ata mora no núcleo; aqui se repete só o que a tela precisa
// mostrar antes de perguntar a ele — a linha do item e os bloqueios —, e os
// testes amarram as duas versões às mesmas frases.

/** Os grupos da tela, na ordem. */
export const GRUPOS = [
  ["resolvido", "Resolvidos"],
  ["pendente", "Pendentes"],
  ["a_confirmar", "A confirmar"],
];

export const visto = (item) => item.revisao !== "a_conferir";

export const fora = (item) => item.revisao === "retirado";

/** Não visto, e com aviso ou a confirmar: o que a pessoa precisa olhar um a um. */
export const pedeAtencao = (item) =>
  !fora(item) && !visto(item) && ((item.avisos || []).length > 0 || item.tipo === "a_confirmar");

const dentro = (c) => (c.itens || []).filter((i) => !fora(i));

/**
 * A abertura vai ao cliente e não cita fala: tem texto e ninguém a viu.
 * Registro antigo, sem `abertura_revisao`, conta como não vista.
 */
export const aberturaPedeAtencao = (c) =>
  !!(c.abertura || "").trim() && (c.abertura_revisao || "a_conferir") === "a_conferir";

/** As contagens do topo e dos filtros, sobre os itens que não foram tirados. */
export function contagens(c) {
  const itens = dentro(c);
  return {
    itens: itens.length,
    vistos: itens.filter(visto).length,
    // A abertura não é item, mas pede o mesmo olho: entra na conta, e o cartão
    // dela fica no topo em qualquer filtro.
    atencao: itens.filter(pedeAtencao).length + (aberturaPedeAtencao(c) ? 1 : 0),
    faltam: itens.filter((i) => !visto(i)).length,
  };
}

/** `filtro`: "todos" | "atencao" | "faltam". Os retirados só aparecem em "todos". */
export function filtrar(itens, filtro) {
  if (filtro === "atencao") return itens.filter(pedeAtencao);
  if (filtro === "faltam") return itens.filter((i) => !fora(i) && !visto(i));
  return itens.slice();
}

/** O que impede concluir — as mesmas frases de RevisaoDaAta.Bloqueios. */
export function bloqueios(c) {
  const frases = [];
  if (aberturaPedeAtencao(c)) frases.push("A abertura ainda não foi vista");
  for (const i of dentro(c)) {
    if (i.tipo === "a_confirmar") frases.push(`«${i.texto}» ainda está a confirmar`);
    if (!visto(i) && (i.avisos || []).length > 0) frases.push(`«${i.texto}» tem aviso e ainda não foi visto`);
    if (i.tipo === "pendente" && !(i.lado || "").trim()) frases.push(`«${i.texto}» está sem lado`);
  }
  return frases;
}

/** Quantos itens o Concluir aprova de uma vez: os não vistos que não pedem atenção. */
export function emBloco(c) {
  return dentro(c).filter((i) => !visto(i) && !pedeAtencao(i)).length;
}

const plural = (n, um, varios) => `${n} ${n === 1 ? um : varios}`;

/** "2026-10-21T12:19:00-03:00" → "21/10", lido do texto: o fuso de quem roda não entra. */
function diaMes(iso) {
  const m = /^(\d{4})-(\d{2})-(\d{2})/.exec(iso || "");
  return m ? `${m[3]}/${m[2]}` : "";
}

/** A frase do topo. */
export function estadoDoTopo(c) {
  const n = contagens(c);
  const itens = plural(n.itens, "item", "itens");
  const envios = c.envios || [];
  if (envios.length > 0) return `Enviada em ${diaMes(envios[envios.length - 1].em)} · ${itens}`;
  if (c.estado === "conferida") return `Conferida em ${diaMes(c.concluida_em)} · ${itens}`;
  const quem = c.escrita_por === "claude" ? "escrito pelo Claude" : "escrito pelo modelo local";
  const partes = ["Rascunho", quem, itens, plural(n.vistos, "visto", "vistos")];
  if (n.atencao > 0) partes.push(n.atencao === 1 ? "1 pede a sua atenção" : `${n.atencao} pedem a sua atenção`);
  return partes.join(" · ");
}

/**
 * O item como vai sair no ata.md — a mesma regra de Conferencia.ParaAta.
 * `nomes = { cliente, casa }`: como a ata chama o lado quando não há nome.
 */
export function linhaDoItem(item, nomes = {}) {
  const texto = (item.texto || "").trim();
  if (item.tipo === "a_confirmar") return `Confirmar: ${texto}`;
  if (item.tipo === "resolvido") {
    const tema = (item.tema || "").trim().replace(/:+$/, "");
    return tema ? `${tema}: ${texto}` : texto;
  }
  let resp = (item.responsavel || "").trim();
  if (!resp) resp = ((item.lado === "cliente" ? nomes.cliente : item.lado === "nosso" ? nomes.casa : "") || "").trim();
  const prazoSemConferir = !visto(item) && (item.avisos || []).some((a) => a.tipo === "prazo");
  const prazo = prazoSemConferir ? "" : (item.prazo || "").trim();
  const quem = [resp, prazo].filter((x) => x).join(", ");
  return quem ? `${texto}: ${quem}` : texto;
}

/**
 * A fala longa cortada na palavra — uma pessoa falando sozinha vira um turno de
 * dez minutos. O registro guarda inteira; a tela mostra o começo.
 */
export function resumoDaFala(texto, limite = 280) {
  const t = (texto || "").trim();
  if (t.length <= limite) return { texto: t, cortado: false };
  let corte = t.slice(0, limite);
  const espaco = corte.lastIndexOf(" ");
  if (espaco > 0) corte = corte.slice(0, espaco);
  return { texto: corte.trimEnd() + "…", cortado: true };
}

/** Quanto a conferência levou, em minutos, ou nulo sem começo ou sem fim. */
export function minutosDaConferencia(c) {
  if (!c.comecou_em || !c.concluida_em) return null;
  const ms = Date.parse(c.concluida_em) - Date.parse(c.comecou_em);
  return Number.isFinite(ms) ? ms / 60000 : null;
}

// ── o passo 2: a ligação com o projeto e a data do prazo

const VERBO = { continua: ["parece continuar", "continua"], fecha: ["parece fechar", "fecha"], revisa: ["parece rever", "revê"] };

/**
 * "parece fechar: «Enviar a base atualizada», de 14/10" — e, confirmada, sem o
 * "parece". A data sai do id da reunião do item ligado (AAAA-MM-DD_…).
 */
export function fraseDaLigacao(liga) {
  const [proposta, confirmada] = VERBO[liga.como] || VERBO.continua;
  const id = liga.reuniao || "";
  const de = /^\d{4}-\d{2}-\d{2}/.test(id) ? `, de ${id.slice(8, 10)}/${id.slice(5, 7)}` : "";
  return `${liga.confirmada ? confirmada : proposta}: «${liga.texto_do_alvo || liga.item}»${de}`;
}

const SEMANA = ["domingo", "segunda", "terça", "quarta", "quinta", "sexta", "sábado"];

/** "2026-10-23" → "23/10 (sexta)", pelo calendário e não pelo fuso de quem roda. */
export function dataPorExtenso(iso) {
  const [a, m, d] = (iso || "").split("-").map(Number);
  if (!a || !m || !d) return iso || "";
  const dia = new Date(Date.UTC(a, m - 1, d)).getUTCDay();
  return `${String(d).padStart(2, "0")}/${String(m).padStart(2, "0")} (${SEMANA[dia]})`;
}

// ---- A conferência um item por vez ------------------------------------------

/**
 * Os ids na ordem do mapa lateral: a abertura primeiro (se tem texto), depois
 * os grupos na ordem dos GRUPOS e, dentro de cada um, a ordem de `c.itens`.
 * O retirado fica no lugar dele — a tela é que decide pulá-lo.
 */
export function sequencia(c) {
  const ids = [];
  if ((c.abertura || "").trim()) ids.push("abertura");
  for (const [tipo] of GRUPOS)
    for (const i of c.itens || []) if (i.tipo === tipo) ids.push(i.id);
  return ids;
}

const NO_MAPA = 60;
const cortar = (t) => (t.length > NO_MAPA ? t.slice(0, NO_MAPA) + "…" : t);

/** Um grupo por tipo, na ordem dos GRUPOS; o vazio não aparece. O retirado conta como visto. */
export function mapaDaConferencia(c) {
  return GRUPOS.map(([tipo, titulo]) => {
    const itens = (c.itens || []).filter((i) => i.tipo === tipo);
    return {
      tipo, titulo, total: itens.length, vistos: itens.filter(visto).length,
      itens: itens.map((i) => ({ id: i.id, texto: cortar(i.texto || ""), visto: visto(i), fora: fora(i) })),
    };
  }).filter((g) => g.total > 0);
}

/** Onde a pessoa abre a conferência: o primeiro não visto; tudo visto, o começo. */
export function primeiroAVer(c) {
  const ids = sequencia(c);
  const porId = new Map((c.itens || []).map((i) => [i.id, i]));
  const naoVisto = (id) => (id === "abertura" ? aberturaPedeAtencao(c) : !visto(porId.get(id)));
  return ids.find(naoVisto) ?? ids[0] ?? null;
}

/** O id `passo` posições adiante (+1) ou atrás (-1) na sequência; null fora dela. */
export function vizinho(c, id, passo) {
  const ids = sequencia(c);
  const k = ids.indexOf(id);
  return k < 0 ? null : ids[k + passo] ?? null;
}

/**
 * Quantos da sequência já foram vistos, e quantos ela tem: o "item 5 de 7 · 4
 * vistos" do cabeçalho e o "N de M itens vistos" da aba. A mesma conta do mapa
 * — a abertura entra, e o retirado conta como visto.
 */
export function andamentoDaSequencia(c) {
  const ids = sequencia(c);
  const porId = new Map((c.itens || []).map((i) => [i.id, i]));
  const vistos = ids.filter((id) => (id === "abertura" ? !aberturaPedeAtencao(c) : visto(porId.get(id)))).length;
  return { total: ids.length, vistos };
}

/**
 * O `vizinho` que a tela usa para andar: pula o retirado, que já foi decidido
 * e só se visita pelo mapa (para trazer de volta).
 */
export function vizinhoSemRetirado(c, id, passo) {
  const porId = new Map((c.itens || []).map((i) => [i.id, i]));
  let k = vizinho(c, id, passo);
  while (k && k !== "abertura" && fora(porId.get(k))) k = vizinho(c, k, passo);
  return k;
}
