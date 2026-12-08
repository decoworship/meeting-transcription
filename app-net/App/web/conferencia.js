// A conferência da ata de formalização, item por item, na aba Ata (atas.js).
//
// Cada item mostra a fala de onde saiu, com Ouvir; a pessoa aprova, corrige ou
// tira, e acrescenta o que faltou. Concluir pede um a um só o que é suspeito —
// item com aviso e item a confirmar — e aprova o resto em bloco. Ver o desenho
// em docs/superpowers/specs/2026-11-11-ata-conferida-design.md §6.
//
// Toda a regra mora no núcleo (Nucleo/Atas/RevisaoDaAta.cs): cada ação vai pela
// op "conferencia" e a tela se redesenha com o que voltou. As contas da tela
// estão em conferencia-regras.js, testadas fora do navegador.
//
// Tudo com nós, nunca innerHTML: o texto vem de um modelo.

import { pedir } from "/ponte.js";
import { alerta, confirmar } from "/pecas.js";
import { ouvir } from "/tocador.js";
import { relogioDoTocador } from "/reuniao-regras.js";
import { botoesDaAta, copiarAta } from "/atas.js";
import {
  GRUPOS, visto, fora, aberturaPedeAtencao, contagens, filtrar, bloqueios, emBloco, estadoDoTopo,
  linhaDoItem, resumoDaFala, minutosDaConferencia, fraseDaLigacao, dataPorExtenso,
} from "/conferencia-regras.js";

const FILTROS = [
  ["todos", "Todos", "itens"],
  ["atencao", "Pedem atenção", "atencao"],
  ["faltam", "Faltam ver", "faltam"],
];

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

/**
 * Desenha a conferência em `corpo`.
 *
 * @param resposta a resposta da op "ata": `ata` (o ata.md limpo, que é o que se
 *   copia), `conferencia`, `nomes`, `ata_velha`, `observacoes`.
 * @param recarregar relê a aba inteira — quando a ata mudou por baixo.
 * @param aoMudar recebe o registro a cada resposta do núcleo, para o selo da aba.
 */
export function montarConferencia(corpo, g, resposta, { recarregar, aoMudar } = {}) {
  let r = resposta;
  let filtro = "todos";
  let editando = null;          // id do item em edição, ou "novo:resolvido" / "novo:pendente"
  let erro = null;              // { texto, frases? }
  let ocupado = false;

  // O passo 2: o que está aberto no projeto e a data proposta de cada prazo.
  // Lido uma vez — o registro do projeto passa pelo acervo inteiro.
  let sugestoes = null;         // { sugestoes: [{ item, prazo_em }], abertos: [itens do projeto] }
  let escolhendo = null;        // id do item escolhendo a que ligar
  let datando = null;           // id do pendente pondo outra data
  let naoFaladas = null;        // os abertos do projeto que esta ata não mencionou, ao concluir
  let naoFaladasVistas = false;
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

  async function mudar(mudanca) {
    if (ocupado) return;
    ocupado = true;
    try {
      r = await pedir("conferencia", { gravacao: g.caminho, mudanca });
      erro = null;
      editando = null;
      aoMudar?.(r.conferencia);
    } catch (e) {
      erro = { texto: e.message };
      // A ata mudou por baixo (refeita, ou uma proposta usada): o id que a tela
      // tem não aponta mais para nada, e o certo é reler, não adivinhar.
      if (e.message.includes("não existe mais")) {
        ocupado = false;
        recarregar?.();
        return;
      }
    } finally {
      ocupado = false;
    }
    desenhar();
  }

  // ───────────────────────────────────────── o topo

  function topo(c) {
    const raiz = el("div", "conferencia__topo");
    const n = contagens(c);

    const linha = el("div", "conferencia__cabeca");
    let frase = estadoDoTopo(c);
    const minutos = minutosDaConferencia(c);
    if (c.estado === "conferida" && minutos != null) {
      frase += ` · conferida em ${minutos < 1 ? "menos de 1 min" : `${Math.round(minutos)} min`}`;
    }
    const estado = el("p", "conferencia__estado", frase);
    linha.append(estado, ...botoesDaAta(() => r.ata || "", g, linha));
    if (c.estado !== "conferida") {
      linha.append(botao("Concluir conferência", "aa-btn-primario", concluir));
    } else {
      const abrir = botao("Abrir no e-mail", "aa-btn-primario", abrirNoEmail);
      // O botão principal da reunião clica neste, depois de mostrar a aba.
      abrir.dataset.acao = "abrir-no-email";
      linha.append(abrir);
      linha.append(botao("Marcar como enviada", "aa-btn-secundario", () => mudar(
        emailAberto ? { acao: "enviada", modo: "mailto", para: emailAberto.para } : { acao: "enviada" })));
    }
    raiz.appendChild(linha);
    if (c.estado === "conferida" && emailAberto) raiz.appendChild(avisoDoEmail());

    const barra = el("div", "conferencia__andamento");
    barra.setAttribute("role", "progressbar");
    barra.setAttribute("aria-label", "Itens vistos");
    barra.setAttribute("aria-valuemin", "0");
    barra.setAttribute("aria-valuemax", String(n.itens));
    barra.setAttribute("aria-valuenow", String(n.vistos));
    const cheio = el("i");
    cheio.style.width = `${n.itens > 0 ? Math.round((n.vistos / n.itens) * 100) : 0}%`;
    barra.appendChild(cheio);
    raiz.appendChild(barra);

    const filtros = el("div", "conferencia__filtros");
    filtros.setAttribute("role", "group");
    filtros.setAttribute("aria-label", "Mostrar");
    for (const [id, rotulo, conta] of FILTROS) {
      const b = el("button", "conferencia__filtro");
      b.type = "button";
      b.setAttribute("aria-pressed", String(filtro === id));
      b.append(`${rotulo} `, el("b", null, String(n[conta])));
      b.addEventListener("click", () => { filtro = id; desenhar(); });
      filtros.appendChild(b);
    }
    raiz.appendChild(filtros);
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
      "O programa de e-mail abriu com os destinatários e o assunto. Cole o texto no corpo (Ctrl+V)."));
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

  // ───────────────────────────────────────── os grupos e os itens

  function grupo(c, tipo, titulo) {
    const doTipo = c.itens.filter((i) => i.tipo === tipo);
    const itens = filtrar(doTipo, filtro);
    if (tipo === "a_confirmar" && doTipo.length === 0) return null;

    const sec = el("section", "conferencia__grupo");
    const cab = el("div", "conferencia__grupo-cabeca");
    cab.append(el("h3", null, titulo), el("span", null, String(doTipo.filter((i) => !fora(i)).length)));
    sec.appendChild(cab);
    if (tipo === "a_confirmar") {
      sec.appendChild(el("p", "conferencia__dica",
        "Parecem decisão e não têm a fala em que o outro lado concorda. Cada um precisa de destino."));
    }

    for (const item of itens) sec.appendChild(editando === item.id ? editor(item) : cartao(item));

    if (tipo !== "a_confirmar") {
      if (editando === `novo:${tipo}`) {
        sec.appendChild(editor({ id: null, tipo, tema: "", texto: "", lado: "", responsavel: "", prazo: "" }));
      } else {
        const mais = el("button", "conferencia__mais", tipo === "resolvido" ? "Adicionar resolvido" : "Adicionar pendente");
        mais.type = "button";
        mais.addEventListener("click", () => { editando = `novo:${tipo}`; desenhar(); });
        sec.appendChild(mais);
      }
    }
    return sec;
  }

  function cartao(item) {
    const art = el("article", "conferencia__item");
    art.dataset.id = item.id;
    if (fora(item)) art.classList.add("conferencia__item--retirado");
    else if (visto(item)) art.classList.add("conferencia__item--visto");
    else if ((item.avisos || []).length > 0 || item.tipo === "a_confirmar") art.classList.add("conferencia__item--atencao");

    const marca = el("span", "conferencia__marca", visto(item) && !fora(item) ? "✓" : "");
    marca.setAttribute("aria-hidden", "true");

    const resto = el("div", "conferencia__resto");
    const texto = el("p", "conferencia__texto", linhaDoItem(item, nomes()));
    // O lado em etiqueta só quando a linha diz um nome: sem nome, a própria
    // linha já sai com o nome do lado.
    if (item.tipo === "pendente" && item.lado && (item.responsavel || "").trim()) {
      texto.appendChild(el("span", `conferencia__lado conferencia__lado--${item.lado}`, nomeDoLado(item.lado)));
    }
    resto.appendChild(texto);

    const etiquetas = [];
    if (fora(item)) etiquetas.push("tirado da ata");
    else if (item.revisao === "corrigido") etiquetas.push("corrigido");
    if (item.origem === "manual") etiquetas.push("acrescentado à mão");
    if (etiquetas.length) resto.appendChild(el("p", "conferencia__etiqueta", etiquetas.join(" · ")));

    if (item.tipo === "a_confirmar") {
      resto.appendChild(el("p", "conferencia__motivo",
        item.motivo ? `Por quê: ${item.motivo}` : "Não há fala em que o outro lado concorda."));
    }
    if (!fora(item)) {
      const liga = ligacao(item);
      if (liga) resto.appendChild(liga);
      const prazo = item.tipo === "pendente" ? dataDoPrazo(item) : null;
      if (prazo) resto.appendChild(prazo);
    }
    if (!visto(item) || fora(item)) {
      for (const a of item.avisos || []) resto.appendChild(el("p", "conferencia__aviso", a.texto));
    }
    for (const f of item.falas || []) resto.appendChild(fala(f));

    const acoes = el("div", "conferencia__acoes");
    if (fora(item)) {
      acoes.appendChild(botao("Trazer de volta", "aa-btn-texto aa-btn--pequeno",
        () => mudar({ acao: "repor", item: item.id })));
    } else {
      if (item.tipo !== "a_confirmar" && item.revisao !== "aprovado") {
        acoes.appendChild(botao("Aprovar", "aa-btn-secundario aa-btn--pequeno",
          () => mudar({ acao: "aprovar", item: item.id })));
      }
      acoes.appendChild(botao(item.tipo === "a_confirmar" ? "Dar destino" : "Corrigir", "aa-btn-texto aa-btn--pequeno",
        () => { editando = item.id; desenhar(); }));
      acoes.appendChild(botao("Tirar", "aa-btn-texto aa-btn--pequeno",
        () => mudar({ acao: "tirar", item: item.id })));
    }
    resto.appendChild(acoes);

    art.append(marca, resto);
    return art;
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
    ouvirB.addEventListener("click", () => {
      ouvir(g, f.inicio).catch((e) => { erro = { texto: `sem áudio: ${e.message}` }; desenhar(); });
    });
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
      mudar(mudanca);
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

  /** Ao concluir: os itens do projeto que esta ata não mencionou. Algum fechou? */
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
    box.appendChild(el("div", "conferencia__acoes")).append(
      botao("Seguir e concluir", "aa-btn-primario aa-btn--pequeno", () => { naoFaladas = null; naoFaladasVistas = true; concluir(); }),
      botao("Voltar à ata", "aa-btn-texto aa-btn--pequeno", () => { naoFaladas = null; desenhar(); }));
    return box;
  }

  // ───────────────────────────────────────── concluir

  async function concluir() {
    const c = r.conferencia;
    const frases = bloqueios(c);
    if (frases.length > 0) {
      erro = { texto: "Antes de concluir:", frases };
      // Mostra tudo, para o item suspeito não ficar escondido atrás de um filtro.
      filtro = "todos";
      desenhar();
      const primeiro = aberturaPedeAtencao(c) ? { id: "abertura" }
        : c.itens.find((i) => !fora(i) && (i.tipo === "a_confirmar"
          || (!visto(i) && (i.avisos || []).length > 0) || (i.tipo === "pendente" && !(i.lado || "").trim())));
      corpo.querySelector(`[data-id="${primeiro?.id}"]`)?.scrollIntoView({ block: "center", behavior: "smooth" });
      return;
    }
    // Só pendências do projeto que esta ata não alcançou — as decisões vigentes
    // não "fecham", e perguntar delas seria ruído.
    const pendentesDoProjeto = (sugestoes?.abertos || []).filter((a) => a.tipo === "pendencia");
    if (!naoFaladasVistas && pendentesDoProjeto.length > 0 && g.cliente && g.projeto) {
      naoFaladas = pendentesDoProjeto;
      desenhar();
      corpo.querySelector(".conferencia__nao-faladas")?.scrollIntoView({ block: "start", behavior: "smooth" });
      return;
    }
    const n = emBloco(c);
    if (n > 0) {
      const ok = await confirmar(
        `Aprovar ${n === 1 ? "o item" : `os ${n} itens`} que você ainda não abriu e concluir?`,
        { titulo: "Concluir conferência", ok: "Concluir" });
      if (!ok) return;
    }
    mudar({ acao: "concluir" });
  }

  // ───────────────────────────────────────── o resto da ata

  /**
   * A abertura, no topo, como um item a conferir: ela vai ao cliente e não cita
   * fala — no caminho do Claude é texto livre, sem conferência automática.
   * Escondida num recolhido, dava para concluir sem ninguém a ter lido.
   */
  function cartaoDaAbertura(c) {
    if (editando === "abertura") {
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

    const atencao = aberturaPedeAtencao(c);
    const art = el("article", `conferencia__item ${atencao ? "conferencia__item--atencao" : "conferencia__item--visto"}`);
    art.dataset.id = "abertura";
    const marca = el("span", "conferencia__marca", atencao ? "" : "✓");
    marca.setAttribute("aria-hidden", "true");
    const resto = el("div", "conferencia__resto");
    resto.appendChild(el("p", "conferencia__etiqueta", "Abertura do e-mail"));
    resto.appendChild(el("p", "conferencia__texto", c.abertura));
    if (atencao) resto.appendChild(el("p", "conferencia__aviso", "Não cita fala: confira antes de mandar."));
    const acoes = el("div", "conferencia__acoes");
    if (atencao) {
      acoes.appendChild(botao("Aprovar", "aa-btn-secundario aa-btn--pequeno", () => mudar({ acao: "aprovar-abertura" })));
    }
    acoes.append(
      botao("Corrigir", "aa-btn-texto aa-btn--pequeno", () => { editando = "abertura"; desenhar(); }),
      botao("Tirar", "aa-btn-texto aa-btn--pequeno", () => mudar({ acao: "cabecalho", abertura: "" })));
    resto.appendChild(acoes);
    art.append(marca, resto);
    return art;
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

  function desenhar() {
    const c = r.conferencia;
    const raiz = el("div", "conferencia");
    raiz.appendChild(topo(c));

    if (erro) {
      const a = alerta(erro.texto, "erro");
      if (erro.frases) {
        const ul = el("ul", "conferencia__bloqueios");
        for (const f of erro.frases) ul.appendChild(el("li", null, f));
        a.appendChild(ul);
      }
      raiz.appendChild(a);
    }
    if (r.ata_velha) {
      raiz.appendChild(alerta("A transcrição foi corrigida depois que esta ata foi escrita. Vale refazer.", "atencao"));
    }
    if (naoFaladas) raiz.appendChild(painelNaoFaladas());

    if ((c.abertura || "").trim() || editando === "abertura") raiz.appendChild(cartaoDaAbertura(c));

    for (const [tipo, titulo] of GRUPOS) {
      const sec = grupo(c, tipo, titulo);
      if (sec) raiz.appendChild(sec);
    }
    if (c.proxima_reuniao) raiz.appendChild(el("p", "conferencia__proxima", `Próxima reunião: ${c.proxima_reuniao}`));
    raiz.appendChild(cabecalhoDaAta(c));
    if (r.observacoes) raiz.appendChild(observacoes(r.observacoes));

    corpo.replaceChildren(raiz);
  }

  desenhar();
}
