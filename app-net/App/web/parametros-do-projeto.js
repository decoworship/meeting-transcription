// O editor dos parâmetros de um projeto (vocabulário, idioma, modelo, falantes,
// tipo de ata, briefing, diarização, painel de pendências e tipos de reunião).
//
// Morava dentro de `linhaDeProjeto`, em Ajustes › Clientes (clientes.js). Saiu
// para um módulo próprio para que a página do projeto o monte também, e para
// que cada parâmetro tenha um lugar só. Ele não sabe onde está montado: recebe
// o que precisa por `ctx` e devolve um elemento. Renomear, juntar, apagar e
// "ver as reuniões" são administração do projeto, não parâmetro, e ficam com
// quem monta.

import { pedir } from "/ponte.js";
import { campo } from "/pecas.js";
import { tiposDoProjeto } from "/projeto-regras.js";
import { campoDeEtiquetas } from "/etiquetas.js";
import { nomeDoDiarizador } from "/reuniao-regras.js";

/** Os idiomas que se escolhem por nome. Um código gravado fora desta lista vira opção própria. */
const IDIOMAS = [["", "Detectar sozinho"], ["pt", "Português"], ["en", "Inglês"], ["es", "Espanhol"]];

// Limpar um valor manda "" e não nulo: o núcleo tira a chave com vazio, e
// nulo ele ignora — o valor antigo ficaria no disco (Projetos.Salvar).

const el = (tag, classe, texto) => {
  const e = document.createElement(tag);
  if (classe) e.className = classe;
  if (texto != null) e.textContent = texto;
  return e;
};

/**
 * @param ctx.catalogo, ctx.diarizadores, ctx.tipos, ctx.gravacoes o que a tela já leu do núcleo.
 * @param ctx.recarregar redesenha a tela que montou o editor (hoje nenhum parâmetro precisa dele).
 * @param ctx.prefs opcional: as preferências já lidas. Sem elas o editor as pede.
 * @param ctx.aoGravar opcional: chamado depois de cada mudança nas preferências do projeto,
 *   para quem mostra um resumo delas (a linha do projeto em Ajustes).
 * @param ctx.estado opcional: o parágrafo "salvando… / salvo" de quem monta. Sem ele o
 *   editor mostra o seu, no fim.
 * @returns o elemento com os campos; o ".clientes__mais" é o último bloco, e quem
 *   quiser pôr algo antes dele (as ações de administração) o acha por essa classe.
 */
export function editorDeParametros(cliente, projeto, ctx) {
  const { catalogo, diarizadores, tipos } = ctx;
  const raiz = el("div", "clientes__parametros");
  const estado = ctx.estado ?? el("p", "campo__dica", "");
  let prefs = null;
  const nomeDoTipo = (id) => (id ? tipos.find((t) => t.id === id)?.nome ?? `${id} (não existe mais)` : "Tipo padrão do app");

  async function gravar(mudanca) {
    Object.assign(prefs, mudanca);
    ctx.aoGravar?.(prefs);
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


    raiz.replaceChildren(vocab.raiz, campos, tiposDeReuniao(asr), mais);
    if (!ctx.estado) raiz.appendChild(estado);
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

  if (ctx.prefs) {
    prefs = ctx.prefs;
    montar();
  } else {
    raiz.appendChild(el("p", "campo__dica", "carregando…"));
    pedir("prefs", { cliente, projeto })
      .then((r) => { prefs = r.prefs ?? {}; montar(); })
      .catch((e) => { raiz.replaceChildren(el("p", "campo__dica", `não deu para ler as preferências: ${e.message}`)); });
  }
  return raiz;
}
