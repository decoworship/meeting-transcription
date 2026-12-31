// A conferência da ata de formalização, na aba Ata (atas.js).
//
// Dois modos. **Na aba**, a ata para ler, com em cima o estado e o próximo
// passo: "Conferir a ata" enquanto é rascunho, "Abrir no e-mail" depois de
// conferida (e "Rever os itens", que volta à sequência para corrigir). **Na sequência** (prancha 3B, docs/superpowers/specs/
// 2026-12-08-revisao-ui-design.md §5.4), um item por vez: o cartão com a fala
// de onde saiu, tocando sozinha, Aprovar (Enter), Corrigir (C), Tirar (T), e o
// mapa ao lado. No fim, os itens do projeto que a ata não citou e "Concluir e
// abrir no e-mail". O desenho da conferência em si é o de
// docs/superpowers/specs/2026-11-11-ata-conferida-design.md §6.
//
// Toda a regra mora no núcleo (Nucleo/Atas/RevisaoDaAta.cs): cada ação vai pela
// op "conferencia" e a tela se redesenha com o que voltou. As contas da tela
// estão em conferencia-regras.js, testadas fora do navegador.
//
// Tudo com nós, nunca innerHTML: o texto vem de um modelo.

import { COLAR } from "/hospedeiro.js";
import { pedir } from "/ponte.js";
import { alerta, confirmar, pararAudio } from "/pecas.js";
import { ouvir } from "/tocador.js";
import { relogioDoTocador } from "/reuniao-regras.js";
import { botoesDaAta, copiarAta, renderizar } from "/atas.js";
import {
  visto, fora, pedeAtencao, aberturaPedeAtencao, bloqueios, emBloco, estadoDoTopo,
  resumoDaFala, minutosDaConferencia, fraseDaLigacao, dataPorExtenso,
  sequencia, mapaDaConferencia, primeiroAVer, andamentoDaSequencia, vizinhoSemRetirado,
} from "/conferencia-regras.js";

const TIPOS = { resolvido: "Resolvido", pendente: "Pendente", a_confirmar: "A confirmar" };

function el(tag, classe, texto) {
  const e = document.createElement(tag);
  if (classe) e.className = classe;
  if (texto != null) e.textContent = texto;
  return e;
}

function botao(texto, classe, aoClicar) {
  const b = el("button", `aa-btn ${classe}`, texto);
  b.type = "button";
  b.addEventListener("click", aoClicar);
  return b;
}

/** Um botão com a tecla que o aciona, como na prancha: "Aprovar [Enter]". */
function botaoComTecla(texto, tecla, classe, aoClicar) {
  const b = botao(texto, classe, aoClicar);
  const k = el("kbd", null, tecla);
  k.setAttribute("aria-hidden", "true");
  b.append(" ", k);
  b.setAttribute("aria-keyshortcuts", tecla === "Enter" ? "Enter" : tecla);
  return b;
}

/** Com o foco num campo, as teclas da sequência são do campo. */
const EM_CAMPO = "input, textarea, select, [contenteditable]:not([contenteditable='false'])";

/**
 * Desenha a conferência em `corpo`.
 *
 * @param resposta a resposta da op "ata": `ata` (o ata.md limpo, que é o que se
 *   copia), `conferencia`, `nomes`, `ata_velha`, `observacoes`.
 * @param recarregar relê a aba inteira — quando a ata mudou por baixo.
 * @param aoMudar recebe o registro a cada resposta do núcleo, para o selo da aba.
 * @param aoEntrarNaSequencia recebe `{ sair }` ao entrar na sequência: a
 *   reunião troca a barra (só "Sair da sequência") e esconde as abas. O
 *   cabeçalho é dela, e não daqui.
 * @param aoMudarNaSequencia recebe `{ item, total, vistos }` a cada desenho da
 *   sequência — `item` nulo no fim —, para o título e o subtítulo.
 * @param aoSairDaSequencia a reunião devolve a barra e as abas.
 * @returns `{ sair }`: quem troca esta conferência por outra (atas.js, ao
 *   reler a ata) sai da sequência antes, para a barra voltar.
 */
export function montarConferencia(corpo, g, resposta,
  { recarregar, aoMudar, aoEntrarNaSequencia, aoMudarNaSequencia, aoSairDaSequencia } = {}) {
  let r = resposta;
  let naSequencia = false;
  let atual = null;             // o id no cartão: um item, "abertura", ou "fim"
  let editando = null;          // id do item em edição, "abertura", ou "novo:resolvido" / "novo:pendente"
  let erro = null;              // { texto, frases? }
  let ocupado = false;
  // A região que anuncia "Item 3 de 12" ao leitor de tela. Uma só, criada
  // uma vez: uma região de leitura recriada a cada desenho não é anunciada.
  const anuncio = el("div", "so-leitor");
  anuncio.setAttribute("role", "status");
  anuncio.setAttribute("aria-live", "polite");

  // O passo 2: o que está aberto no projeto e a data proposta de cada prazo.
  // Lido uma vez — o registro do projeto passa pelo acervo inteiro.
  let sugestoes = null;         // { sugestoes: [{ item, prazo_em }], abertos: [itens do projeto] }
  let escolhendo = null;        // id do item escolhendo a que ligar
  let datando = null;           // id do pendente pondo outra data
  let naoFaladas = null;        // os abertos do projeto que esta ata não mencionou, no fim da sequência
  // O degrau 1 do envio (passo 4): o que a op "abrir-no-email" devolveu, para a
  // tela dizer o que fazer e o "Marcar como enviada" seguinte saber por onde e
  // para quem foi.
  let emailAberto = null;       // { para, fora }
  pedir("sugestoes-da-conferencia", { gravacao: g.caminho })
    .then((x) => { sugestoes = x.sugestoes_da_conferencia; desenhar(); })
    .catch(() => {});

  const nomes = () => r.nomes || {};
  const nomeDoLado = (lado) =>
    lado === "cliente" ? (nomes().cliente || "Cliente") : lado === "nosso" ? (nomes().casa || "Nosso lado") : "";
  const doId = (id) => r.conferencia.itens.find((i) => i.id === id);
  /** O próximo da sequência, ou o fim. */
  const seguinte = (id) => vizinhoSemRetirado(r.conferencia, id, +1) ?? "fim";

  /** Manda a mudança ao núcleo e redesenha. Devolve se deu certo. */
  async function mudar(mudanca) {
    if (ocupado) return false;
    ocupado = true;
    try {
      r = await pedir("conferencia", { gravacao: g.caminho, mudanca });
      erro = null;
      editando = null;
      aoMudar?.(r.conferencia);
    } catch (e) {
      erro = { texto: e.message };
      // A ata mudou por baixo (refeita, ou uma proposta usada): o id que a tela
      // tem não aponta mais para nada, e o certo é reler, não adivinhar. A
      // releitura volta à aba, com o cabeçalho da reunião.
      if (e.message.includes("não existe mais")) {
        ocupado = false;
        sair();
        recarregar?.();
        return false;
      }
      ocupado = false;
      desenhar();
      return false;
    }
    ocupado = false;
    desenhar();
    return true;
  }

  /**
   * Aprovar e Tirar andam para o próximo — mas só se a pessoa ainda está no
   * item em que agiu: quem clicou no mapa enquanto o núcleo respondia fica onde
   * foi.
   */
  async function eAvancar(id, mudanca) {
    const depois = seguinte(id);
    if (await mudar(mudanca) && atual === id) ir(depois);
  }

  // ───────────────────────────────────────── a aba: a ata, e o próximo passo

  function topo(c) {
    const raiz = el("div", "conferencia__topo");
    const linha = el("div", "conferencia__cabeca");
    if (c.estado !== "conferida") {
      const { vistos, total } = andamentoDaSequencia(c);
      linha.appendChild(el("p", "conferencia__estado", `${vistos} de ${total} itens vistos`));
      linha.append(...botoesDaAta(() => r.ata || "", g, linha));
      const conferir = botao("Conferir a ata", "aa-btn-primario", () => entrar());
      // O botão principal da reunião clica neste, depois de mostrar a aba.
      conferir.dataset.acao = "conferir";
      linha.appendChild(conferir);
    } else {
      let frase = estadoDoTopo(c);
      const minutos = minutosDaConferencia(c);
      if (minutos != null) frase += ` · conferida em ${minutos < 1 ? "menos de 1 min" : `${Math.round(minutos)} min`}`;
      linha.appendChild(el("p", "conferencia__estado", frase));
      linha.append(...botoesDaAta(() => r.ata || "", g, linha));
      const abrir = botao("Abrir no e-mail", "aa-btn-primario", abrirNoEmail);
      // O botão principal da reunião clica neste, depois de mostrar a aba.
      abrir.dataset.acao = "abrir-no-email";
      linha.append(abrir, botao("Marcar como enviada", "aa-btn-secundario", () => mudar(
        emailAberto ? { acao: "enviada", modo: "mailto", para: emailAberto.para } : { acao: "enviada" })));
      // Conferida ainda se corrige antes de enviar: o núcleo aceita corrigir,
      // tirar e repor numa conferida. Com tudo visto, a sequência abre no fim,
      // e "Concluir e abrir no e-mail" conclui de novo.
      const rever = botao("Rever os itens", "aa-btn-secundario", () => entrar());
      rever.dataset.acao = "rever-itens";
      linha.appendChild(rever);
    }
    raiz.appendChild(linha);
    if (c.estado === "conferida" && emailAberto) raiz.appendChild(avisoDoEmail());
    return raiz;
  }

  // A ata vai copiada antes de o programa abrir: o corpo não cabe no mailto:
  // sem perder o negrito e as listas (desenho do envio, §4.1).
  async function abrirNoEmail() {
    if (ocupado) return;
    ocupado = true;
    try {
      await copiarAta(r.ata || "");
      const x = await pedir("abrir-no-email", { gravacao: g.caminho });
      emailAberto = { para: x.para || [], fora: x.fora || [] };
      erro = null;
    } catch (e) {
      erro = { texto: e.message };
    } finally {
      ocupado = false;
    }
    desenhar();
  }

  function avisoDoEmail() {
    const caixa = el("div", "conferencia__email");
    caixa.setAttribute("role", "status");
    caixa.appendChild(el("p", null,
      "O programa de e-mail abriu com os destinatários e o assunto. Cole o texto no corpo (" + COLAR + ")."));
    if (emailAberto.para.length === 0) {
      caixa.appendChild(el("p", null,
        "Esta reunião não guardou os e-mails dos convidados: escreva os destinatários."));
    }
    if (emailAberto.fora.length > 0) {
      caixa.appendChild(el("p", null,
        `${emailAberto.fora.length === 1 ? "Este endereço não coube" : "Estes endereços não couberam"} no link — acrescente à mão:`));
      const lista = el("p", "conferencia__email-fora", emailAberto.fora.join(", "));
      caixa.appendChild(lista);
      caixa.appendChild(botao("Copiar os endereços", "aa-btn-texto",
        () => navigator.clipboard.writeText(emailAberto.fora.join(", "))));
    }
    return caixa;
  }

  // ───────────────────────────────────────── a sequência: um item por vez

  function entrar() {
    if (naSequencia) return;
    naSequencia = true;
    aoEntrarNaSequencia?.({ sair });
    document.addEventListener("keydown", teclar);
    // Tudo visto, abre no fim: quem volta só para concluir não anda item a item.
    const { vistos, total } = andamentoDaSequencia(r.conferencia);
    ir(vistos === total ? "fim" : primeiroAVer(r.conferencia) ?? "fim");
  }

  function sair() {
    if (!naSequencia) return;
    naSequencia = false;
    document.removeEventListener("keydown", teclar);
    atual = editando = escolhendo = datando = null;
    erro = null;
    anuncio.remove();
    anuncio.textContent = "";
    desenhar();
    // O botão que tinha o foco ("Sair da sequência", ou o mapa) sumiu: o foco
    // volta ao botão que abriu a sequência, e não ao body.
    corpo.querySelector('[data-acao="conferir"], [data-acao="rever-itens"]')?.focus({ preventScroll: true });
    aoSairDaSequencia?.();
  }

  /** Chegar num item: o cartão dele, e a primeira fala tocando. */
  function ir(id) {
    atual = id;
    editando = escolhendo = datando = null;
    erro = null;
    // O cabeçalho da reunião não para mais o áudio ao se repintar (ver
    // aoMudarNaSequencia): quem troca de item é quem corta a fala do anterior,
    // e antes de pedir a do novo — também o item sem fala, que fica mudo.
    pararAudio();
    desenhar();
    focarOCartao();
    corpo.closest(".conteudo")?.scrollTo({ top: 0 });
    const f = atual !== "fim" && atual !== "abertura" ? doId(atual)?.falas?.[0] : null;
    if (f) tocar(f);
  }

  /**
   * O desenho trocou os nós e o foco caiu no body: leva-o ao cartão (ou ao
   * editor, ou ao fim) do item, para o teclado e o leitor de tela seguirem dali.
   * `preventScroll`: o ir() já rola o conteúdo ao topo, e o foco não deve puxar
   * a página para outro lugar.
   */
  function focarOCartao() {
    const alvo = corpo.querySelector(".conferencia-seq__cartao, .conferencia__editor");
    if (!alvo) return;
    alvo.tabIndex = -1;
    alvo.focus({ preventScroll: true });
  }

  // Falhar o áudio é aviso, e não trava a conferência. O AbortError é o play
  // cortado por quem trocou de item antes de ele começar — não é falha.
  function tocar(f) {
    if (!corpo.isConnected) return;
    ouvir(g, f.inicio).catch((e) => {
      if (e.name === "AbortError") return;
      erro = { texto: `sem áudio: ${e.message}` };
      desenhar();
    });
  }

  /**
   * As teclas da sequência, no `document` enquanto ela dura. Não agem com o
   * foco num campo (o "t" do editor é letra), com uma caixa de diálogo aberta,
   * nem com o editor aberto; e o Enter num botão é do botão.
   */
  function teclar(e) {
    if (!naSequencia || !corpo.isConnected) { document.removeEventListener("keydown", teclar); return; }
    if (e.defaultPrevented || e.ctrlKey || e.altKey || e.metaKey) return;
    if (corpo.offsetParent === null || editando || ocupado) return;
    if (e.target.closest?.(EM_CAMPO) || document.querySelector("dialog[open]")) return;
    const tecla = e.key.length === 1 ? e.key.toLowerCase() : e.key;
    const c = r.conferencia;
    const item = atual !== "fim" && atual !== "abertura" ? doId(atual) : null;
    const naAbertura = atual === "abertura";
    let acao = null;
    if (tecla === "ArrowRight" && atual !== "fim") acao = () => ir(seguinte(atual));
    else if (tecla === "ArrowLeft") {
      const antes = atual === "fim" ? ultimo(c) : vizinhoSemRetirado(c, atual, -1);
      if (antes) acao = () => ir(antes);
    } else if (tecla === "Enter" && !e.target.closest?.("button, a, summary")) {
      if (naAbertura) acao = aberturaPedeAtencao(c) ? aprovarAbertura : () => ir(seguinte(atual));
      else if (item && !fora(item)) {
        if (item.tipo === "a_confirmar") acao = () => corrigir(item.id);
        else if (item.revisao !== "aprovado") acao = () => aprovar(item);
        else acao = () => ir(seguinte(atual));
      }
    } else if (tecla === "c" && (naAbertura || (item && !fora(item)))) acao = () => corrigir(atual);
    else if (tecla === "t") {
      if (naAbertura) acao = tirarAbertura;
      else if (item && !fora(item)) acao = () => tirar(item);
    }
    if (!acao) return;
    e.preventDefault();
    acao();
  }

  /** O último da sequência que se visita andando: o fim volta para ele. */
  function ultimo(c) {
    const ids = sequencia(c);
    const k = ids[ids.length - 1];
    if (!k) return null;
    return k === "abertura" || !fora(doId(k)) ? k : vizinhoSemRetirado(c, k, -1);
  }

  const aprovar = (item) => eAvancar(item.id, { acao: "aprovar", item: item.id });
  const tirar = (item) => eAvancar(item.id, { acao: "tirar", item: item.id });
  const aprovarAbertura = () => eAvancar("abertura", { acao: "aprovar-abertura" });
  // A abertura tirada sai da sequência: o próximo é calculado antes, por eAvancar.
  const tirarAbertura = () => eAvancar("abertura", { acao: "cabecalho", abertura: "" });
  const corrigir = (id) => { editando = id; desenhar(); };

  /** O cartão do item: o tipo, o texto, quem e quando, a prova, e as ações. */
  function cartao(item) {
    const art = el("article", "conferencia-seq__cartao");
    art.dataset.id = item.id;
    if (fora(item)) art.classList.add("conferencia-seq__cartao--retirado");

    art.appendChild(linhaDoTipo(TIPOS[item.tipo] ?? item.tipo, pedeAtencao(item)));
    art.appendChild(el("h2", "conferencia-seq__texto", item.texto));

    const dados = el("dl", "conferencia-seq__dados");
    const dado = (rotulo, valor) => {
      const d = el("div");
      d.append(el("dt", null, rotulo), el("dd", null, valor || "—"));
      dados.appendChild(d);
    };
    if (item.tipo === "resolvido") dado("Tema", item.tema);
    if (item.tipo === "pendente") {
      dado("Responsável", item.responsavel);
      dado("Lado", nomeDoLado(item.lado));
      dado("Prazo", item.prazo);
    }
    if (dados.children.length) art.appendChild(dados);

    const etiquetas = [];
    if (fora(item)) etiquetas.push("tirado da ata");
    else if (item.revisao === "corrigido") etiquetas.push("corrigido");
    else if (item.revisao === "aprovado") etiquetas.push("aprovado");
    if (item.origem === "manual") etiquetas.push("acrescentado à mão");
    if (etiquetas.length) art.appendChild(el("p", "conferencia__etiqueta", etiquetas.join(" · ")));

    if (item.tipo === "a_confirmar") {
      art.appendChild(el("p", "conferencia__motivo",
        item.motivo ? `Por quê: ${item.motivo}` : "Não há fala em que o outro lado concorda."));
    }
    if (!fora(item)) {
      const liga = ligacao(item);
      if (liga) art.appendChild(liga);
      const prazo = item.tipo === "pendente" ? dataDoPrazo(item) : null;
      if (prazo) art.appendChild(prazo);
    }
    if (!visto(item) || fora(item)) {
      for (const a of item.avisos || []) art.appendChild(el("p", "conferencia__aviso", a.texto));
    }
    for (const f of item.falas || []) art.appendChild(fala(f));

    const acoes = el("div", "conferencia-seq__acoes");
    if (fora(item)) {
      acoes.appendChild(botao("Trazer de volta", "aa-btn-secundario aa-btn--grande",
        () => mudar({ acao: "repor", item: item.id })));
    } else {
      if (item.tipo === "a_confirmar") {
        // Sem Aprovar: o a confirmar precisa de destino, e o Enter o abre.
        acoes.appendChild(botaoComTecla("Dar destino", "Enter", "aa-btn-primario aa-btn--grande", () => corrigir(item.id)));
      } else {
        if (item.revisao !== "aprovado") {
          acoes.appendChild(botaoComTecla("Aprovar", "Enter", "aa-btn-primario aa-btn--grande", () => aprovar(item)));
        }
        acoes.appendChild(botaoComTecla("Corrigir", "C", "aa-btn-secundario aa-btn--grande", () => corrigir(item.id)));
      }
      acoes.appendChild(botaoComTecla("Tirar", "T", "aa-btn-texto aa-btn--grande", () => tirar(item)));
    }
    acoes.appendChild(navegacao(item.id));
    art.appendChild(acoes);
    return art;
  }

  /** "PENDENTE  pede atenção": o tipo do cartão, e o selo quando há o que olhar. */
  function linhaDoTipo(tipo, atencao) {
    const linha = el("div", "conferencia-seq__tipo");
    linha.appendChild(el("span", "conferencia-seq__tipo-nome", tipo));
    if (atencao) linha.appendChild(el("span", "conferencia-seq__atencao", "pede atenção"));
    return linha;
  }

  /** ‹ anterior e próximo ›, pulando o retirado. */
  function navegacao(id) {
    const c = r.conferencia;
    const nav = el("span", "conferencia-seq__nav");
    const antes = id === "fim" ? ultimo(c) : vizinhoSemRetirado(c, id, -1);
    const voltar = botao("‹ anterior", "aa-btn-texto", () => ir(antes));
    voltar.disabled = !antes;
    voltar.setAttribute("aria-keyshortcuts", "ArrowLeft");
    nav.appendChild(voltar);
    if (id !== "fim") {
      const ir_ = botao("próximo ›", "aa-btn-texto", () => ir(seguinte(id)));
      ir_.setAttribute("aria-keyshortcuts", "ArrowRight");
      nav.appendChild(ir_);
    }
    return nav;
  }

  /**
   * A abertura, como um item: ela vai ao cliente e não cita fala — no caminho
   * do Claude é texto livre, sem conferência automática.
   */
  function cartaoDaAbertura(c) {
    const atencao = aberturaPedeAtencao(c);
    const art = el("article", "conferencia-seq__cartao");
    art.dataset.id = "abertura";
    art.appendChild(linhaDoTipo("Abertura do e-mail", atencao));
    art.appendChild(el("p", "conferencia-seq__abertura", c.abertura));
    if (atencao) art.appendChild(el("p", "conferencia__aviso", "Não cita fala: confira antes de mandar."));
    const acoes = el("div", "conferencia-seq__acoes");
    if (atencao) acoes.appendChild(botaoComTecla("Aprovar", "Enter", "aa-btn-primario aa-btn--grande", aprovarAbertura));
    acoes.append(
      botaoComTecla("Corrigir", "C", "aa-btn-secundario aa-btn--grande", () => corrigir("abertura")),
      botaoComTecla("Tirar", "T", "aa-btn-texto aa-btn--grande", tirarAbertura),
      navegacao("abertura"));
    art.appendChild(acoes);
    return art;
  }

  /** O mapa à direita: a abertura, e um grupo por tipo com "N de M" vistos. */
  function mapa(c) {
    const aside = el("aside", "conferencia-seq__mapa");
    aside.setAttribute("aria-label", "Mapa dos itens");
    const passo = (id, texto, { visto: v, fora: f, atencao }) => {
      const b = el("button", "conferencia-seq__passo");
      b.type = "button";
      if (v) b.classList.add("conferencia-seq__passo--visto");
      else if (atencao) b.classList.add("conferencia-seq__passo--atencao");
      if (f) b.classList.add("conferencia-seq__passo--fora");
      if (id === atual) b.setAttribute("aria-current", "step");
      const marca = el("span", "conferencia-seq__marca", v ? "✓" : "");
      marca.setAttribute("aria-hidden", "true");
      b.append(marca, el("span", null, texto));
      b.addEventListener("click", () => ir(id));
      return b;
    };
    // A abertura entra no mapa só quando entra na sequência: a mesma regra.
    if (sequencia(c)[0] === "abertura") {
      const atencao = aberturaPedeAtencao(c);
      aside.appendChild(passo("abertura", "Abertura do e-mail", { visto: !atencao, fora: false, atencao }));
    }
    for (const grupo of mapaDaConferencia(c)) {
      const cab = el("div", "conferencia__grupo-cabeca conferencia-seq__grupo");
      cab.append(el("h3", null, grupo.titulo), el("span", null, `${grupo.vistos} de ${grupo.total}`));
      aside.appendChild(cab);
      for (const i of grupo.itens) aside.appendChild(passo(i.id, i.texto, { ...i, atencao: pedeAtencao(doId(i.id)) }));
    }
    const pe = el("div", "conferencia-seq__pe");
    // Concluir alcançável de qualquer item, como hoje se conclui a um clique:
    // leva ao fim, onde estão os bloqueios e os itens que a ata não citou. Antes
    // dos "Acrescentar", para caber à vista em 945×610. O rótulo não é o do
    // botão que conclui: este só leva até ele.
    const concluirB = el("button", "conferencia-seq__passo conferencia-seq__concluir", "Ir para o fim ›");
    concluirB.type = "button";
    if (atual === "fim") concluirB.setAttribute("aria-current", "step");
    concluirB.addEventListener("click", () => ir("fim"));
    pe.appendChild(concluirB);
    for (const [tipo, rotulo] of [["resolvido", "+ Acrescentar resolvido"], ["pendente", "+ Acrescentar pendente"]]) {
      const mais = el("button", "conferencia__mais", rotulo);
      mais.type = "button";
      mais.addEventListener("click", () => { editando = `novo:${tipo}`; desenhar(); });
      pe.appendChild(mais);
    }
    aside.appendChild(pe);
    return aside;
  }

  /** O fim: o que o projeto tem aberto e a ata não citou, e concluir. */
  function oFim(c) {
    const box = el("section", "conferencia-seq__cartao conferencia-seq__fim");
    box.dataset.id = "fim";
    const { vistos, total } = andamentoDaSequencia(c);
    box.appendChild(el("h2", "conferencia-seq__texto",
      vistos === total ? "Tudo visto." : `${vistos} de ${total} vistos.`));
    const n = emBloco(c);
    if (n > 0) {
      box.appendChild(el("p", "conferencia__estado",
        `${n === 1 ? "1 item sem aviso ainda não foi aberto" : `${n} itens sem aviso ainda não foram abertos`}: concluir aprova em bloco.`));
    }
    if (naoFaladas?.length) box.appendChild(painelNaoFaladas());
    const acoes = el("div", "conferencia-seq__acoes");
    acoes.append(botao("Concluir e abrir no e-mail", "aa-btn-primario aa-btn--grande", concluirEAbrir), navegacao("fim"));
    box.appendChild(acoes);
    return box;
  }

  /** Concluir e, conferida, abrir no e-mail — na aba, onde mora o "Marcar como enviada". */
  async function concluirEAbrir() {
    if (!(await concluir())) return;
    sair();
    await abrirNoEmail();
  }

  /** A prova: quem falou, quando, o que disse, e Ouvir. A fala longa abre a pedido. */
  function fala(f) {
    const caixa = el("div", "conferencia__fala");
    const dito = el("div", "conferencia__dito");
    dito.appendChild(el("span", "conferencia__quem", `${f.falante} · ${relogioDoTocador(f.inicio)}`));
    const { texto, cortado } = resumoDaFala(f.texto);
    const q = el("q", null, texto);
    dito.append(" ", q);
    if (cortado) {
      const tudo = el("button", "conferencia__ver-tudo", "ver tudo");
      tudo.type = "button";
      tudo.addEventListener("click", () => { q.textContent = f.texto; tudo.remove(); });
      dito.append(" ", tudo);
    }
    const ouvirB = el("button", "conferencia__ouvir", "Ouvir");
    ouvirB.type = "button";
    ouvirB.setAttribute("aria-label", `Ouvir ${f.falante} em ${relogioDoTocador(f.inicio)}`);
    ouvirB.addEventListener("click", () => tocar(f));
    caixa.append(dito, ouvirB);
    return caixa;
  }

  /** Corrigir no lugar do item, ou acrescentar um. Cancelar não manda nada. */
  function editor(item) {
    const novo = item.id == null;
    const form = el("form", "conferencia__item conferencia__editor");
    const campo = (rotulo, controle, largo = false) => {
      const l = el("label", largo ? "conferencia__largo" : null);
      l.append(rotulo, controle);
      return l;
    };
    const entrada = (valor) => { const i = el("input"); i.type = "text"; i.value = valor || ""; return i; };
    const escolha = (opcoes, valor) => {
      const s = el("select");
      for (const [v, t] of opcoes) { const o = el("option", null, t); o.value = v; s.appendChild(o); }
      s.value = valor;
      return s;
    };

    const tipoInicial = item.tipo === "a_confirmar" ? "" : item.tipo;
    const grupoS = escolha([
      ...(item.tipo === "a_confirmar" ? [["", "Escolha o destino…"]] : []),
      ["resolvido", "Resolvido"], ["pendente", "Pendente"],
    ], tipoInicial);
    const texto = el("textarea");
    texto.value = item.texto || "";
    texto.required = true;
    const tema = entrada(item.tema);
    const lado = escolha([["", "—"], ["nosso", nomeDoLado("nosso")], ["cliente", nomeDoLado("cliente")]], item.lado || "");
    const resp = entrada(item.responsavel);
    const prazo = entrada(item.prazo);

    const cTema = campo("Tema", tema);
    const cLado = campo("Lado", lado);
    const cResp = campo("Responsável", resp);
    const cPrazo = campo("Prazo", prazo);
    const ajustar = () => {
      const t = grupoS.value;
      cTema.hidden = t !== "resolvido";
      cLado.hidden = cResp.hidden = cPrazo.hidden = t !== "pendente";
    };
    grupoS.addEventListener("change", ajustar);

    form.append(campo("Grupo", grupoS), cTema, cLado, cResp, cPrazo, campo("Texto", texto, true));
    if (item.tipo === "a_confirmar" && item.motivo) form.appendChild(el("p", "conferencia__motivo conferencia__largo", `Por quê: ${item.motivo}`));
    ajustar();

    const acoes = el("div", "conferencia__acoes conferencia__largo");
    const salvar = el("button", "aa-btn aa-btn-primario aa-btn--pequeno", novo ? "Acrescentar" : "Salvar");
    salvar.type = "submit";
    acoes.append(salvar, botao("Cancelar", "aa-btn-texto aa-btn--pequeno", () => { editando = null; desenhar(); }));
    form.appendChild(acoes);

    form.addEventListener("submit", (e) => {
      e.preventDefault();
      const t = grupoS.value;
      if (!t) { erro = { texto: "Escolha se o item é resolvido ou pendente." }; desenhar(); return; }
      const mudanca = { acao: novo ? "adicionar" : "corrigir", item: item.id ?? undefined, tipo: t, texto: texto.value };
      if (t === "resolvido") mudanca.tema = tema.value;
      if (t === "pendente") Object.assign(mudanca, { lado: lado.value, responsavel: resp.value, prazo: prazo.value });
      // Corrigido, volta ao cartão do mesmo item; acrescentado, vai ao novo.
      const antes = new Set(r.conferencia.itens.map((i) => i.id));
      mudar(mudanca).then((ok) => {
        const nascido = ok && novo ? r.conferencia.itens.find((i) => !antes.has(i.id)) : null;
        if (nascido) ir(nascido.id);
      });
    });
    queueMicrotask(() => texto.focus());
    return form;
  }

  // ───────────────────────────────────────── o projeto (passo 2)

  /**
   * A ligação do item a um item aberto do projeto: sugerida pelo app ou pelo
   * Claude, e só vale confirmada — o app nunca fecha nem cobra nada sozinho.
   */
  function ligacao(item) {
    const abertos = sugestoes?.abertos || [];
    if (escolhendo === item.id) return escolherAlvo(item, abertos);
    if (!item.liga) {
      if (abertos.length === 0 || item.tipo === "a_confirmar") return null;
      const b = el("button", "conferencia__ver-tudo", "ligar a um item aberto do projeto");
      b.type = "button";
      b.addEventListener("click", () => { escolhendo = item.id; desenhar(); });
      const p = el("p", "conferencia__liga");
      p.appendChild(b);
      return p;
    }
    const box = el("div", `conferencia__liga${item.liga.confirmada ? "" : " conferencia__liga--proposta"}`);
    box.appendChild(el("span", null, fraseDaLigacao(item.liga)));
    const acoes = el("span", "conferencia__acoes");
    if (!item.liga.confirmada) {
      acoes.appendChild(botao("Confirmar", "aa-btn-secundario aa-btn--pequeno", () => mudar({
        acao: "ligar", item: item.id, reuniao_alvo: item.liga.reuniao, item_alvo: item.liga.item, como: item.liga.como,
      })));
      acoes.appendChild(botao("É outro item", "aa-btn-texto aa-btn--pequeno", () => mudar({ acao: "desligar", item: item.id })));
      acoes.appendChild(botao("Escolher outro", "aa-btn-texto aa-btn--pequeno", () => { escolhendo = item.id; desenhar(); }));
    } else {
      acoes.appendChild(botao("Desfazer", "aa-btn-texto aa-btn--pequeno", () => mudar({ acao: "desligar", item: item.id })));
    }
    box.appendChild(acoes);
    return box;
  }

  function escolherAlvo(item, abertos) {
    const form = el("form", "conferencia__liga conferencia__editor");
    const alvo = el("select");
    for (const a of abertos) {
      const o = el("option", null, `${a.tipo === "decisao" ? "Decisão" : "Pendente"} de ${a.nasceu_em.slice(8, 10)}/${a.nasceu_em.slice(5, 7)}: ${a.texto}`);
      o.value = a.ref;
      alvo.appendChild(o);
    }
    const como = el("select");
    for (const [v, t] of [["continua", "continua"], ["fecha", "fecha"], ["revisa", "revê"]]) {
      const o = el("option", null, t); o.value = v; como.appendChild(o);
    }
    como.value = item.tipo === "resolvido" ? "fecha" : "continua";
    const l1 = el("label", "conferencia__largo"); l1.append("Este item…", como);
    const l2 = el("label", "conferencia__largo"); l2.append("…o item do projeto", alvo);
    const acoes = el("div", "conferencia__acoes conferencia__largo");
    const ok = el("button", "aa-btn aa-btn-primario aa-btn--pequeno", "Ligar");
    ok.type = "submit";
    acoes.append(ok, botao("Cancelar", "aa-btn-texto aa-btn--pequeno", () => { escolhendo = null; desenhar(); }));
    form.append(l1, l2, acoes);
    form.addEventListener("submit", (e) => {
      e.preventDefault();
      const ref = alvo.value;
      const corte = ref.lastIndexOf("#");
      escolhendo = null;
      mudar({ acao: "ligar", item: item.id, reuniao_alvo: ref.slice(0, corte), item_alvo: ref.slice(corte + 1), como: como.value });
    });
    return form;
  }

  /**
   * A data do prazo dito: proposta pelo app ("sexta" dita em 20/10 é 23/10), e
   * só vale confirmada. Sem data, a pendência nunca aparece como vencida.
   */
  function dataDoPrazo(item) {
    if (!item.prazo && !item.prazo_em) return null;
    const box = el("div", "conferencia__prazo");
    if (datando === item.id) {
      const form = el("form", "conferencia__acoes");
      const d = el("input");
      d.type = "date";
      d.value = item.prazo_em || "";
      const ok = el("button", "aa-btn aa-btn-primario aa-btn--pequeno", "Pôr a data");
      ok.type = "submit";
      form.append(d, ok, botao("Cancelar", "aa-btn-texto aa-btn--pequeno", () => { datando = null; desenhar(); }));
      form.addEventListener("submit", (e) => { e.preventDefault(); datando = null; mudar({ acao: "prazo-em", item: item.id, prazo_em: d.value }); });
      box.appendChild(form);
      return box;
    }
    if (item.prazo_em) {
      box.append(el("span", null, `vence em ${dataPorExtenso(item.prazo_em)}`),
                 botao("Mudar", "aa-btn-texto aa-btn--pequeno", () => { datando = item.id; desenhar(); }));
      return box;
    }
    const proposta = sugestoes?.sugestoes?.find((x) => x.item === item.id);
    if (proposta) {
      box.append(el("span", null, `“${item.prazo}” vence em ${dataPorExtenso(proposta.prazo_em)}?`),
                 botao("Confirmar", "aa-btn-secundario aa-btn--pequeno",
                   () => mudar({ acao: "prazo-em", item: item.id, prazo_em: proposta.prazo_em })),
                 botao("Outra data", "aa-btn-texto aa-btn--pequeno", () => { datando = item.id; desenhar(); }));
    } else {
      box.append(el("span", null, `“${item.prazo}”, sem data`),
                 botao("Pôr data", "aa-btn-texto aa-btn--pequeno", () => { datando = item.id; desenhar(); }));
    }
    return box;
  }

  /** No fim da sequência: os itens do projeto que esta ata não mencionou. Algum fechou? */
  function painelNaoFaladas() {
    const box = el("section", "conferencia__nao-faladas");
    box.appendChild(el("p", "conferencia__estado",
      "Estes itens do projeto não apareceram nesta ata. Algum fechou? Marcar é opcional."));
    for (const a of naoFaladas) {
      const linha = el("div", "conferencia__liga");
      linha.append(el("span", null, `${a.texto} · ${a.lado === "cliente" ? nomeDoLado("cliente") : nomeDoLado("nosso")}`));
      const acoes = el("span", "conferencia__acoes");
      const marcar = (acao) => async () => {
        try {
          await pedir("projeto-acao", { cliente: g.cliente, projeto: g.projeto, mudanca_do_projeto: { acao, ref: a.ref } });
          naoFaladas = naoFaladas.filter((x) => x.ref !== a.ref);
        } catch (e) {
          erro = { texto: e.message };
        }
        desenhar();
      };
      if (a.tipo === "pendencia")
        acoes.append(botao("Concluída", "aa-btn-secundario aa-btn--pequeno", marcar("concluir")),
                     botao("Cancelada", "aa-btn-texto aa-btn--pequeno", marcar("cancelar")));
      linha.appendChild(acoes);
      box.appendChild(linha);
    }
    return box;
  }

  // ───────────────────────────────────────── concluir

  /**
   * Concluir: o bloqueio leva ao item que bloqueia, com as frases em cima do
   * cartão; o que não pede atenção e ninguém abriu é aprovado em bloco, com
   * pergunta. Devolve se a ata ficou conferida.
   */
  async function concluir() {
    const c = r.conferencia;
    const frases = bloqueios(c);
    if (frases.length > 0) {
      const primeiro = aberturaPedeAtencao(c) ? "abertura"
        : c.itens.find((i) => !fora(i) && (i.tipo === "a_confirmar"
          || (!visto(i) && (i.avisos || []).length > 0) || (i.tipo === "pendente" && !(i.lado || "").trim())))?.id;
      if (primeiro) ir(primeiro);
      erro = { texto: "Antes de concluir:", frases };
      desenhar();
      return false;
    }
    const n = emBloco(c);
    if (n > 0) {
      const ok = await confirmar(
        `Aprovar ${n === 1 ? "o item" : `os ${n} itens`} que você ainda não abriu e concluir?`,
        { titulo: "Concluir conferência", ok: "Concluir" });
      if (!ok) return false;
    }
    return (await mudar({ acao: "concluir" })) && r.conferencia.estado === "conferida";
  }

  // ───────────────────────────────────────── o resto da ata

  /** Corrigir a abertura, no lugar do cartão dela. Vazia, ela sai da ata. */
  function editorDaAbertura(c) {
    const form = el("form", "conferencia__item conferencia__editor");
    const texto = el("textarea");
    texto.value = c.abertura || "";
    const l = el("label", "conferencia__largo");
    l.append("Abertura do e-mail (vazia, a ata começa direto nos resolvidos)", texto);
    const acoes = el("div", "conferencia__acoes conferencia__largo");
    const salvar = el("button", "aa-btn aa-btn-primario aa-btn--pequeno", "Salvar");
    salvar.type = "submit";
    acoes.append(salvar, botao("Cancelar", "aa-btn-texto aa-btn--pequeno", () => { editando = null; desenhar(); }));
    form.append(l, acoes);
    form.addEventListener("submit", (e) => { e.preventDefault(); mudar({ acao: "cabecalho", abertura: texto.value }); });
    queueMicrotask(() => texto.focus());
    return form;
  }

  /** O que se escreve à mão: a próxima reunião, e a abertura quando não há uma. */
  function cabecalhoDaAta(c) {
    const temAbertura = !!(c.abertura || "").trim();
    const det = el("details", "conferencia__extra");
    det.appendChild(el("summary", null, temAbertura ? "Próxima reunião" : "Abertura e próxima reunião"));
    const form = el("form", "conferencia__editor");
    const abertura = el("textarea");
    const proxima = el("input");
    proxima.type = "text";
    proxima.value = c.proxima_reuniao || "";
    if (!temAbertura) {
      const l1 = el("label", "conferencia__largo"); l1.append("Abertura", abertura);
      form.appendChild(l1);
    }
    const l2 = el("label", "conferencia__largo"); l2.append("Próxima reunião", proxima);
    const salvar = el("button", "aa-btn aa-btn-secundario aa-btn--pequeno", "Salvar");
    salvar.type = "submit";
    form.append(l2, salvar);
    form.addEventListener("submit", (e) => {
      e.preventDefault();
      const mudanca = { acao: "cabecalho", proxima_reuniao: proxima.value };
      if (!temAbertura && abertura.value.trim()) mudanca.abertura = abertura.value;
      mudar(mudanca);
    });
    det.appendChild(form);
    return det;
  }

  function observacoes(texto) {
    const det = el("details", "ata__observacoes");
    det.appendChild(el("summary", null, "O que a conferência automática tirou ou marcou"));
    const lista = el("ul", "conferencia__observacoes");
    for (const linha of texto.split(/\r?\n/)) {
      if (linha.startsWith("- ")) lista.appendChild(el("li", null, linha.slice(2)));
    }
    det.appendChild(lista);
    return det;
  }

  // ───────────────────────────────────────── desenhar

  function alertaDoErro() {
    const a = alerta(erro.texto, "erro");
    if (erro.frases) {
      const ul = el("ul", "conferencia__bloqueios");
      for (const f of erro.frases) ul.appendChild(el("li", null, f));
      a.appendChild(ul);
    }
    return a;
  }

  function desenhar() {
    if (naSequencia) desenharSequencia(r.conferencia);
    else desenharAba(r.conferencia);
  }

  /** A aba: o estado e o próximo passo em cima, e a ata para ler. */
  function desenharAba(c) {
    const raiz = el("div", "conferencia");
    raiz.appendChild(topo(c));
    if (erro) raiz.appendChild(alertaDoErro());
    if (r.ata_velha) {
      raiz.appendChild(alerta("A transcrição foi corrigida depois que esta ata foi escrita. Vale refazer.", "atencao"));
    }
    // A mesma leitura das outras atas, sem as caixinhas: a pendência da
    // formalização se marca no projeto, e não no texto.
    const texto = el("div", "ata__texto");
    texto.append(...renderizar(r.ata || ""));
    raiz.appendChild(texto);
    raiz.appendChild(cabecalhoDaAta(c));
    if (r.observacoes) raiz.appendChild(observacoes(r.observacoes));
    corpo.replaceChildren(raiz);
  }

  /** A sequência: o cartão (ou o editor, ou o fim) e o mapa ao lado. */
  function desenharSequencia(c) {
    // O item pode ter saído da sequência por baixo (a abertura esvaziada pelo
    // editor): volta-se ao primeiro a ver.
    // Por ir(), que toca a fala, rola ao topo e leva o foco: é o mesmo que a
    // pessoa teria feito navegando até lá.
    if (atual !== "fim" && !sequencia(c).includes(atual)) return ir(primeiroAVer(c) ?? "fim");
    if (atual === "fim" && naoFaladas === null && sugestoes) {
      // Só pendências do projeto — as decisões vigentes não "fecham", e
      // perguntar delas seria ruído.
      naoFaladas = g.cliente && g.projeto ? (sugestoes.abertos || []).filter((a) => a.tipo === "pendencia") : [];
    }

    const palco = el("section", "conferencia-seq__palco");
    palco.setAttribute("aria-label", "Item em conferência");
    if (erro) palco.appendChild(alertaDoErro());
    const item = atual !== "fim" && atual !== "abertura" ? doId(atual) : null;
    if (editando?.startsWith("novo:")) {
      palco.appendChild(editor({ id: null, tipo: editando.slice(5), tema: "", texto: "", lado: "", responsavel: "", prazo: "" }));
    } else if (atual === "fim") palco.appendChild(oFim(c));
    else if (atual === "abertura") palco.appendChild(editando === "abertura" ? editorDaAbertura(c) : cartaoDaAbertura(c));
    else palco.appendChild(editando === item.id ? editor(item) : cartao(item));

    const raiz = el("div", "conferencia-seq");
    raiz.append(palco, mapa(c));
    // O foco estava aqui dentro (um botão do cartão, um passo do mapa) e o
    // replaceChildren o joga no body: quem redesenha por baixo (a resposta do
    // núcleo, as sugestões do projeto) devolve-o ao cartão. Um editor que abre
    // pede o foco ao seu campo logo depois e sobrepõe este.
    const tinhaFoco = corpo.contains(document.activeElement);
    corpo.replaceChildren(raiz);
    if (tinhaFoco) focarOCartao();

    const ids = sequencia(c);
    const { vistos, total } = andamentoDaSequencia(c);
    if (!anuncio.isConnected) corpo.before(anuncio);
    const fala = atual === "fim" ? `Fim da sequência: ${vistos} de ${total} vistos` : `Item ${ids.indexOf(atual) + 1} de ${ids.length}`;
    if (anuncio.textContent !== fala) anuncio.textContent = fala;
    aoMudarNaSequencia?.({ item: atual === "fim" ? null : ids.indexOf(atual) + 1, total, vistos });
  }

  desenhar();
  return { sair };
}
