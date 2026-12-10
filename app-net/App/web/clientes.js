// Ajustes › Clientes: mestre-detalhe (plano 4a do redesenho de UI, spec
// 2026-09-23-ui-ux.md §3.4).
//
// Era uma lista de clientes com os projetos em sanfona embaixo de cada um. Com
// quatro clientes de quatro projetos a tela já não cabia, e o que se procura
// aqui é um cliente — por isso a busca à esquerda, e os projetos só do
// escolhido à direita.
//
// Desde a D1 da revisão de dezembro (spec 2026-12-08-revisao-ui-design.md §5.6)
// os parâmetros do projeto não são mais editados aqui: moram na aba Parâmetros
// da página do projeto, e esta tela ficou com a lista e a administração
// (renomear, juntar, apagar). O que foi revogado nesse ponto é a linha 4a do
// redesenho de setembro, que os punha aqui; a D-C continua valendo.

import { pedir } from "/ponte.js";
import { confirmar, avisar, perguntarTexto, perguntarEscolha } from "/pecas.js";
import { tipoSugeridoNaJuncao } from "/projeto-regras.js";
import { popover } from "/popover.js";
import { menuDeAcoes } from "/menu.js";
import { contar, rotuloDoCliente, rotuloDoProjeto, filtrarClientes, ordenar } from "/clientes-regras.js";
import { abrirProjeto } from "/app.js";

/** Um nome já em uso, sem olhar caixa nem espaço: "vivo" e "Vivo " são o Vivo. */
const emUso = (nomes, nome) => nomes.find((n) => n.trim().toLowerCase() === nome.trim().toLowerCase());

async function jaExiste(oQue, nome) {
  await avisar(`Já existe ${oQue} "${nome}". Escolha outro nome.`, { titulo: "Esse nome já existe" });
}

// Desde 10/12/2026 (UI-10) renomear religa as reuniões: antes elas ficavam no
// nome antigo, e este aviso existia para dizer isso.
const AVISO_DO_NOME = "As reuniões já feitas vão junto para o nome novo, com o "
  + "vocabulário e as preferências. As atas e as transcrições não mudam.";

// A escolha mora no módulo: criar, renomear ou apagar recarrega a tela, e
// quem estava num projeto tem de continuar nele. O recado também: é o que o
// núcleo respondeu ("3 reuniões foram junto…"), e a tela que o mostra é a
// redesenhada depois da operação.
const escolha = { cliente: null, busca: "", recado: null };

const el = (tag, classe, texto) => {
  const e = document.createElement(tag);
  if (classe) e.className = classe;
  if (texto != null) e.textContent = texto;
  return e;
};

function botao(rotulo, classe, aoClicar) {
  const b = el("button", `aa-btn ${classe}`, rotulo);
  b.type = "button";
  b.addEventListener("click", aoClicar);
  return b;
}

/**
 * Roda a op e recarrega; se falhar, diz por quê e não recarrega.
 *
 * @param opcoes.recarregarNoErro recarrega também depois do erro. É o caso de
 *   renomear: um arquivo preso no meio deixa parte das reuniões já no nome
 *   novo, e a tela sem recarregar mostraria as contagens de antes.
 */
async function executar(titulo, op, recarregar, aoDarCerto = () => {}, { recarregarNoErro = false } = {}) {
  let r;
  try {
    r = await op();
  } catch (e) {
    await avisar(e.message, { titulo });
    if (recarregarNoErro) recarregar();
    return;
  }
  aoDarCerto(r);
  recarregar();
}

/**
 * @param dados `{ clientes, gravacoes, catalogo, diarizadores, tipos }`
 * @param recarregar redesenha a tela de Ajustes inteira, relendo o núcleo.
 * @param estado o parágrafo "salvando… / salvo" da tela de Ajustes.
 */
export function abaClientes({ clientes, gravacoes, catalogo, diarizadores, tipos }, recarregar, estado) {
  const nomes = ordenar(Object.keys(clientes));
  const contagem = contar(gravacoes);
  // No parágrafo de estado da tela, que é role=status: quem usa leitor de tela
  // ouve, e ele some na próxima ação como o "salvo".
  if (escolha.recado) { estado.textContent = escolha.recado; escolha.recado = null; }
  if (!nomes.includes(escolha.cliente)) escolha.cliente = nomes[0] ?? null;

  const painel = el("div", "painel");
  const b = el("section", "bloco clientes");

  const cabeca = el("div", "clientes__cabeca");
  const textos = el("div");
  textos.append(
    el("h2", "bloco__titulo", "Clientes e projetos"),
    el("p", "bloco__texto", "Os clientes e os projetos de cada um. Os parâmetros de um projeto — vocabulário, idioma, tipo de ata — ficam na página dele."));
  cabeca.append(textos, botao("+ Cliente", "aa-btn-secundario", async () => {
    const cliente = await perguntarTexto("Nome do cliente", "", { titulo: "Novo cliente", ok: "Continuar" });
    if (!cliente) return;
    const existente = emUso(nomes, cliente);
    if (existente) { await jaExiste("o cliente", existente); return; }
    const projeto = await perguntarTexto("Nome do primeiro projeto", "",
                                         { titulo: `Primeiro projeto de ${cliente}`, ok: "Criar" });
    if (!projeto) return;
    Object.assign(escolha, { cliente, busca: "" });
    executar("Não deu para criar",
             () => pedir("salvar-projeto", { cliente, projeto, prefs: {} }), recarregar);
  }));
  b.appendChild(cabeca);

  if (nomes.length === 0) {
    b.appendChild(el("p", "campo__dica", "Nenhum cliente ainda. Crie um em “+ Cliente”, "
      + "ou digite um nome novo ao preparar uma transcrição."));
  } else {
    const corpo = el("div", "clientes__corpo");
    const mestre = el("div", "clientes__mestre");
    const busca = el("input", "aa-entrada clientes__busca");
    busca.type = "search";
    busca.id = "busca-clientes";
    busca.placeholder = "Buscar cliente…";
    busca.setAttribute("aria-label", "Buscar cliente");
    busca.value = escolha.busca;
    const lista = el("div", "clientes__lista");
    const detalhe = el("div", "clientes__detalhe");

    // F-2: digitar redesenha a lista, nunca o campo.
    function desenharLista() {
      const visiveis = filtrarClientes(nomes, escolha.busca);
      if (visiveis.length === 0) {
        lista.replaceChildren(el("p", "campo__dica clientes__nada", "Nenhum cliente com esse nome."));
        return;
      }
      lista.replaceChildren(...visiveis.map((nome) => {
        const item = el("button", "clientes__cliente");
        item.type = "button";
        item.setAttribute("aria-current", String(nome === escolha.cliente));
        item.append(el("span", "clientes__nome", nome),
                    el("span", "clientes__sub", rotuloDoCliente(clientes[nome].length, contagem.cliente(nome))));
        item.addEventListener("click", () => {
          if (escolha.cliente === nome) return;
          escolha.cliente = nome;
          for (const outro of lista.children) outro.setAttribute?.("aria-current", String(outro === item));
          desenharDetalhe();
        });
        return item;
      }));
    }
    busca.addEventListener("input", () => { escolha.busca = busca.value; desenharLista(); });

    function desenharDetalhe() {
      detalhe.replaceChildren(detalheDoCliente(escolha.cliente, clientes[escolha.cliente],
        { contagem, catalogo, diarizadores, tipos, recarregar, estado, nomes, clientes, gravacoes }));
    }

    mestre.append(busca, lista);
    corpo.append(mestre, detalhe);
    b.appendChild(corpo);
    desenharLista();
    desenharDetalhe();
  }

  painel.appendChild(b);
  painel.appendChild(el("p", "campo__dica",
    "Cliente e projeto novos também nascem na tela de preparo: digite um nome que "
    + "ainda não existe e ele passa a valer. Renomear leva junto as reuniões, o "
    + "vocabulário e as preferências do projeto."));
  return painel;
}

function detalheDoCliente(cliente, projetos, ctx) {
  const { contagem, recarregar } = ctx;
  const raiz = el("div", "clientes__detalhe-dentro");

  const cabeca = el("div", "clientes__detalhe-cabeca");
  const nome = el("div");
  nome.append(el("h3", "clientes__detalhe-nome", cliente),
              el("p", "clientes__sub", rotuloDoCliente(projetos.length, contagem.cliente(cliente))));

  const novo = botao("+ Projeto", "aa-btn-secundario", async () => {
    const projeto = await perguntarTexto("Nome do projeto", "", { titulo: `Novo projeto de ${cliente}`, ok: "Criar" });
    if (!projeto) return;
    const existente = emUso(projetos, projeto);
    if (existente) { await jaExiste("o projeto", existente); return; }
    executar("Não deu para criar",
             () => pedir("salvar-projeto", { cliente, projeto, prefs: {} }), recarregar);
  });

  // Renomear e apagar o cliente ficam no ⋯: são raros, e o apagar leva todos
  // os projetos junto — não pode estar a um clique errado do "+ Projeto".
  const mais = el("button", "aa-btn aa-btn-secundario clientes__mais-cliente", "⋯");
  mais.type = "button";
  mais.setAttribute("aria-label", `Mais ações de ${cliente}`);
  const { ancora } = popover(mais, `Ações de ${cliente}`, (fechar) => {
    const menu = el("div", "clientes__menu");
    const renomear = botao("Renomear cliente", "aa-btn-texto", async () => {
      fechar();
      const para = await perguntarTexto("Novo nome do cliente", cliente,
                                        { titulo: "Renomear cliente", texto: AVISO_DO_NOME });
      if (!para || para === cliente) return;
      const existente = emUso(ctx.nomes.filter((n) => n !== cliente), para);
      if (existente) { await jaExiste("o cliente", existente); return; }
      executar("Não deu para renomear",
               () => pedir("renomear-cliente", { cliente, nome: para }), recarregar,
               (r) => { escolha.cliente = para; escolha.recado = r?.texto ?? null; },
               { recarregarNoErro: true });
    });
    const apagar = botao("Apagar cliente", "aa-btn-texto clientes__perigo", async () => {
      fechar();
      const n = projetos.length;
      if (!await confirmar(
        `Apagar o cliente "${cliente}" e os ${n} ${n === 1 ? "projeto" : "projetos"} dele?\n\n`
        + "Isto esquece o vocabulário e as preferências. As transcrições já "
        + "feitas continuam onde estão.", { titulo: "Apagar", ok: "Apagar" })) return;
      executar("Não deu para apagar", () => pedir("apagar-cliente", { cliente }), recarregar);
    });
    menu.append(renomear, apagar);
    return { raiz: menu, focar: () => renomear.focus() };
  });

  const acoes = el("div", "clientes__detalhe-acoes");
  acoes.append(novo, ancora);
  cabeca.append(nome, acoes);

  const lista = el("div", "clientes__projetos");
  const ordenados = ordenar(projetos);
  const ctxDoProjeto = { ...ctx, projetos };
  lista.append(...ordenados.map((p) => linhaDeProjeto(cliente, p, ctxDoProjeto)));
  if (ordenados.length === 0)
    lista.appendChild(el("p", "campo__dica clientes__vazio", "Nenhum projeto. Crie um em “+ Projeto”."));

  raiz.append(cabeca, lista);
  return raiz;
}

// Para o id do resumo de cada linha, que o "Abrir o projeto ›" cita.
let linhasDesenhadas = 0;

/**
 * Um projeto: a linha com o nome e a contagem, "Abrir o projeto ›" e o ⋯ da
 * administração. Os parâmetros (D1 da revisão de dezembro) são editados só na
 * página do projeto; aqui ficam a lista e o que muda o projeto por inteiro.
 */
function linhaDeProjeto(cliente, projeto, ctx) {
  const { contagem, tipos, recarregar } = ctx;
  const raiz = el("div", "clientes__projeto");

  // O nome e a contagem com o tipo de ata, numa linha só quando cabem, e as
  // ações ao lado. O resumo do motor (modelo, idioma, falantes) não ocupa
  // linha: a 945 ele era a terceira de cada projeto, e o dono aceitou (10/12/2026)
  // que ele viva na dica do nome — quem precisa dele abre o projeto.
  const esquerda = el("span", "clientes__projeto-nome");
  const tipo = el("span", "clientes__tipo", "");
  const meta = el("span", "clientes__projeto-meta");
  meta.append(el("span", "clientes__sub", rotuloDoProjeto(contagem.projeto(cliente, projeto))), tipo);
  // Para o leitor de tela, o resumo continua sendo texto: escondido da vista
  // e citado pelo "Abrir o projeto ›" (aria-describedby), que é por onde o
  // teclado passa — a dica do mouse não chega a quem não usa mouse.
  const resumo = el("span", "clientes__resumo", "");
  resumo.id = `clientes-resumo-${++linhasDesenhadas}`;
  esquerda.append(el("span", "clientes__nome", projeto), meta, resumo);

  const nomeDoTipo = (id) => (id ? tipos.find((t) => t.id === id)?.nome ?? `${id} (não existe mais)` : "Tipo padrão do app");

  /** O que dá para saber sem abrir: o tipo de ata, o modelo e o idioma (só leitura). */
  function resumir(prefs) {
    tipo.textContent = nomeDoTipo(prefs.tipo_de_ata);
    resumo.textContent = [
      prefs.model_size || "modelo padrão",
      prefs.language || "idioma automático",
      prefs.diarization === false ? "sem falantes" : "com falantes",
    ].join(" · ");
    esquerda.title = resumo.textContent;
  }

  const abrir = botao("Abrir o projeto ›", "aa-btn-secundario aa-btn--pequeno clientes__abrir",
                      () => abrirProjeto(cliente, projeto, { aba: "parametros" }));
  abrir.setAttribute("aria-describedby", resumo.id);

  const mais = menuDeAcoes(`Mais ações de ${projeto}`, [
    { rotulo: "Renomear…", acao: async () => {
      const para = await perguntarTexto("Novo nome do projeto", projeto,
                                        { titulo: "Renomear projeto", texto: AVISO_DO_NOME });
      if (!para || para === projeto) return;
      const existente = emUso(ctx.projetos.filter((n) => n !== projeto), para);
      if (existente) { await jaExiste("o projeto", existente); return; }
      executar("Não deu para renomear",
               () => pedir("renomear-projeto", { cliente, projeto, nome: para }), recarregar,
               (r) => { escolha.recado = r?.texto ?? null; }, { recarregarNoErro: true });
    } },
    // Para desfazer os projetos que eram tipos de reunião disfarçados
    // ("Faturamento B2B semanal"): as reuniões vão para o outro, com o tipo.
    { rotulo: "Juntar com outro projeto…", acao: async () => {
      const destinos = [];
      for (const c of ordenar(Object.keys(ctx.clientes || {})))
        for (const p of ordenar(ctx.clientes[c] || []))
          if (!(c === cliente && p === projeto)) destinos.push([JSON.stringify([c, p]), `${c} › ${p}`]);
      if (destinos.length === 0) { await avisar("Não há outro projeto para juntar.", { titulo: "Juntar" }); return; }
      const doMesmo = destinos.find(([v]) => JSON.parse(v)[0] === cliente);
      if (doMesmo) destinos.splice(destinos.indexOf(doMesmo), 1), destinos.unshift(doMesmo);
      const escolhido = await perguntarEscolha("Juntar em", destinos, {
        titulo: `Juntar "${projeto}" em outro projeto`,
        texto: "As reuniões deste projeto passam para o escolhido, com um tipo de reunião que as separa lá "
          + "dentro. As pendências e o vocabulário vão junto, e este projeto some da lista.",
      });
      if (!escolhido) return;
      const [destinoCliente, destinoProjeto] = JSON.parse(escolhido);
      const tipoDeReuniao = await perguntarTexto("Tipo de reunião destas reuniões", tipoSugeridoNaJuncao(projeto, destinoProjeto), {
        titulo: "O tipo de reunião", ok: "Continuar",
        texto: "É como elas vão se separar dentro do outro projeto (diária, semanal, interna…). As que já têm "
          + "um tipo ficam com o delas.",
      });
      if (tipoDeReuniao === null) return;
      const n = (ctx.gravacoes || []).filter((g) => g.cliente === cliente && g.projeto === projeto).length;
      if (!await confirmar(`${n === 1 ? "1 reunião vai" : `${n} reuniões vão`} de "${projeto}" para `
        + `"${destinoProjeto}", com o tipo "${tipoDeReuniao}".\n\nAs atas não mudam. Desfazer é mudar o vínculo de cada reunião de volta.`,
        { titulo: "Juntar", ok: "Juntar" })) return;
      escolha.cliente = destinoCliente;
      executar("Não deu para juntar", () => pedir("juntar-projetos", {
        cliente, projeto, destino_cliente: destinoCliente, destino_projeto: destinoProjeto, tipo_de_reuniao: tipoDeReuniao,
      }), recarregar, (r) => { escolha.recado = r?.texto ?? null; });
    } },
    "-",
    { rotulo: "Apagar projeto…", perigo: true, acao: async () => {
      if (!await confirmar(`Apagar o projeto "${projeto}" de ${cliente}?\n\n`
        + "Isto esquece o vocabulário e as preferências dele. As transcrições já "
        + "feitas continuam onde estão.", { titulo: "Apagar", ok: "Apagar" })) return;
      executar("Não deu para apagar", () => pedir("apagar-projeto", { cliente, projeto }), recarregar);
    } },
  ]);

  const acoes = el("span", "clientes__projeto-acoes");
  acoes.append(abrir, mais);
  raiz.append(esquerda, acoes);

  // As preferências vêm já: é o que responde "qual tipo de ata este projeto
  // usa?" sem abrir a página dele.
  pedir("prefs", { cliente, projeto })
    .then((r) => resumir(r.prefs ?? {}))
    .catch(() => {});

  return raiz;
}
