// Projetos: o terceiro destino do trilho (dono, 13/11/2026). A lista dos
// projetos, e em cada um o que está aberto, com quem, desde quando, e a linha
// do tempo das decisões e entregas — tudo do registro derivado das atas
// conferidas (Nucleo/Projeto/). Ver docs/superpowers/specs/
// 2026-11-11-pendencias-do-projeto-design.md §6.
//
// Os parâmetros (clientes, projetos, vocabulário) continuam em Ajustes. Toda a
// regra mora no núcleo; as contas da tela, em projeto-regras.js.
//
// Tudo com nós, nunca innerHTML: o texto vem de atas escritas por um modelo.

import { pedir, assinar } from "/ponte.js";
import { alerta } from "/pecas.js";
import { ouvir } from "/tocador.js";
import { relogioDoTocador } from "/reuniao-regras.js";
import { markdownDoBriefing, assuntoDoBriefing } from "/briefing-regras.js";
import { htmlParaEmail } from "/ata-regras.js";
import { editorDeParametros } from "/parametros-do-projeto.js";
import { linhaDaReuniao } from "/reunioes.js";
import { agruparPorDia, hojeLocal } from "/reunioes-regras.js";
import {
  abertasPorLado, rotuloDoItem, linhaDoTempo, avisoDoPainel, frasePasso,
  opcoesDeSerie, filtrarPorSerie, painelDeProjetos, resumoDoEstadoProposto, gruposDoEstadoProposto, tiposDoProjeto,
} from "/projeto-regras.js";

const dm = (iso) => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}` : "");
const dma = (iso) => (iso ? `${iso.slice(8, 10)}/${iso.slice(5, 7)}/${iso.slice(0, 4)}` : "");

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

// ─────────────────────────────────────────────────────── a lista

const COLUNAS = [["Projeto", ""], ["Próxima reunião", ""], ["Abertas", "cliente · nós"], ["Pede atenção", ""], ["Última", ""]];

/** Uma linha do painel; a linha inteira abre o projeto, e o nome é o botão de quem usa o teclado. */
function linhaDoPainel(l, abrirProjeto) {
  const tr = el("tr", "projetos__linha");
  const nome = el("td", "projetos__nome");
  const abrir = el("button", "projetos__abrir", l.projeto || "sem projeto");
  abrir.type = "button";
  nome.append(abrir, el("span", "projetos__cliente", l.cliente || "sem cliente"));
  const proxima = el("td", l.proxima === "—" ? "projetos__mudo" : "projetos__proxima", l.proxima);
  const abertas = el("td", l.abertas ? "projetos__numero" : "projetos__numero projetos__mudo", l.abertas || "—");
  // As etiquetas moram numa caixa dentro da célula: `display: flex` na própria
  // célula a tiraria da tabela e quebraria o filete da linha.
  const atencao = el("td");
  const etiquetas = atencao.appendChild(el("div", "projetos__atencao"));
  for (const t of l.atencao) {
    const vencida = t.endsWith("vencida") || t.endsWith("vencidas");
    etiquetas.appendChild(el("span", `aa-etiqueta${vencida ? " aa-etiqueta--erro" : t === "ata a conferir" ? " aa-etiqueta--atencao" : ""}`, t));
  }
  tr.append(nome, proxima, abertas, atencao, el("td", "projetos__numero", l.ultima));
  tr.addEventListener("click", () => abrirProjeto(l.cliente, l.projeto));
  return tr;
}

/**
 * A lista dos projetos como painel, agrupada pelo que precisa de você
 * (projeto-regras.js:painelDeProjetos). Ela se desenha já com o que as gravações
 * dizem e se refaz quando a agenda responde: o painel pode levar alguns segundos
 * quando a agenda está lenta, e a tela não espera por ela.
 */
export async function telaDeProjetos({ cabecalho, tela, abrirProjeto }) {
  cabecalho("Projetos", "carregando…");
  let gravacoes;
  try {
    ({ gravacoes } = await pedir("gravacoes"));
  } catch (e) {
    tela.replaceChildren(alerta(e.message, "erro"));
    return;
  }

  const raiz = el("div", "projetos");
  tela.replaceChildren(raiz);
  const desenhar = (resumo, aviso) => {
    const painel = painelDeProjetos(gravacoes, resumo, new Date());
    cabecalho("Projetos", painel.cabecalho);
    const filhos = [];
    // Acima da tabela: abaixo dela caía fora da janela de 945×610, e é o que
    // explica o "—" da coluna da próxima reunião.
    if (aviso) filhos.push(el("p", "projetos__dica", aviso));
    if (painel.grupos.length === 0) {
      filhos.push(el("p", "projetos__vazio",
        "Nenhuma reunião tem cliente e projeto ainda. Escolha os dois ao abrir uma reunião, e o projeto aparece aqui."));
    } else {
      const tabela = el("table", "projetos__tabela");
      const cab = el("tr");
      for (const [nome, sub] of COLUNAS) {
        const th = el("th", null, nome);
        th.scope = "col";
        if (sub) th.append(el("span", "projetos__sub", sub));
        cab.appendChild(th);
      }
      tabela.appendChild(el("thead")).appendChild(cab);
      for (const g of painel.grupos) {
        const corpo = el("tbody");
        const t = el("td", null, `${g.titulo} · ${g.linhas.length}`);
        t.colSpan = COLUNAS.length;
        corpo.appendChild(el("tr", "projetos__grupo")).appendChild(t);
        for (const l of g.linhas) corpo.appendChild(linhaDoPainel(l, abrirProjeto));
        tabela.appendChild(corpo);
      }
      filhos.push(tabela);
    }
    filhos.push(el("p", "projetos__dica",
      "As pendências saem só das atas de formalização conferidas. Os parâmetros de cada projeto ficam na página dele."));
    raiz.replaceChildren(...filhos);
  };
  desenhar(null, null);

  let resumo = null;
  try {
    resumo = await pedir("painel-de-projetos");
  } catch { /* fica o que as gravações dizem */ }
  if (!raiz.isConnected) return;   // a pessoa saiu da tela enquanto a agenda pensava
  desenhar(resumo, resumo?.agenda === "desconectada"
    ? "A agenda não está conectada: a próxima reunião fica em “—”."
    : !resumo || resumo.agenda === "falhou"
      ? "A agenda não respondeu agora: a próxima reunião fica em “—”." : null);
}

// ─────────────────────────────────────────────────────── o projeto

const ABAS = [["geral", "Visão geral"], ["reunioes", "Reuniões"], ["parametros", "Parâmetros"]];

/** O mesmo casamento de nome que a lista usa: sem acento, sem caixa, sem pontuação. */
const chaveDoNome = (t) => (t || "").normalize("NFD").replace(/[\u0300-\u036f]/g, "").toLowerCase().replace(/[^a-z0-9]+/g, "-");

/**
 * A página de um projeto, em três abas na barra (como a reunião aberta): a
 * Visão geral (as pendências abertas por lado, as decisões vigentes e a linha do
 * tempo, cada item abrindo a sua história — de onde nasceu, onde foi cobrado, o
 * que revisou ou fechou, com a fala e *Ouvir*), as Reuniões do projeto e os
 * Parâmetros dele.
 *
 * @param aba "geral", "reunioes" ou "parametros". Sem ela, o projeto que ainda não
 *   tem reunião abre em Parâmetros — é o que há para fazer nele —, e o resto, na Visão geral.
 */
export async function telaDoProjeto(cliente, projeto, { cabecalho, tela, voltarAosProjetos, voltarAoProjeto,
  abrirGravacao, abasDaBarra, acoesDaBarra, briefing: aviso = null, aba: abaPedida = null, ativa = () => true }) {
  // O voltar mora na barra, como o da reunião: um jeito só, com o rótulo dizendo
  // para onde leva.
  const voltarDaBarra = { rotulo: "← Projetos", ir: voltarAosProjetos };
  // A reunião aberta daqui volta para cá, na aba de onde se saiu: o "← Reuniões"
  // de sempre levaria à lista global, com o trilho ainda em Projetos.
  const abrirReuniao = (g, abaDeVolta, opcoes = {}) => abrirGravacao(g, {
    ...opcoes, voltar: { rotulo: `← ${projeto}`, ir: () => voltarAoProjeto(abaDeVolta) } });
  cabecalho(`${cliente} › ${projeto}`, "carregando…", voltarDaBarra);
  let painel, gravacoes, proposto;
  try {
    [{ painel, estado_proposto: proposto }, { gravacoes }] = await Promise.all([
      pedir("projeto", { cliente, projeto }),
      pedir("gravacoes"),
    ]);
  } catch (e) {
    if (ativa()) tela.replaceChildren(alerta(e.message, "erro"));
    return;
  }
  // Saiu da página enquanto o núcleo respondia: desenhar agora cobriria a tela
  // para onde a pessoa já foi (barra, abas e conteúdo).
  if (!ativa()) return;
  let porNome = new Map(gravacoes.map((g) => [g.nome, g]));
  const reunioesDoProjeto = () => gravacoes
    .filter((g) => chaveDoNome(g.cliente) === chaveDoNome(cliente) && chaveDoNome(g.projeto) === chaveDoNome(projeto))
    .sort((a, b) => b.nome.localeCompare(a.nome));
  let aba = ABAS.some(([id]) => id === abaPedida) ? abaPedida
    : aviso || reunioesDoProjeto().length > 0 ? "geral" : "parametros";

  // Vindo do lembrete da véspera, a página abre na série daquela reunião.
  let serie = aviso?.serie || "todas";
  let aberto = null;          // ref do item aberto
  let form = null;            // "prazo" | "dono" | "nota" | "novo"
  let erro = null;
  let ocupado = false;
  let marcados = new Set((proposto?.itens || []).map((_, k) => k));

  // A proposta do Claude chega pelo disco, escrita por outro processo: a página
  // a procura quando a janela volta a ter foco, como a aba Ata.
  // `ativa()` é do app.js: a página é a tela atual enquanto ninguém navegou. O
  // `#tela` é um só, então olhar o que há nele não distingue esta página de outra
  // do mesmo tipo — e a assinatura da anterior redesenharia por cima da nova.
  const sair = assinar("janela", async () => {
    if (!ativa() || !tela.isConnected) { sair(); return; }
    if (form || ocupado) return;
    try {
      const [r, g] = await Promise.all([pedir("projeto", { cliente, projeto }), pedir("gravacoes")]);
      if (!ativa()) return;
      // As reuniões também: uma transcrita enquanto a janela estava de lado entra na aba Reuniões.
      gravacoes = g.gravacoes;
      porNome = new Map(gravacoes.map((x) => [x.nome, x]));
      const nova = JSON.stringify(r.estado_proposto) !== JSON.stringify(proposto);
      painel = r.painel;
      if (nova) { proposto = r.estado_proposto; marcados = new Set((proposto?.itens || []).map((_, k) => k)); }
      // Os parâmetros não leem o painel, e redesenhá-los jogaria fora o que está sendo digitado.
      if (aba !== "parametros") desenhar();
    } catch { /* fica o que estava */ }
  });

  const subtitulo = () => painel.vai_ate
    ? `Das atas conferidas até ${dma(painel.vai_ate)}`
    : "Nenhuma ata conferida ainda";

  async function agir(mudanca) {
    if (ocupado) return;
    ocupado = true;
    try {
      ({ painel } = await pedir("projeto-acao", { cliente, projeto, mudanca_do_projeto: mudanca }));
      erro = null;
      form = null;
    } catch (e) {
      erro = e.message;
    } finally {
      ocupado = false;
    }
    desenhar();
  }

  // ── o briefing antes da reunião (passo 3)

  let briefing = null;          // a resposta da op "briefing", quando aberto
  let briefingDaSerie = null;   // a série para a qual ele foi montado
  const tirados = new Set();    // só deste texto: morre ao sair da página
  let abertura = "";

  /** A série do filtro, como o núcleo a entende: "todas" e "avulsas" são o projeto todo. */
  const serieDoBriefing = () => (serie === "todas" || serie === "avulsas" ? null : serie);

  async function abrirBriefing() {
    try {
      ({ briefing } = await pedir("briefing", { cliente, projeto, serie: serieDoBriefing() }));
      briefingDaSerie = serieDoBriefing();
      tirados.clear();
    } catch (e) {
      erro = e.message;
    }
    desenhar();
  }

  /** A prévia do texto: as mesmas construções da ata, em nós. */
  function previa(markdown) {
    const box = el("div", "projeto__previa ata__texto");
    let lista = null;
    for (const linha of markdown.split("\n")) {
      if (linha.startsWith("- ")) {
        if (!lista) { lista = el("ul"); box.appendChild(lista); }
        lista.appendChild(el("li", null, linha.slice(2)));
        continue;
      }
      lista = null;
      if (!linha.trim()) continue;
      const p = el("p");
      const negrito = /^\*\*(.*)\*\*$/.exec(linha);
      if (negrito) p.appendChild(el("strong", null, negrito[1])); else p.textContent = linha;
      box.appendChild(p);
    }
    return box;
  }

  /**
   * O briefing: o que mandar aos convidados antes da reunião. Quem o abre é o
   * botão da barra ("Preparar o briefing"); a seção só existe com ele aberto. Sai do registro,
   * sem modelo; a pessoa tira o que não quer só deste texto, escreve uma abertura
   * se quiser, e copia. Os avisos ficam aqui, e nunca no que se copia.
   */
  function painelDoBriefing() {
    const s = secao("Briefing", serieDoBriefing() ? `da série ${painel.series.find((x) => x.chave === serie)?.nome ?? ""}` : "do projeto");
    if (briefingDaSerie !== serieDoBriefing()) { abrirBriefing(); return s; }
    for (const a of briefing.avisos) s.appendChild(alerta(a, "atencao"));
    if (!briefing.tem_o_que_dizer) {
      s.appendChild(el("p", "projeto__vazio", "Nada aberto neste projeto."));
      return s;
    }
    for (const sec of briefing.secoes) {
      s.appendChild(el("h3", "projeto__briefing-titulo", sec.titulo));
      for (const i of sec.itens) {
        const l = el("label", "projeto__briefing-item");
        const c = el("input");
        c.type = "checkbox";
        c.checked = !tirados.has(i.ref);
        c.addEventListener("change", () => { if (c.checked) tirados.delete(i.ref); else tirados.add(i.ref); desenhar(); });
        l.append(c, el("span", null, i.texto));
        s.appendChild(l);
      }
    }
    const lab = el("label", "projeto__briefing-abertura");
    const entrada = el("input");
    entrada.type = "text";
    entrada.value = abertura;
    entrada.placeholder = "Ex.: Segue a posição para a reunião de amanhã.";
    entrada.addEventListener("change", () => { abertura = entrada.value; desenhar(); });
    lab.append("Abertura (opcional)", entrada);
    s.appendChild(lab);

    const markdown = markdownDoBriefing(briefing, { tirados, abertura });
    s.appendChild(previa(markdown));

    // O assunto é o da reunião que o lembrete anunciou, quando é dela; senão, a
    // série ou o projeto, com a data de hoje.
    const doAviso = aviso && (aviso.serie || null) === serieDoBriefing();
    const titulo = doAviso ? aviso.titulo
      : serieDoBriefing() ? painel.series.find((x) => x.chave === serie)?.nome ?? projeto : projeto;
    const hoje = new Date();
    const iso = doAviso ? aviso.inicio.slice(0, 10)
      : `${hoje.getFullYear()}-${String(hoje.getMonth() + 1).padStart(2, "0")}-${String(hoje.getDate()).padStart(2, "0")}`;
    const assunto = assuntoDoBriefing(titulo, iso);
    const linhaAssunto = el("p", "projeto__rotulo", `Assunto: ${assunto}`);
    s.appendChild(linhaAssunto);

    const acoes = el("div", "projeto__acoes");
    const copiar = botao("Copiar", "aa-btn-primario aa-btn--pequeno", async () => {
      try {
        await navigator.clipboard.write([new ClipboardItem({
          "text/html": new Blob([htmlParaEmail(markdown)], { type: "text/html" }),
          "text/plain": new Blob([markdown], { type: "text/plain" }),
        })]);
      } catch {
        await navigator.clipboard.writeText(markdown).catch(() => {});
      }
      copiar.textContent = "Copiado";
      setTimeout(() => { copiar.textContent = "Copiar"; }, 1500);
    });
    const copiarAssunto = botao("Copiar assunto", "aa-btn-texto aa-btn--pequeno", async () => {
      await navigator.clipboard.writeText(assunto).catch(() => {});
      copiarAssunto.textContent = "Copiado";
      setTimeout(() => { copiarAssunto.textContent = "Copiar assunto"; }, 1500);
    });
    acoes.append(copiar, copiarAssunto, botao("Fechar", "aa-btn-texto aa-btn--pequeno", () => { briefing = null; desenhar(); }));
    s.appendChild(acoes);
    return s;
  }

  // ── o estado que o Claude propôs

  async function decidirProposta(op) {
    if (ocupado) return;
    ocupado = true;
    try {
      const r = await pedir(op, { cliente, projeto, aceitos: [...marcados] });
      painel = r.painel;
      proposto = r.estado_proposto;
      erro = null;
    } catch (e) {
      erro = e.message;
    } finally {
      ocupado = false;
    }
    desenhar();
  }

  /**
   * "O Claude propôs o estado deste projeto": cada item com a origem e a fala,
   * marcado para aceitar. Nada entra no projeto sem *Aceitar*.
   */
  function painelDaProposta() {
    const box = el("section", "projeto__proposta");
    const cab = el("div", "projeto__secao-cab");
    cab.append(el("h2", null, "O Claude propôs o estado deste projeto"), el("span", null, resumoDoEstadoProposto(proposto)));
    box.appendChild(cab);
    box.appendChild(el("p", "projeto__vazio",
      "Desmarque o que não vale e aceite o resto. Os itens entram como trazidos pelo Claude, na data em que "
      + "nasceram; o que foi entregue entra já concluído. Depois, eles se corrigem como os outros."));
    for (const [titulo, itens] of gruposDoEstadoProposto(proposto)) {
      box.appendChild(el("h3", null, titulo));
      for (const x of itens) {
        const linha = el("label", "projeto__proposto");
        const caixa = el("input");
        caixa.type = "checkbox";
        caixa.checked = marcados.has(x.indice);
        caixa.addEventListener("change", () => {
          if (caixa.checked) marcados.add(x.indice); else marcados.delete(x.indice);
          aceitar.textContent = `Aceitar os marcados (${marcados.size})`;
        });
        const o = el("span", "projeto__o-que");
        o.appendChild(el("span", "projeto__texto", x.tipo === "resolvido" && x.tema ? `${x.tema}: ${x.texto}` : x.texto));
        const partes = [];
        if (x.lado) partes.push(x.lado === "cliente" ? "do cliente" : "nosso");
        if (x.responsavel) partes.push(x.responsavel);
        if (x.prazo) partes.push(`prazo: ${x.prazo}`);
        partes.push(`desde ${dma(x.desde)}`);
        if (x.fechou_em) partes.push(`${x.estado === "cancelada" ? "cancelada" : "entregue"} em ${dma(x.fechou_em)}`);
        const g = x.reuniao ? porNome.get(x.reuniao) : null;
        if (g) partes.push(`da reunião de ${dm(g.nome.slice(0, 10))}`);
        o.appendChild(el("span", "projeto__rotulo", partes.join(" · ")));
        for (const f of x.falas || []) {
          const prova = el("span", "projeto__fala");
          prova.append(el("span", "projeto__quem", `${f.falante} · ${relogioDoTocador(f.inicio)}`), " ", el("q", null, f.texto));
          if (g) {
            const b = el("button", "projeto__ouvir", "Ouvir");
            b.type = "button";
            b.addEventListener("click", (e) => { e.preventDefault(); ouvir(g, f.inicio).catch(() => {}); });
            prova.appendChild(b);
          }
          o.appendChild(prova);
        }
        for (const a of x.avisos || []) o.appendChild(el("span", "projeto__aviso", a));
        linha.append(caixa, o);
        box.appendChild(linha);
      }
    }
    const acoes = el("div", "projeto__acoes");
    const aceitar = botao(`Aceitar os marcados (${marcados.size})`, "aa-btn-primario aa-btn--pequeno",
      () => decidirProposta("estado-proposto-aceitar"));
    acoes.append(aceitar, botao("Descartar a proposta", "aa-btn-texto aa-btn--pequeno",
      () => decidirProposta("estado-proposto-descartar")));
    box.appendChild(acoes);
    return box;
  }

  // ── a história de um item: o rastreio

  function historia(item) {
    const ol = el("ol", "projeto__historia");
    for (const p of item.historia) {
      const li = el("li", "projeto__passo");
      li.appendChild(el("span", "projeto__quando", dm(p.em)));
      const o = el("div", "projeto__o-que");
      const frase = el("span", p.tipo === "nota" ? "projeto__nota" : "projeto__frase", frasePasso(p));
      o.appendChild(frase);
      const g = p.reuniao ? porNome.get(p.reuniao) : null;
      if (g) {
        const ir = el("button", "projeto__reuniao", `na reunião de ${dm(g.nome.slice(0, 10))}${g.titulo ? ` · ${g.titulo}` : ""}`);
        ir.type = "button";
        ir.addEventListener("click", () => abrirReuniao(g, "geral", { aba: "ata" }));
        o.appendChild(ir);
      }
      for (const f of p.falas || []) {
        const prova = el("div", "projeto__fala");
        prova.append(el("span", "projeto__quem", `${f.falante} · ${relogioDoTocador(f.inicio)}`), " ", el("q", null, f.texto));
        if (g) {
          const ouvirB = el("button", "projeto__ouvir", "Ouvir");
          ouvirB.type = "button";
          ouvirB.addEventListener("click", () => ouvir(g, f.inicio).catch((e) => { erro = `sem áudio: ${e.message}`; desenhar(); }));
          prova.appendChild(ouvirB);
        }
        o.appendChild(prova);
      }
      li.appendChild(o);
      ol.appendChild(li);
    }
    return ol;
  }

  function formulario(item) {
    const f = el("form", "projeto__form");
    const campo = (rotulo, controle, largo = false) => {
      const l = el("label", largo ? "projeto__largo" : null);
      l.append(rotulo, controle);
      return l;
    };
    const entrada = (valor, tipo = "text") => { const i = el("input"); i.type = tipo; i.value = valor || ""; return i; };
    const escolha = (opcoes, valor) => {
      const s = el("select");
      for (const [v, t] of opcoes) { const o = el("option", null, t); o.value = v; s.appendChild(o); }
      s.value = valor;
      return s;
    };
    let mudanca;
    if (form === "prazo") {
      const prazo = entrada(item.prazo), data = entrada(item.prazo_em, "date");
      f.append(campo("Como foi dito", prazo), campo("Data, para dizer quando venceu", data));
      mudanca = () => ({ acao: "prazo", ref: item.ref, prazo: prazo.value, prazo_em: data.value });
    } else if (form === "dono") {
      const resp = entrada(item.responsavel);
      const lado = escolha([["cliente", "Do cliente"], ["nosso", "Do nosso lado"]], item.lado || "nosso");
      f.append(campo("Responsável", resp), campo("Lado", lado));
      mudanca = () => ({ acao: "responsavel", ref: item.ref, responsavel: resp.value, lado: lado.value });
    } else if (form === "nota") {
      const texto = el("textarea");
      texto.rows = 2;
      f.append(campo("Nota interna: fica só neste app, e nunca vai ao cliente nem ao Claude", texto, true));
      mudanca = () => ({ acao: "nota", ref: item.ref, texto: texto.value });
    } else {
      const tipo = escolha([["pendente", "Pendente"], ["resolvido", "Decisão"]], "pendente");
      const texto = entrada("");
      texto.required = true;
      const lado = escolha([["nosso", "Do nosso lado"], ["cliente", "Do cliente"]], "nosso");
      const resp = entrada("");
      f.append(campo("O que é", tipo), campo("Lado", lado), campo("Responsável", resp), campo("Texto", texto, true));
      mudanca = () => ({ acao: "adicionar", tipo: tipo.value, texto: texto.value, lado: lado.value, responsavel: resp.value });
    }
    const acoes = el("div", "projeto__acoes projeto__largo");
    const salvar = el("button", "aa-btn aa-btn-primario aa-btn--pequeno", form === "novo" ? "Acrescentar" : "Salvar");
    salvar.type = "submit";
    acoes.append(salvar, botao("Cancelar", "aa-btn-texto aa-btn--pequeno", () => { form = null; desenhar(); }));
    f.appendChild(acoes);
    f.addEventListener("submit", (e) => { e.preventDefault(); agir(mudanca()); });
    queueMicrotask(() => f.querySelector("input, textarea")?.focus());
    return f;
  }

  function cartao(item) {
    const art = el("article", "projeto__item");
    if (item.dias_vencida != null) art.classList.add("projeto__item--vencida");
    const cab = el("button", "projeto__cab");
    cab.type = "button";
    cab.setAttribute("aria-expanded", String(aberto === item.ref));
    const rotulo = (item.tipo === "decisao" ? `desde ${dma(item.nasceu_em)}` : rotuloDoItem(item))
      + (item.origem === "claude" ? " · trazido pelo Claude" : item.origem === "manual" ? " · acrescentado à mão" : "");
    cab.append(el("span", "projeto__texto", item.tipo === "decisao" && item.tema ? `${item.tema}: ${item.texto}` : item.texto),
               el("span", "projeto__rotulo", rotulo));
    cab.addEventListener("click", () => { aberto = aberto === item.ref ? null : item.ref; form = null; desenhar(); });
    art.appendChild(cab);
    if (aberto !== item.ref) return art;

    const corpo = el("div", "projeto__corpo");
    corpo.appendChild(historia(item));
    if (form && form !== "novo") {
      corpo.appendChild(formulario(item));
    } else if (item.tipo === "pendencia") {
      const acoes = el("div", "projeto__acoes");
      if (item.estado === "aberta") {
        acoes.append(
          botao("Concluir", "aa-btn-secundario aa-btn--pequeno", () => agir({ acao: "concluir", ref: item.ref })),
          botao("Mudar prazo", "aa-btn-texto aa-btn--pequeno", () => { form = "prazo"; desenhar(); }),
          botao("Mudar responsável", "aa-btn-texto aa-btn--pequeno", () => { form = "dono"; desenhar(); }),
          botao("Nota interna", "aa-btn-texto aa-btn--pequeno", () => { form = "nota"; desenhar(); }),
          botao("Cancelar a pendência", "aa-btn-texto aa-btn--pequeno", () => agir({ acao: "cancelar", ref: item.ref })));
      } else {
        acoes.append(
          botao("Reabrir", "aa-btn-secundario aa-btn--pequeno", () => agir({ acao: "reabrir", ref: item.ref })),
          botao("Nota interna", "aa-btn-texto aa-btn--pequeno", () => { form = "nota"; desenhar(); }));
      }
      corpo.appendChild(acoes);
    } else {
      corpo.appendChild(el("div", "projeto__acoes")).appendChild(
        botao("Nota interna", "aa-btn-texto aa-btn--pequeno", () => { form = "nota"; desenhar(); }));
    }
    art.appendChild(corpo);
    return art;
  }

  // ── as partes da página

  function filtroDeSerie() {
    const opcoes = opcoesDeSerie(painel.series);
    if (opcoes.length <= 2) return null;     // só "Todas" e uma série: filtro nenhum
    const box = el("div", "projeto__series");
    box.setAttribute("role", "group");
    box.setAttribute("aria-label", "Série de reuniões");
    box.appendChild(el("span", "projeto__series-rotulo", "Série"));
    for (const o of opcoes) {
      const b = el("button", "projeto__serie");
      b.type = "button";
      b.setAttribute("aria-pressed", String(serie === o.chave));
      b.append(`${o.nome} `, el("b", null, String(o.reunioes)));
      b.addEventListener("click", () => { serie = o.chave; aberto = null; desenhar(); });
      box.appendChild(b);
    }
    return box;
  }

  function secao(titulo, conta) {
    const s = el("section", "projeto__secao");
    const cab = el("div", "projeto__secao-cab");
    cab.appendChild(el("h2", null, titulo));
    if (conta) cab.appendChild(el("span", null, conta));
    s.appendChild(cab);
    return s;
  }

  function pendentes() {
    const lados = abertasPorLado(painel);
    const doFiltro = (l) => filtrarPorSerie(l, serie, painel.series);
    const cliente = doFiltro(lados.cliente), nosso = doFiltro(lados.nosso), semLado = doFiltro(lados.semLado);
    const total = cliente.length + nosso.length + semLado.length;
    const vencidas = [...cliente, ...nosso, ...semLado].filter((i) => i.dias_vencida != null).length;
    const s = secao("Pendentes", `${total} abertas` + (vencidas ? ` · ${vencidas} vencida${vencidas > 1 ? "s" : ""}` : ""));
    const colunas = el("div", "projeto__lados");
    for (const [titulo, itens] of [["Do cliente", cliente], ["Do nosso lado", nosso], ...(semLado.length ? [["Sem lado", semLado]] : [])]) {
      const col = el("div", "projeto__lado");
      col.appendChild(el("h3", null, titulo));
      if (itens.length === 0) col.appendChild(el("p", "projeto__vazio", "Nada aberto deste lado."));
      for (const i of itens) col.appendChild(cartao(i));
      colunas.appendChild(col);
    }
    s.appendChild(colunas);
    if (form === "novo") s.appendChild(formulario(null));
    else {
      const mais = el("button", "projeto__mais", "Acrescentar item fora de reunião");
      mais.type = "button";
      mais.addEventListener("click", () => { form = "novo"; aberto = null; desenhar(); });
      s.appendChild(mais);
    }
    return s;
  }

  function decisoes() {
    const vigentes = filtrarPorSerie(painel.itens.filter((i) => i.tipo === "decisao" && i.estado === "vigente"), serie, painel.series);
    const s = secao("Decisões vigentes", String(vigentes.length));
    if (vigentes.length === 0) s.appendChild(el("p", "projeto__vazio", "Nenhuma decisão vigente."));
    for (const d of vigentes) s.appendChild(cartao(d));
    return s;
  }

  const MARCA = { decisao: "◆", concluida: "✓", revista: "↺" };
  const TIPO = { decisao: "Decisão", concluida: "Entregue", revista: "Revista" };

  function tempo() {
    const porRef = new Map(painel.itens.map((i) => [i.ref, i]));
    const visiveis = new Set(filtrarPorSerie(painel.itens, serie, painel.series).map((i) => i.ref));
    const entradas = linhaDoTempo(painel).filter((l) => visiveis.has(l.ref));
    const s = secao("Linha do tempo", "decisões e entregas, da mais nova para a mais antiga");
    if (entradas.length === 0) s.appendChild(el("p", "projeto__vazio", "Nada ainda."));
    const ul = el("ul", "projeto__tempo");
    for (const l of entradas) {
      const chave = `tempo:${l.tipo}:${l.ref}`;
      const li = el("li", "projeto__marco");
      const b = el("button", "projeto__marco-cab");
      b.type = "button";
      b.setAttribute("aria-expanded", String(aberto === chave));
      b.append(el("span", "projeto__quando", dm(l.em)),
               el("span", `projeto__marca projeto__marca--${l.tipo}`, MARCA[l.tipo]),
               el("span", "projeto__texto", `${TIPO[l.tipo]}: ${l.tema ? `${l.tema}: ` : ""}${l.texto}`));
      b.addEventListener("click", () => { aberto = aberto === chave ? null : chave; form = null; desenhar(); });
      li.appendChild(b);
      if (aberto === chave && porRef.get(l.ref)) li.appendChild(historia(porRef.get(l.ref)));
      ul.appendChild(li);
    }
    s.appendChild(ul);
    return s;
  }

  /**
   * As reuniões do projeto com o tipo de cada uma, editável no lugar: é como as
   * reuniões antigas ganham tipo sem abrir uma por uma. O tipo manda na série.
   */
  function reunioesETipos() {
    const doProjeto = reunioesDoProjeto();
    const det = el("details", "projeto__reunioes");
    det.appendChild(el("summary", null, `Reuniões e tipos (${doProjeto.length})`));
    det.appendChild(el("p", "projeto__vazio",
      "O tipo separa as reuniões dentro do projeto (diária, semanal…) e vira o filtro de série da Visão geral. "
      + "Sem tipo, a série sai da agenda."));
    const lista = el("datalist");
    lista.id = "tipos-do-projeto";
    for (const t of tiposDoProjeto(gravacoes, cliente, projeto)) { const o = el("option"); o.value = t; lista.appendChild(o); }
    det.appendChild(lista);
    for (const g of doProjeto) {
      const linha = el("label", "projeto__reuniao-tipo");
      const entrada = el("input");
      entrada.setAttribute("list", "tipos-do-projeto");
      entrada.value = g.tipo_de_reuniao || "";
      entrada.placeholder = "sem tipo";
      entrada.addEventListener("change", async () => {
        try {
          await pedir("salvar-reuniao", { gravacao: g.caminho, cliente: g.cliente, projeto: g.projeto,
                                          tipo_de_reuniao: entrada.value.trim() });
          g.tipo_de_reuniao = entrada.value.trim() || null;
          editor = null;   // a lista de tipos do editor de parâmetros mudou
          ({ painel } = await pedir("projeto", { cliente, projeto }));
          if (!ativa()) return;   // o querySelector abaixo acharia a lista de outro projeto
          desenhar();
          tela.querySelector(".projeto__reunioes")?.setAttribute("open", "");
        } catch (e) {
          erro = e.message;
          desenhar();
        }
      });
      linha.append(el("span", "projeto__quando", dma(g.nome.slice(0, 10))), el("span", "projeto__texto", g.titulo || g.nome), entrada);
      det.appendChild(linha);
    }
    return det;
  }

  // ── as abas

  /** Parâmetros: o editor da Task 1, montado uma vez (e refeito se os tipos mudarem). */
  let editor = null;
  function painelDeParametros() {
    if (editor) return editor;
    const caixa = el("div", "projeto__parametros");
    caixa.appendChild(el("p", "projeto__vazio", "carregando…"));
    Promise.all([pedir("catalogo"), pedir("modelos-de-ata").catch(() => ({ tipos: [] }))])
      .then(([{ catalogo, diarizadores }, { tipos }]) => {
        caixa.replaceChildren(editorDeParametros(cliente, projeto,
          { catalogo, diarizadores: diarizadores ?? [], tipos, gravacoes }));
      })
      .catch((e) => { editor = null; caixa.replaceChildren(alerta(e.message, "erro")); });
    editor = caixa;
    return caixa;
  }

  /** As reuniões do projeto, com a linha da lista de Reuniões; abrir é um clique. */
  function painelDeReunioes() {
    const doProjeto = reunioesDoProjeto();
    const s = secao("Reuniões", String(doProjeto.length));
    if (doProjeto.length === 0) {
      s.appendChild(el("p", "projeto__vazio", "Nenhuma reunião foi gravada neste projeto ainda."));
    } else {
      const lista = el("div", "reunioes__lista");
      for (const grupo of agruparPorDia(doProjeto, hojeLocal())) {
        lista.appendChild(el("h3", "reunioes__dia", grupo.rotulo));
        for (const g of grupo.itens) lista.appendChild(linhaDaReuniao(g, { aoClicar: () => abrirReuniao(g, "reunioes"), abreNoClique: true, semVinculo: true, tabIndex: 0 }));
      }
      s.appendChild(lista);
    }
    return [s, reunioesETipos()];
  }

  /** O aviso das atas por conferir, com o atalho para a sequência de conferência da mais antiga. */
  function avisoDeAtas() {
    const texto = avisoDoPainel(painel);
    if (!texto) return null;
    const a = alerta(texto, "atencao");
    const primeira = [...painel.nao_conferidas].sort((x, y) => x.quando.localeCompare(y.quando))
      .map((r) => porNome.get(r.reuniao)).find(Boolean);
    if (primeira) {
      a.appendChild(botao("Conferir agora", "aa-btn-secundario aa-btn--pequeno projeto__conferir",
        () => abrirReuniao(primeira, "geral", { aba: "ata", acao: "conferir-ata" })));
    }
    return a;
  }

  // As duas guardas cobrem todo desenho que vem depois de um await (agir,
  // abrirBriefing, a troca de tipo de uma reunião): se a pessoa já navegou, a
  // resposta não pinta a barra nem a tela de quem está lá agora.
  function barra() {
    if (!ativa()) return;
    // A barra é refeita a cada desenho, e o botão que se acabou de clicar some
    // com ela: quem o tinha em foco (o "Preparar o briefing", que redesenha ao
    // terminar) o recebe de volta no botão novo.
    const focoNoPreparar = document.activeElement?.dataset?.acao === "preparar-briefing";
    cabecalho(`${cliente} › ${projeto}`, subtitulo(), voltarDaBarra);
    const lista = el("div", "reuniao-aberta__abas");
    lista.setAttribute("role", "tablist");
    lista.setAttribute("aria-label", "Partes do projeto");
    const botoes = ABAS.map(([id, rotulo]) => {
      const b = el("button", "reuniao-aberta__aba", rotulo);
      b.type = "button";
      b.dataset.aba = id;
      b.setAttribute("role", "tab");
      b.setAttribute("aria-selected", String(aba === id));
      b.tabIndex = aba === id ? 0 : -1;
      b.addEventListener("click", () => { aba = id; desenhar(); });
      b.addEventListener("keydown", (e) => {
        const passo = { ArrowRight: 1, ArrowLeft: -1 }[e.key];
        if (!passo) return;
        e.preventDefault();
        aba = ABAS[(ABAS.findIndex(([x]) => x === id) + passo + ABAS.length) % ABAS.length][0];
        desenhar();
        tela.ownerDocument.querySelector(`.reuniao-aberta__aba[data-aba="${aba}"]`)?.focus();
      });
      return b;
    });
    lista.append(...botoes);
    abasDaBarra(lista);
    // Preparar o briefing é do projeto, e não de uma aba: leva à Visão geral, onde o texto aparece.
    const preparar = botao("Preparar o briefing", "aa-btn-secundario", async () => {
      aba = "geral";
      await abrirBriefing();
      tela.querySelector(".projeto__previa")?.scrollIntoView({ block: "center", behavior: "smooth" });
    });
    preparar.title = "O texto para mandar antes da reunião. Escolha a série no filtro da Visão geral para o briefing dela.";
    preparar.dataset.acao = "preparar-briefing";
    acoesDaBarra(preparar);
    if (focoNoPreparar) preparar.focus();
  }

  function desenhar() {
    if (!ativa()) return;
    barra();
    const raiz = el("div", "projeto");
    if (erro) raiz.appendChild(alerta(erro, "erro"));
    if (aba === "parametros") {
      raiz.appendChild(painelDeParametros());
    } else if (aba === "reunioes") {
      raiz.append(...painelDeReunioes());
    } else {
      const avisoAtas = avisoDeAtas();
      if (avisoAtas) raiz.appendChild(avisoAtas);
      if (painel.perdidas.length > 0) {
        const a = alerta(painel.perdidas.length === 1
          ? "Uma ligação não achou o item que ela citava; o item entrou como novo:"
          : `${painel.perdidas.length} ligações não acharam o item que citavam; os itens entraram como novos:`, "atencao");
        const ul = el("ul", "projeto__perdidas");
        for (const p of painel.perdidas) ul.appendChild(el("li", null, `${p.texto} (procurava ${p.alvo})`));
        a.appendChild(ul);
        raiz.appendChild(a);
      }
      if (proposto?.itens?.length) raiz.appendChild(painelDaProposta());
      const filtro = filtroDeSerie();
      if (filtro) raiz.appendChild(filtro);
      raiz.append(pendentes());
      if (briefing) raiz.appendChild(painelDoBriefing());
      raiz.append(decisoes(), tempo());
    }
    tela.replaceChildren(raiz);
  }

  desenhar();
  if (aviso) {
    await abrirBriefing();
    tela.querySelector(".projeto__previa")?.scrollIntoView({ block: "center", behavior: "smooth" });
  }
}
