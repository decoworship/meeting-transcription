import { pedir, assinar } from "/ponte.js";
import { telaDaReuniao, abrirPainel } from "/reuniao.js";
import { telaDeAjustes } from "/configuracoes.js";
import { telaDoGravador } from "/gravador.js";
import { abrirGaveta, fecharGavetas, pararAudio, alerta, confirmar, avisar,
         anunciar } from "/pecas.js";
import { sincronizar } from "/transcricoes.js";
import { telaDeReunioes } from "/reunioes.js";
import { telaDeProjetos, telaDoProjeto } from "/projetos.js";
import { lerEndereco, noRegistro } from "/projeto-regras.js";
import { ligarBolinhas } from "/trilho.js";
import { telaDePreparo as montarPreparo } from "/preparo.js";

const tela = document.getElementById("tela");
const titulo = document.getElementById("titulo");
const subtitulo = document.getElementById("subtitulo");
const voltar = document.getElementById("voltar");
// Para onde o voltar da barra leva agora; o cabecalho() o reescreve a cada tela.
let irParaVoltar = () => {};
const acoes = document.getElementById("acoes-da-barra");
const abas = document.getElementById("abas-da-barra");

// A altura da barra do topo, medida — e não chutada no CSS. Três blocos
// grudam abaixo dela (as abas de Ajustes, os controles da revisão, o painel de
// Reuniões), e a barra muda de altura com o que mostra: com título, subtítulo,
// o ← e as abas da reunião aberta (que moram dentro dela) ela passa de 90 px, e
// um chute no CSS deixava parte de cada bloco atrás dela. Ver o :root do app.css.
new ResizeObserver(([e]) => {
  document.documentElement.style.setProperty(
    // Sem arredondar: a barra tem altura fracionária, e o ceil deixava uma fresta
    // de 1 px por onde o texto rolado aparecia.
    "--altura-da-barra", `${e.borderBoxSize[0].blockSize}px`);
}).observe(document.querySelector(".barra"));

// Mudou-se para reuniao-regras.js (testável sem DOM); quem importa daqui não muda.
export { duracao } from "/reuniao-regras.js";

/** "2026-08-10_08-08-10" -> "10/08/2026 às 08:08". */
export function quando(nome) {
  const m = nome.match(/^(\d{4})-(\d{2})-(\d{2})_(\d{2})-(\d{2})/);
  if (!m) return nome;
  const [, ano, mes, dia, hora, min] = m;
  return `${dia}/${mes}/${ano} às ${hora}:${min}`;
}

export const tituloDe = (g) => g.titulo || quando(g.nome);

/**
 * Põe na barra do topo, à direita, o que é da tela — e tira o que havia.
 *
 * Todo ponto de navegação a esvazia (`navegar`), e a tela que chega põe o seu.
 * Esvaziar pela troca de título falhava na única troca em que o título é o
 * mesmo: da reunião para o preparo dela, em "Transcrever de novo".
 */
export function acoesDaBarra(...nos) {
  acoes.replaceChildren(...nos);
}

/**
 * Põe na barra, numa linha sob o título, as abas da tela (a reunião aberta).
 * Irmã de `acoesDaBarra`: a troca de tela também as esvazia.
 */
export function abasDaBarra(...nos) {
  abas.replaceChildren(...nos);
}

// Conta as trocas de destino. Uma tela que espera o disco (abrirGravacao) compara
// o número de quando começou com o de agora, e não desenha por cima de quem já
// foi para outro lugar.
let navegacao = 0;

/** O que toda troca de destino faz antes de desenhar: gavetas fechadas, barra vazia. */
function navegar() {
  navegacao += 1;
  fecharGavetas();
  acoes.replaceChildren();
  abas.replaceChildren();
}

/**
 * Troca o título da moldura — e, com ele, a tela.
 *
 * Toda tela chama isto ao se montar, e <b>só</b> ao se montar: é o único ponto
 * do app por onde todas as trocas de tela passam, incluindo as que moram noutro
 * módulo e o recebem por <code>ctx</code>. Por isso o áudio para aqui, e não em
 * cada destino — um destino novo não pode nascer esquecendo de parar o que a
 * tela anterior estava tocando.
 *
 * O que ele <b>não</b> pega são as gavetas, que não passam por aqui. É de
 * propósito: abrir os falantes enquanto se ouve um trecho não deve cortar o
 * áudio (ver <code>pararAudio</code> em pecas.js).
 *
 * @param t o título.
 * @param sub o subtítulo: texto, ou uma lista de partes (texto ou nó, como o chip
 *   do vínculo) que saem separadas por " · "; partes vazias somem.
 * @param comVoltar false/omitido (sem botão), true ("← Reuniões") ou
 *   <code>{ rotulo, ir }</code>: o rótulo do botão e para onde ele leva.
 * @param opcoes <code>{ manterAudio }</code>: repintar o cabeçalho da <b>mesma</b>
 *   tela (o "item 3 de 12" da conferência) não é trocar de tela, e não deve
 *   cortar a fala que a própria tela acabou de pôr para tocar.
 */
function cabecalho(t, sub, comVoltar, { manterAudio = false } = {}) {
  // `comVoltar` é false/omitido (sem botão), true ("← Reuniões") ou
  // { rotulo, ir }: a tela que não é filha da lista diz para onde volta.
  if (!manterAudio) pararAudio();
  const mudou = titulo.textContent !== t;
  titulo.textContent = t;
  // Texto completo ao passar o mouse: o título corta com reticência.
  titulo.title = t;
  // `sub` é texto, ou uma lista de partes (texto ou nó) separadas por " · ":
  // a reunião põe nela o chip do vínculo, que é um botão e não cabe em texto.
  // Cada parte de texto é um <span>, e só o último encolhe com reticência: o
  // subtítulo não pode ter overflow, que cortaria o popover do chip (ele mora
  // aqui dentro) e deixaria a linha rolar quando o campo ganha foco.
  const partes = (Array.isArray(sub) ? sub : [sub]).filter(Boolean);
  subtitulo.title = partes.map((p) => (typeof p === "string" ? p : p.textContent)).join(" · ");
  // O separador é um nó próprio, sem espaço de enfeite: um item flex com
  // nowrap perde os espaços das pontas, e o respiro vem do gap do .barra__sub.
  const filhos = [];
  partes.forEach((p, i) => {
    if (i) {
      const sep = document.createElement("span");
      sep.className = "barra__sub-sep";
      sep.textContent = "·";
      filhos.push(sep);
    }
    if (typeof p === "string") {
      const span = document.createElement("span");
      span.className = "barra__sub-texto";
      span.textContent = p;
      filhos.push(span);
    } else {
      filhos.push(p);
    }
  });
  const ultimo = filhos.findLast((f) => f.classList.contains("barra__sub-texto"));
  ultimo?.classList.add("barra__sub-texto--ultimo");
  subtitulo.replaceChildren(...filhos);
  voltar.hidden = !comVoltar;
  // O rótulo e o destino se reescrevem a cada chamada, para que o "← Projetos"
  // da página do projeto não vaze para a reunião que se abre dali.
  voltar.textContent = comVoltar?.rotulo ?? "← Reuniões";
  voltar.title = voltar.textContent;
  irParaVoltar = comVoltar?.ir ?? (() => telaDeLista());

  // **O foco vai para o título, e é a metade do FE-3 que faltava.** Trocar o
  // <h1> não é trocar de tela para quem navega por teclado ou lê por leitor de
  // tela: o foco continuava no botão do trilho, e clicar em "Atas" não produzia
  // sinal nenhum de que a página tinha mudado. Ver docs/FASE7-FRONTEND.md §F-3.
  //
  // Só quando o título muda de verdade: o cabeçalho é reescrito também para
  // trocar o subtítulo — "carregando a transcrição…" vira o nome do projeto —,
  // e mover o foco a cada um desses seria pior que não mover.
  if (!mudou) return;

  // Quem está digitando não perde o cursor. Acontece de verdade: o aviso de
  // versão e o fim de uma transcrição reescrevem o cabeçalho, e a pessoa pode
  // estar no meio das notas.
  const foco = document.activeElement;
  if (foco && foco.matches?.("input, textarea, select, [contenteditable]")) return;

  // -1 e não 0: o título entra na ordem de leitura, mas não vira mais uma parada
  // de Tab para quem só navega.
  titulo.tabIndex = -1;
  titulo.focus({ preventScroll: true });

  // E o anúncio diz o ESTADO, nunca o conteúdo: o nome da tela, não o que ela
  // tem dentro. A regra vale desde já e é o que impede o painel ao vivo de um
  // dia ler a reunião inteira em voz alta, por cima da reunião (§9).
  anunciar(subtitulo.title ? `${t} — ${subtitulo.title}` : t);
}

/**
 * Marca no trilho onde estamos.
 *
 * Reuniões, preparo e revisão são o mesmo destino: quem está revisando uma
 * transcrição continua "em Reuniões", e acender outra coisa mentiria sobre
 * onde o ← voltar leva.
 */
function destino(qual) {
  for (const b of document.querySelectorAll(".trilho__item"))
    b.removeAttribute("aria-current");
  document.getElementById(qual)?.setAttribute("aria-current", "page");
  destinoAtual = qual;
  pintarChip();
}

// ─────────────────────────────────────────────── o chip de gravando

/**
 * "Gravando 00:31:24 · voltar ao Gravador", no cabeçalho de qualquer tela que
 * não seja o Gravador (spec §3.1).
 *
 * **Só o texto muda**, cinco vezes por segundo: o botão é o mesmo nó do começo
 * ao fim, então quem digita numa busca não perde o cursor (F-2). E o anúncio é
 * de estado — começou, parou —, nunca do relógio.
 */
const chip = document.getElementById("chip-gravando");
const textoDoChip = chip.querySelector(".chip-gravando__texto");
let destinoAtual = null;
let estadoDoGravador = null;

function relogioDoChip(segundos) {
  const s = Math.max(0, Math.round(segundos));
  const p = (n) => String(n).padStart(2, "0");
  return `${p(Math.floor(s / 3600))}:${p(Math.floor((s % 3600) / 60))}:${p(s % 60)}`;
}

function pintarChip(g = estadoDoGravador) {
  const antes = estadoDoGravador?.gravando;
  estadoDoGravador = g;
  const gravando = Boolean(g?.gravando);
  if (antes !== undefined && antes !== gravando)
    anunciar(gravando ? "gravação começou" : "gravação parou");
  const ver = gravando && destinoAtual !== "ir-gravador";
  if (chip.hidden === ver) chip.hidden = !ver;
  if (ver) {
    const texto = `Gravando ${relogioDoChip(g.duracao_s)} · voltar ao Gravador`;
    if (textoDoChip.textContent !== texto) textoDoChip.textContent = texto;
    chip.dataset.mudo = String(Boolean(g.mudo));
  }
}

// ─────────────────────────────────────────────────────────── lista

/**
 * A lista mora em reunioes.js, pelo mesmo motivo dos outros destinos: o
 * app.js é o único lugar que sabe da moldura, e a tela recebe o que precisa
 * dela.
 */
export function telaDeLista() {
  navegar();
  destino("ir-reunioes");
  return telaDeReunioes({ cabecalho, tela });
}

/**
 * Apaga a gravação inteira — áudio, metadados e transcrição.
 *
 * Mora <b>dentro</b> da gravação aberta, e não na lista. Um botão de apagar em
 * cada cartão põe a ação mais destrutiva do app a um clique errado de distância,
 * numa tela que se percorre rápido; abrir a gravação primeiro custa um clique e
 * garante que quem apaga está olhando para o que apaga.
 *
 * A confirmação nomeia a gravação e diz o que não volta. O áudio original não se
 * refaz: não há lixeira, e o gravador não guarda cópia.
 */
const apagando = new Set();

export async function apagarGravacao(g) {
  // Um segundo pedido para a mesma gravação, com o primeiro em voo, não faz nada.
  if (apagando.has(g.caminho)) return;
  apagando.add(g.caminho);
  try {
    await apagarSemTrava(g);
  } finally {
    apagando.delete(g.caminho);
  }
}

async function apagarSemTrava(g) {
  const { abertas } = await noRegistro(pedir, g);
  const doProjeto = abertas === 0 ? "" : `\nEsta reunião tem ${abertas === 1 ? "1 pendência aberta" : `${abertas} pendências abertas`} `
    + `no projeto ${g.projeto}. Apagá-la as tira do painel.`;
  if (!await confirmar(
    "Isto apaga o áudio, os metadados e a transcrição desta reunião.\n"
    + "O áudio original não pode ser recuperado." + doProjeto,
    { titulo: `Apagar "${tituloDe(g)}"?`, ok: "Apagar" })) return;

  try {
    await pedir("apagar-gravacao", { gravacao: g.caminho });
  } catch (e) {
    await avisar(e.message, { titulo: "Não deu para apagar" });
    return;
  }
  telaDeLista();
}

// ───────────────────────────────────────────── preparar / transcrever

/** O preparo mora em preparo.js; daqui ele leva a moldura e o que fazer no fim. */
function telaDePreparo(g, voltar = null) {
  return montarPreparo(g, { cabecalho, tela, navegar, acoesDaBarra, voltar,
                            aoTerminar: (x) => abrirResultado(x, voltar) });
}

/** Abre a revisão do que acabou de ficar pronto, lendo o que foi salvo em disco. */
async function abrirResultado(g, voltar = null) {
  try {
    const r = await pedir("transcricao", { gravacao: g.caminho });
    if (!r.transcricao) throw new Error("a transcrição não foi encontrada");
    g.transcrita = true;
    telaDaReuniao(g, JSON.parse(r.transcricao), { cabecalho, tela, voltar });
  } catch (e) {
    tela.replaceChildren(alerta(e.message, "erro"));
  }
}

/**
 * Abre uma gravação: a reunião com abas, se ela já foi transcrita, ou a tela de
 * transcrever, se não foi.
 *
 * @param aba qual aba da reunião abrir — "transcricao" (o padrão), "ata" ou
 *   "notas". O painel de Reuniões pede "ata" para o próximo passo da ata.
 * @param acao o passo a dar ao abrir ("conferir-ata"), ver telaDaReuniao.
 * @param voltar `{ rotulo, ir }` do ← da barra, para quem abre a reunião de fora
 *   da lista (a página do projeto volta para si, na aba de onde veio). Sem ele,
 *   "← Reuniões". O trilho não muda: continua no destino de onde se veio.
 */
export async function abrirGravacao(g, { aba = "transcricao", acao = null, voltar = null } = {}) {
  navegar();
  const minha = navegacao;
  if (!g.transcrita) return telaDePreparo(g, voltar);

  // Refazer é ação de exceção: some da tela a menos que tenha sido ligada nas
  // configurações. Ver ConfiguracoesDoApp.PermitirRetranscrever.
  const { config } = await pedir("config");
  if (minha !== navegacao) return;
  if (config?.permitir_retranscrever) {
    const r = await pedir("transcricao", { gravacao: g.caminho });
    if (minha !== navegacao) return;
    if (r.transcricao) {
      cabecalho(tituloDe(g), "carregando…", voltar ?? true);
      tela.replaceChildren();
      telaDaReuniao(g, JSON.parse(r.transcricao), {
        cabecalho, tela, aba, acao, voltar,
        aoRefazer: () => { g.transcrita = false; telaDePreparo(g, voltar); },
      });
      return;
    }
  }

  cabecalho(tituloDe(g), "carregando a transcrição…", voltar ?? true);
  tela.replaceChildren();
  const r = await pedir("transcricao", { gravacao: g.caminho });
  if (minha !== navegacao) return;
  if (!r.transcricao) {
    tela.replaceChildren(alerta("A transcrição não foi encontrada.", "erro"));
    return;
  }
  telaDaReuniao(g, JSON.parse(r.transcricao), {
    cabecalho, tela, aba, acao, voltar,
  });
}

// ──────────────────────────────────────────────────────── ajustes

/**
 * A tela de ajustes mora em configuracoes.js.
 *
 * Ela precisa do cabeçalho e do <main> daqui, e não os importa: passar os dois
 * como contexto mantém o app.js como o único lugar que sabe da moldura.
 */
export function abrirAjustes(aba) {
  navegar();
  destino("ir-config");
  return telaDeAjustes({ cabecalho, tela }, aba);
}

// ─────────────────────────────────────────────────────── projetos

/** A lista dos projetos: o terceiro destino do trilho. */
export function abrirProjetos() {
  navegar();
  destino("ir-projetos");
  return telaDeProjetos({ cabecalho, tela, abrirProjeto });
}

/**
 * A página de um projeto, em três abas: Visão geral, Reuniões e Parâmetros.
 *
 * @param briefing o aviso da véspera que trouxe até aqui (`{ titulo, inicio, serie }`):
 *   a página abre direto no briefing daquela série, com o assunto daquela reunião.
 * @param aba "geral", "reunioes" ou "parametros": quem sabe onde quer chegar (Ajustes
 *   › Clientes leva aos parâmetros) o diz. Sem ela, a página escolhe.
 */
export function abrirProjeto(cliente, projeto, { briefing = null, aba = null } = {}) {
  navegar();
  destino("ir-projetos");
  const minha = navegacao;
  return telaDoProjeto(cliente, projeto, {
    cabecalho, tela, briefing, aba, abasDaBarra, acoesDaBarra,
    ativa: () => minha === navegacao,
    voltarAosProjetos: () => abrirProjetos(),
    voltarAoProjeto: (abaDeVolta) => abrirProjeto(cliente, projeto, { aba: abaDeVolta }),
    abrirGravacao: (g, opcoes) => abrirGravacao(g, opcoes),
  });
}

// ─────────────────────────────────────────────────────── gravador

/**
 * A tela do Gravador mora em gravador.js, pelo mesmo motivo dos ajustes: o
 * app.js é o único lugar que sabe da moldura, e as telas recebem o que
 * precisam dela.
 */
export function abrirGravador() {
  navegar();
  destino("ir-gravador");
  return telaDoGravador({
    cabecalho, tela, acoesDaBarra,
    abrirGravacao: (g) => abrirGravacao(g),
    abrirAjustes: (aba) => abrirAjustes(aba),
  });
}

// ─────────────────────────────────────────────────────────── ligação

document.getElementById("ir-config").addEventListener("click", () => abrirAjustes());
document.getElementById("ir-gravador").addEventListener("click", abrirGravador);

document.getElementById("ir-reunioes").addEventListener("click", telaDeLista);
document.getElementById("ir-projetos").addEventListener("click", () => abrirProjetos());
voltar.addEventListener("click", () => irParaVoltar());

for (const b of document.querySelectorAll("[data-fechar]"))
  b.addEventListener("click", fecharGavetas);
document.getElementById("veu").addEventListener("click", fecharGavetas);
document.addEventListener("keydown", (e) => { if (e.key === "Escape") fecharGavetas(); });

/**
 * Abre direto numa tela quando o app foi iniciado com --tela.
 *
 * Existe para desenhar e fotografar cada estado sem depender de clique — e
 * clique automatizado, quando tentado, acertou a janela errada.
 */
/**
 * A máquina ainda não tem o modelo de transcrição?
 *
 * É a pergunta da primeira execução, e ela nasceu com o instalador da Fase 4:
 * até então o modelo estava sempre lá, porque a máquina era a de quem o baixou.
 * Numa instalação nova, cair na lista de gravações vazia não diz o que fazer —
 * e o que há para fazer é um download de 3 GB que precisa começar antes da
 * primeira reunião, não durante.
 *
 * Só o de transcrição decide isto. O de ata é grande também, mas quem abre o app
 * pela primeira vez quer gravar e transcrever; mandá-lo para a tela de Modelos
 * por causa da ata seria responder uma pergunta que ele ainda não fez.
 *
 * Falhar aqui não pode custar a tela: sem resposta, segue para a lista, que é o
 * comportamento de sempre.
 */
async function faltaModelo() {
  try {
    const { catalogo } = await pedir("catalogo");
    const asr = catalogo.find((i) => i.pacote.familia === "asr" && i.em_uso);
    return asr ? asr.estado !== "instalado" : false;
  } catch {
    return false;
  }
}

chip.addEventListener("click", () => abrirGravador());
assinar("gravador", (evento) => pintarChip(evento.gravador));
pedir("gravador").then((r) => pintarChip(r.gravador)).catch(() => {});

async function inicio() {
  // Antes de qualquer tela: se já havia uma transcrição rodando quando esta
  // página subiu, a bolinha tem que acender agora. Esperar o próximo evento
  // pode custar minutos — as etapas longas do pipeline não reportam progresso
  // contínuo.
  await sincronizar().catch(() => {});
  ligarBolinhas();

  const hash = location.hash.slice(1);
  if (!hash) return (await faltaModelo()) ? abrirAjustes("modelos") : telaDeLista();

  // "revisao=1&falantes" — a parte depois do & abre um painel por cima, que é
  // o que não dá para alcançar sem clique.
  const [principal, extra] = hash.split("&");
  const [tela, arg] = principal.split("=");

  // Os ajustes não dependem de gravação nenhuma, e pedir a lista antes atrasaria
  // a tela por nada. "#config=vozes" cai direto na aba.
  if (tela === "config") return abrirAjustes(arg || "geral");
  if (tela === "gravador") return abrirGravador();
  if (tela === "projetos") return abrirProjetos();
  if (tela === "projeto") {
    const { cliente, projeto } = lerEndereco(arg);
    return abrirProjeto(cliente, projeto);
  }
  // Atas deixou de ser destino (a ata é uma aba da reunião): o endereço antigo
  // cai na lista, e não numa tela em branco.
  if (tela === "atas") return telaDeLista();

  const { gravacoes } = await pedir("gravacoes");
  const g = gravacoes[Number(arg) || 0];
  if (!g) return telaDeLista();

  if (tela === "preparo") { g.transcrita = false; return abrirGravacao(g); }
  if (tela === "revisao") {
    await abrirGravacao(g);
    if (extra) abrirPainel(extra);
    return;
  }
  return telaDeLista();
}

inicio();
