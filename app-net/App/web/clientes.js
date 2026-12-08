// Ajustes › Clientes: mestre-detalhe (plano 4a do redesenho de UI, spec
// 2026-09-23-ui-ux.md §3.4).
//
// Era uma lista de clientes com os projetos em sanfona embaixo de cada um. Com
// quatro clientes de quatro projetos a tela já não cabia, e o que se procura
// aqui é um cliente — por isso a busca à esquerda, e os projetos só do
// escolhido à direita.
//
// Pela D-C, o que a tela tinha e a prancha não mostra (o modelo de diarização,
// a dica do vocabulário, o "salvo", o texto de como cliente e projeto nascem)
// fica abaixo do que a prancha mostra. Nada saiu.

import { pedir } from "/ponte.js";
import { campo, confirmar, avisar, perguntarTexto, perguntarEscolha } from "/pecas.js";
import { tipoSugeridoNaJuncao, tiposDoProjeto } from "/projeto-regras.js";
import { popover } from "/popover.js";
import { campoDeEtiquetas } from "/etiquetas.js";
import { contar, rotuloDoCliente, rotuloDoProjeto, filtrarClientes, ordenar } from "/clientes-regras.js";
import { filtrarReunioesPor } from "/reunioes.js";
import { telaDeLista } from "/app.js";
import { nomeDoDiarizador } from "/reuniao-regras.js";

/** Os idiomas que se escolhem por nome. Um código gravado fora desta lista vira opção própria. */
const IDIOMAS = [["", "Detectar sozinho"], ["pt", "Português"], ["en", "Inglês"], ["es", "Espanhol"]];

// Limpar um valor manda "" e não nulo: o núcleo tira a chave com vazio, e
// nulo ele ignora — o valor antigo ficaria no disco (Projetos.Salvar).

/** Um nome já em uso, sem olhar caixa nem espaço: "vivo" e "Vivo " são o Vivo. */
const emUso = (nomes, nome) => nomes.find((n) => n.trim().toLowerCase() === nome.trim().toLowerCase());

async function jaExiste(oQue, nome) {
  await avisar(`Já existe ${oQue} "${nome}". Escolha outro nome.`, { titulo: "Esse nome já existe" });
}

const AVISO_DO_NOME = "As reuniões já feitas continuam com o nome antigo: renomear "
  + "aqui leva o vocabulário e as preferências, e não religa as reuniões.";

// A escolha mora no módulo: criar, renomear ou apagar recarrega a tela, e
// quem estava num projeto tem de continuar nele.
const escolha = { cliente: null, projeto: null, busca: "" };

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

/** Roda a op e recarrega; se falhar, diz por quê e não recarrega. */
async function executar(titulo, op, recarregar, aoDarCerto = () => {}) {
  try {
    await op();
  } catch (e) {
    await avisar(e.message, { titulo });
    return;
  }
  aoDarCerto();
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
  if (!nomes.includes(escolha.cliente)) escolha.cliente = nomes[0] ?? null;

  const painel = el("div", "painel");
  const b = el("section", "bloco clientes");

  const cabeca = el("div", "clientes__cabeca");
  const textos = el("div");
  textos.append(
    el("h2", "bloco__titulo", "Clientes e projetos"),
    el("p", "bloco__texto", "Cada projeto guarda o vocabulário, o idioma e o tipo de ata das reuniões dele."));
  cabeca.append(textos, botao("+ Cliente", "aa-btn-secundario", async () => {
    const cliente = await perguntarTexto("Nome do cliente", "", { titulo: "Novo cliente", ok: "Continuar" });
    if (!cliente) return;
    const existente = emUso(nomes, cliente);
    if (existente) { await jaExiste("o cliente", existente); return; }
    const projeto = await perguntarTexto("Nome do primeiro projeto", "",
                                         { titulo: `Primeiro projeto de ${cliente}`, ok: "Criar" });
    if (!projeto) return;
    Object.assign(escolha, { cliente, projeto, busca: "" });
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
          escolha.projeto = null;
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
    + "ainda não existe e ele passa a valer. Renomear leva junto o vocabulário e as "
    + "preferências do projeto."));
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
    escolha.projeto = projeto;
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
               () => { escolha.cliente = para; });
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
  if (!ordenados.includes(escolha.projeto)) escolha.projeto = ordenados[0] ?? null;
  const ctxDoProjeto = { ...ctx, projetos };
  const linhas = [];
  for (const p of ordenados)
    linhas.push(linhaDeProjeto(cliente, p, ctxDoProjeto, () => { for (const l of linhas) l.fechar(); }));
  lista.append(...linhas.map((l) => l.raiz));
  if (ordenados.length === 0)
    lista.appendChild(el("p", "campo__dica clientes__vazio", "Nenhum projeto. Crie um em “+ Projeto”."));

  raiz.append(cabeca, lista);
  return raiz;
}

/** Um projeto: a linha com o resumo, e o corpo com as preferências quando aberto. */
function linhaDeProjeto(cliente, projeto, ctx, fecharOsOutros) {
  const { contagem, catalogo, diarizadores, tipos, recarregar, estado } = ctx;
  const raiz = el("div", "clientes__projeto");

  const topo = el("button", "clientes__projeto-topo");
  topo.type = "button";
  topo.setAttribute("aria-expanded", "false");
  const esquerda = el("span", "clientes__projeto-nome");
  esquerda.append(el("span", "clientes__nome", projeto),
                  el("span", "clientes__sub", rotuloDoProjeto(contagem.projeto(cliente, projeto))));
  const direita = el("span", "clientes__tipo");
  const tipo = el("span", "", "");
  const resumo = el("span", "clientes__resumo", "");
  direita.append(tipo, resumo);
  topo.append(esquerda, direita);

  const corpo = el("div", "clientes__projeto-corpo");
  corpo.hidden = true;
  raiz.append(topo, corpo);

  let prefs = null;
  const nomeDoTipo = (id) => (id ? tipos.find((t) => t.id === id)?.nome ?? `${id} (não existe mais)` : "Tipo padrão do app");

  /** O que dá para saber sem abrir: o tipo de ata, e o modelo e o idioma embaixo. */
  function resumir() {
    if (!prefs) return;
    tipo.textContent = nomeDoTipo(prefs.tipo_de_ata);
    resumo.textContent = [
      prefs.model_size || "modelo padrão",
      prefs.language || "idioma automático",
      prefs.diarization === false ? "sem falantes" : "com falantes",
    ].join(" · ");
  }

  async function gravar(mudanca) {
    Object.assign(prefs, mudanca);
    resumir();
    estado.textContent = "salvando…";
    try {
      await pedir("salvar-projeto", { cliente, projeto, prefs });
      estado.textContent = "salvo";
    } catch (e) {
      estado.textContent = `não salvou: ${e.message}`;
    }
  }

  function seletor(rotulo, id, opcoes, valor, aoMudar) {
    const c = campo(rotulo, "select", { id, opcoes: opcoes.map(([, nome]) => nome) });
    const sel = c.querySelector("select");
    opcoes.forEach(([v], n) => { sel.options[n].value = v; });
    sel.value = valor ?? "";
    // Um valor gravado que não está na lista não pode sumir em silêncio: ele
    // decide como as reuniões deste projeto são transcritas.
    if (sel.selectedIndex === -1) {
      const solto = el("option", "", `${valor} (não instalado)`);
      solto.value = valor;
      sel.appendChild(solto);
      sel.value = valor;
    }
    sel.addEventListener("change", () => aoMudar(sel.value));
    return c;
  }

  /**
   * Os tipos de reunião do projeto (diária, semanal…), cada um herdando tudo do
   * projeto e podendo sobrepor o tipo de ata, o idioma, o modelo e o modelo de
   * diarização. O vocabulário é sempre o do projeto.
   */
  function tiposDeReuniao(asr) {
    const nomes = tiposDoProjeto(ctx.gravacoes || [], cliente, projeto);
    const box = el("div", "clientes__tipos");
    box.appendChild(el("h3", "clientes__tipos-titulo", "Tipos de reunião"));
    if (nomes.length === 0) {
      box.appendChild(el("p", "campo__dica", "Nenhuma reunião deste projeto tem tipo ainda. O tipo se põe ao "
        + "preparar a reunião, ou em Projetos › este projeto › Reuniões e tipos."));
      return box;
    }
    box.appendChild(el("p", "campo__dica", "Cada tipo usa o que o projeto usa, menos o que for escolhido aqui. "
      + "O vocabulário é sempre o do projeto."));
    const doProjeto = (chave, nomeDoValor) => `Igual ao projeto (${nomeDoValor(prefs[chave])})`;
    nomes.forEach((tipoDeReuniao, n) => {
      const reunioes = (ctx.gravacoes || []).filter((g) => g.cliente === cliente && g.projeto === projeto
        && g.tipo_de_reuniao === tipoDeReuniao).length;
      const det = el("details", "clientes__tipo-de-reuniao");
      const sumario = el("summary", null, `${tipoDeReuniao} · ${reunioes === 1 ? "1 reunião" : `${reunioes} reuniões`}`);
      det.appendChild(sumario);
      det.addEventListener("toggle", async () => {
        if (!det.open || det.dataset.montado) return;
        det.dataset.montado = "1";
        let proprias = {};
        try { ({ prefs: proprias } = await pedir("prefs-do-tipo", { cliente, projeto, tipo_de_reuniao: tipoDeReuniao })); }
        catch { proprias = {}; }
        const gravarTipo = async (mudanca) => {
          estado.textContent = "salvando…";
          try {
            await pedir("salvar-tipo", { cliente, projeto, tipo_de_reuniao: tipoDeReuniao, prefs: mudanca });
            estado.textContent = "salvo";
          } catch (e) {
            estado.textContent = `não salvou: ${e.message}`;
          }
        };
        const idiomas = [...IDIOMAS];
        const campos = el("div", "clientes__campos");
        campos.append(
          seletor("Tipo de ata", `tipo-${n}-ata`,
                  [["", doProjeto("tipo_de_ata", nomeDoTipo)], ...tipos.map((t) => [t.id, t.nome])],
                  proprias?.tipo_de_ata, (v) => gravarTipo({ tipo_de_ata: v })),
          seletor("Idioma", `tipo-${n}-idioma`,
                  [["", doProjeto("language", (v) => v || "automático")], ...idiomas.filter(([v]) => v)],
                  proprias?.language, (v) => gravarTipo({ language: v })),
          seletor("Modelo", `tipo-${n}-modelo`,
                  [["", doProjeto("model_size", (v) => v || "padrão do app")], ...asr.map((i) => [i.pacote.id, i.pacote.nome])],
                  proprias?.model_size, (v) => gravarTipo({ model_size: v })),
          seletor("Modelo de diarização", `tipo-${n}-diarizacao`,
                  [["", doProjeto("diar_model", (v) => v ? nomeDoDiarizador(v) : "padrão do app")], ...diarizadores.map((d) => [d, nomeDoDiarizador(d)])],
                  proprias?.diar_model, (v) => gravarTipo({ diar_model: v })),
        );
        det.appendChild(campos);
      });
      box.appendChild(det);
    });
    return box;
  }

  function montar() {
    const asr = catalogo.filter((i) => i.pacote.familia === "asr");

    const vocab = campoDeEtiquetas({
      id: "projeto-vocabulario", rotulo: "Vocabulário",
      aoMudar: () => gravar({ initial_prompt: vocab.valor() }),
    });
    vocab.definir(prefs.initial_prompt ?? "");
    vocab.raiz.querySelector(".etiquetas__novo").placeholder = "+ termo";

    const idiomas = [...IDIOMAS];
    if (prefs.language && !idiomas.some(([v]) => v === prefs.language))
      idiomas.push([prefs.language, prefs.language]);

    const campos = el("div", "clientes__campos");
    campos.append(
      seletor("Idioma", "projeto-idioma", idiomas, prefs.language,
              (v) => gravar({ language: v })),
      seletor("Modelo", "projeto-modelo",
              [["", "Padrão do app"], ...asr.map((i) => [i.pacote.id, i.pacote.nome])],
              prefs.model_size, (v) => gravar({ model_size: v })),
      seletor("Falantes", "projeto-falantes", [["sim", "Separar"], ["nao", "Não separar"]],
              prefs.diarization === false ? "nao" : "sim",
              (v) => gravar({ diarization: v === "sim" })),
      // Vazio, e não nulo, é o padrão: nulo não chega ao disco (Projetos.cs,
      // PreferenciasDoProjeto.TipoDeAta), e o projeto nunca voltaria.
      seletor("Tipo de ata", "projeto-tipo",
              [["", "Padrão do app"], ...tipos.map((t) => [t.id, t.nome])],
              prefs.tipo_de_ata, (v) => gravar({ tipo_de_ata: v })),
      // O lembrete da véspera (passo 3): nasce desligado, e precisa da agenda
      // para saber quando é a próxima reunião.
      seletor("Briefing", "projeto-briefing",
              [["nao", "Sem lembrete"], ["sim", "Lembrar na véspera"]],
              prefs.lembrar_briefing ? "sim" : "nao", (v) => gravar({ lembrar_briefing: v === "sim" })),
    );

    const acoes = el("div", "clientes__acoes");
    acoes.append(
      botao("Ver as reuniões deste projeto", "aa-btn-texto clientes__ver", () => {
        filtrarReunioesPor({ cliente, texto: projeto });
        telaDeLista();
      }),
      botao("Renomear", "aa-btn-texto", async () => {
        const para = await perguntarTexto("Novo nome do projeto", projeto,
                                          { titulo: "Renomear projeto", texto: AVISO_DO_NOME });
        if (!para || para === projeto) return;
        const existente = emUso(ctx.projetos.filter((n) => n !== projeto), para);
        if (existente) { await jaExiste("o projeto", existente); return; }
        executar("Não deu para renomear",
                 () => pedir("renomear-projeto", { cliente, projeto, nome: para }), recarregar,
                 () => { escolha.projeto = para; });
      }),
      // Para desfazer os projetos que eram tipos de reunião disfarçados
      // ("Faturamento B2B semanal"): as reuniões vão para o outro, com o tipo.
      botao("Juntar com outro projeto", "aa-btn-texto", async () => {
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
        const tipo = await perguntarTexto("Tipo de reunião destas reuniões", tipoSugeridoNaJuncao(projeto, destinoProjeto), {
          titulo: "O tipo de reunião", ok: "Continuar",
          texto: "É como elas vão se separar dentro do outro projeto (diária, semanal, interna…). As que já têm "
            + "um tipo ficam com o delas.",
        });
        if (tipo === null) return;
        const n = (ctx.gravacoes || []).filter((g) => g.cliente === cliente && g.projeto === projeto).length;
        if (!await confirmar(`${n === 1 ? "1 reunião vai" : `${n} reuniões vão`} de "${projeto}" para `
          + `"${destinoProjeto}", com o tipo "${tipo}".\n\nAs atas não mudam. Desfazer é mudar o vínculo de cada reunião de volta.`,
          { titulo: "Juntar", ok: "Juntar" })) return;
        escolha.cliente = destinoCliente;
        escolha.projeto = destinoProjeto;
        executar("Não deu para juntar", () => pedir("juntar-projetos", {
          cliente, projeto, destino_cliente: destinoCliente, destino_projeto: destinoProjeto, tipo_de_reuniao: tipo,
        }), recarregar);
      }),
      botao("Apagar projeto", "aa-btn-texto clientes__perigo", async () => {
        if (!await confirmar(`Apagar o projeto "${projeto}" de ${cliente}?\n\n`
          + "Isto esquece o vocabulário e as preferências dele. As transcrições já "
          + "feitas continuam onde estão.", { titulo: "Apagar", ok: "Apagar" })) return;
        escolha.projeto = null;
        executar("Não deu para apagar", () => pedir("apagar-projeto", { cliente, projeto }), recarregar);
      }),
    );

    // Abaixo do que a prancha mostra (D-C): o que já existia e ela não desenha.
    const mais = el("div", "clientes__mais");
    const diar = seletor("Modelo de diarização", "projeto-diarizacao",
                         [["", "Padrão do app"], ...diarizadores.map((d) => [d, nomeDoDiarizador(d)])],
                         prefs.diar_model, (v) => gravar({ diar_model: v }));
    // O mesmo texto do preparo: o teto de 224 tokens do initial_prompt morreu
    // quando a correção fonética entrou.
    const dica = el("p", "campo__dica", "Vocabulário: nomes de pessoas, jargão, nomes de "
      + "sistemas. Sem limite de tamanho — o que o modelo escrever parecido é corrigido "
      + "depois. É este vocabulário que alimenta a correção fonética. O lembrete do briefing precisa "
      + "da agenda conectada (Ajustes › Geral) para saber quando é a próxima reunião.");
    mais.append(diar, dica, painelCompartilhado());

    corpo.replaceChildren(vocab.raiz, campos, tiposDeReuniao(asr), acoes, mais);
  }

  /**
   * O painel de pendências deste projeto na pasta compartilhada (passo 4,
   * desenho do envio §5.1). Nasce desligado, e sem a pasta escolhida em
   * Ajustes › Geral não dá para ligar.
   */
  function painelCompartilhado() {
    const box = el("div", "clientes__painel");
    const c = seletor("Painel de pendências", "projeto-painel",
                      [["nao", "Só no app"], ["sim", "Manter um painel de pendências na pasta compartilhada"]],
                      prefs.compartilhar_painel ? "sim" : "nao", ligar);
    const sel = c.querySelector("select");
    const onde = el("p", "campo__dica", "");
    box.append(c, onde);

    sel.disabled = true;
    pedir("config").then((r) => {
      if (r.config?.pasta_dos_paineis) {
        sel.disabled = false;
        onde.textContent = `Na pasta ${r.config.pasta_dos_paineis}.`;
      } else {
        onde.textContent = "Escolha antes a pasta dos painéis compartilhados em Ajustes › Geral.";
      }
    }).catch(() => {});

    async function ligar(v) {
      await gravar({ compartilhar_painel: v === "sim" });
      if (v !== "sim") return;
      try {
        const r = await pedir("atualizar-painel", { cliente, projeto });
        onde.textContent = `O painel está em ${r.arquivo}. Compartilhe o link da pasta uma vez; ele se atualiza a cada mudança.`;
      } catch (e) {
        onde.textContent = `O painel não foi escrito: ${e.message}`;
      }
    }
    return box;
  }

  function abrir() {
    fecharOsOutros();
    escolha.projeto = projeto;
    raiz.classList.add("clientes__projeto--aberto");
    topo.setAttribute("aria-expanded", "true");
    corpo.hidden = false;
    if (prefs) montar();
    else corpo.replaceChildren(el("p", "campo__dica", "carregando…"));
  }

  function fechar() {
    raiz.classList.remove("clientes__projeto--aberto");
    topo.setAttribute("aria-expanded", "false");
    corpo.hidden = true;
    corpo.replaceChildren();
  }

  topo.addEventListener("click", () => {
    if (topo.getAttribute("aria-expanded") === "true") { fechar(); escolha.projeto = null; }
    else abrir();
  });

  // As preferências vêm já, e não só ao abrir: é o que responde "qual tipo de
  // ata este projeto usa?" sem um clique por projeto.
  pedir("prefs", { cliente, projeto })
    .then((r) => {
      prefs = r.prefs ?? {};
      resumir();
      if (topo.getAttribute("aria-expanded") === "true") montar();
    })
    .catch(() => { prefs = {}; });

  if (escolha.projeto === projeto) abrir();
  return { raiz, fechar };
}
