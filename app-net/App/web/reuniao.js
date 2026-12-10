// A reunião aberta: Transcrição · Vídeo · Ata · Notas. O Vídeo só aparece na
// reunião que teve a tela gravada (video.js).
//
// A ata foi um destino à parte (FASE3.md §4), e esse destino desenhava a mesma
// lista de Reuniões com um botão a mais. Ela é uma propriedade da reunião, e
// mora aqui desde a decisão D-A de docs/superpowers/specs/2026-09-23-ui-ux.md §6.
//
// **As abas não se remontam ao trocar.** Cada uma é montada na primeira vez que
// aparece e depois só se esconde: a revisão guarda na memória os nomes de
// falante e as edições que gravam com atraso (revisao.js, `salvar`), e
// remontá-la a cada troca perderia o que ainda não foi para o disco. A aba da
// ata, escondida no meio de uma geração, continua acompanhando o andamento.
//
// As classes são `reuniao-aberta*`, e não `reuniao*`: `.reuniao` já é a linha
// de reunião da agenda no Gravador, com grade e borda próprias.

import { telaDeRevisao, abrirPainel as abrirPainelDaRevisao } from "/revisao.js";
import { montarAta, copiarAta } from "/atas.js";
import { blocoDeNotas } from "/notas.js";
import { duracao, quando, tituloDe, acoesDaBarra, abasDaBarra, abrirProjeto, apagarGravacao } from "/app.js";
import { tocadorDaReuniao, ouvir } from "/tocador.js";
import { painelDoVideo } from "/video.js";
import { pedir } from "/ponte.js";
import { confirmar, avisar } from "/pecas.js";
import { menuDeAcoes } from "/menu.js";
import { editorDeVinculo, rotuloDoVinculo } from "/vinculo.js";
import { emCurso, assinarTranscricoes } from "/transcricoes.js";
import { contagens } from "/conferencia-regras.js";
import { diaDe } from "/reunioes-regras.js";
import { passoDaReuniao, seloDaAta, seloDasNotas } from "/reuniao-regras.js";

/** Todas as abas que o endereço pode pedir; a de cada reunião sai daqui. */
const TODAS = ["transcricao", "video", "ata", "notas"];

/** A troca de aba da reunião aberta, para o endereço (`#revisao=N&notas`). */
let mostrarAba = null;

/**
 * Desenha a reunião aberta dentro de <main>.
 *
 * @param aba qual abrir: "transcricao" (o padrão), "ata" ou "notas". Pedida de
 *   fora — o painel de Reuniões pede "ata" —, a aba recebe o foco: quem clicou
 *   em "Abrir a ata" chega na ata, e não no título.
 * @param acao um passo do botão principal para dar ao abrir ("conferir-ata"):
 *   o painel de Reuniões promete "Conferir a ata", e chegar só na leitura
 *   deixaria o passo pela metade. Vai pelo mesmo caminho do principal.
 */
export function telaDaReuniao(g, dados, { cabecalho, tela, aba = "transcricao", acao: acaoInicial = null, aoRefazer,
  voltar = null }) {
  const raiz = document.createElement("div");
  raiz.className = "reuniao-aberta";

  const temVideo = g.video_inicio_s != null;
  const ABAS = TODAS.filter((id) => id !== "video" || temVideo);
  let video = null;

  const lista = document.createElement("div");
  lista.className = "reuniao-aberta__abas";
  lista.setAttribute("role", "tablist");
  lista.setAttribute("aria-label", "Partes da reunião");
  // O tablist mora na barra do topo, e não na reunião: é o que devolve ~40 px à
  // transcrição em 945×610. Os painéis continuam aqui dentro.
  abasDaBarra(lista);

  const rotulos = {
    transcricao: ["Transcrição", null],
    video: ["Vídeo", null],
    // O selo da ata e o das notas dizem o que pede atenção (seloDaAta); são
    // repintados quando a ata é lida e quando as notas mudam.
    ata: ["Ata", seloDaAta(g, null)],
    notas: ["Notas", null],
  };

  /** id → { botao, painel, montada, montagem, rolagem } */
  const abas = new Map();
  for (const id of ABAS) {
    const [rotulo, conta] = rotulos[id];
    const botao = document.createElement("button");
    botao.type = "button";
    botao.className = "reuniao-aberta__aba";
    botao.id = `aba-${id}`;
    botao.dataset.aba = id;
    botao.setAttribute("role", "tab");
    botao.setAttribute("aria-controls", `painel-${id}`);
    botao.textContent = rotulo;
    contar(botao, conta);
    botao.addEventListener("click", () => mostrar(id));
    botao.addEventListener("keydown", (e) => aoTeclar(e, id));
    lista.appendChild(botao);

    const painel = document.createElement("section");
    painel.className = "reuniao-aberta__painel";
    painel.id = `painel-${id}`;
    painel.setAttribute("role", "tabpanel");
    painel.setAttribute("aria-labelledby", botao.id);
    painel.hidden = true;
    raiz.appendChild(painel);

    abas.set(id, { botao, painel, montada: false });
  }

  // O tocador é da reunião, e não de uma aba: a nota também toca (UI-4), e
  // tocar sem ter onde pausar era o defeito do ⏸ solto.
  raiz.appendChild(tocadorDaReuniao(g));

  tela.replaceChildren(raiz);
  // O vínculo é um chip no subtítulo: a reunião diz de que projeto é no mesmo
  // lugar onde diz quando foi, e trocá-lo é um clique ali.
  let clientes = {};
  pedir("clientes").then((c) => { clientes = c.clientes ?? {}; }).catch(() => {});
  const chip = editorDeVinculo({
    id: "reuniao", classe: "grav-vinculo",
    atual: () => ({ cliente: g.cliente ?? "", projeto: g.projeto ?? "" }),
    clientes: () => clientes,
    aoSalvar: async (v) => {
      try {
        await pedir("salvar-reuniao", { gravacao: g.caminho, cliente: v.cliente, projeto: v.projeto });
      } catch (e) {
        await avisar(e.message, { titulo: "Não deu para mudar o projeto" });
        return;
      }
      g.cliente = v.cliente || null;
      g.projeto = v.projeto || null;
      // Saiu da reunião enquanto salvava: o g vale, a tela já não é esta.
      if (!raiz.isConnected) return;
      pintarChip();
      barra();
    },
  });
  const pintarChip = () => {
    chip.texto.textContent = rotuloDoVinculo({ cliente: g.cliente, projeto: g.projeto });
  };
  pintarChip();
  // Uma função, e não uma chamada: a conferência em sequência troca o
  // cabeçalho, e sair dela o devolve.
  const pintarCabecalho = () => cabecalho(tituloDe(g), [
    diaDe(g.nome) ? quando(g.nome) : null, duracao(g.duracao_s), chip.raiz,
    g.convidados > 0 ? `${g.convidados} convidados` : null,
  ], voltar ?? true);
  pintarCabecalho();

  // Falantes é da reunião, e não de uma aba: nomear quem falou serve à ata e às
  // notas também. O painel continua sendo da revisão (revisao.js), que é quem
  // sabe os nomes.
  const botaoFalantes = document.createElement("button");
  botaoFalantes.type = "button";
  botaoFalantes.className = "aa-btn aa-btn-secundario";
  botaoFalantes.dataset.acao = "falantes";
  botaoFalantes.textContent = "Falantes";
  botaoFalantes.addEventListener("click", () => abrirPainelDaRevisao("falantes"));

  // Transcrever de novo descarta a revisão inteira e reprocessa o áudio, e o
  // clique distraído não avisa antes: por isso a pergunta.
  const refazer = async () => {
    if (await confirmar("Isto descarta os nomes e as correções desta reunião.",
                        { titulo: "Transcrever de novo?", ok: "Transcrever de novo" }))
      aoRefazer();
  };

  // O botão principal é o próximo passo da ata (passoDaReuniao). É um nó só,
  // repintado no lugar: remontar a barra a cada evento fecharia o ⋯ aberto.
  const principal = document.createElement("button");
  principal.type = "button";
  principal.className = "aa-btn aa-btn-primario";
  let passo = null;
  let copiada = false;
  const pintarPrincipal = () => {
    passo = passoDaReuniao(g, emCurso(g.caminho));
    principal.dataset.acao = passo.acao;
    principal.textContent = copiada && passo.acao === "copiar-ata" ? "Copiada" : passo.rotulo;
  };
  principal.addEventListener("click", async () => {
    const acao = passo.acao;
    if (acao === "copiar-ata") {
      try {
        const r = await pedir("ata", { gravacao: g.caminho });
        await copiarAta(r.ata);
      } catch (e) {
        await avisar(e.message, { titulo: "Não deu para copiar a ata" });
        return;
      }
      copiada = true;
      pintarPrincipal();
      setTimeout(() => { copiada = false; pintarPrincipal(); }, 2000);
      return;
    }
    if (await acionarNaAba(acao)) return;
    mostrar("ata", { focar: true });
  });

  /**
   * Dá o passo `acao` pelo botão da aba Ata que o aciona. "Conferir a ata"
   * entra direto na sequência (prancha 3B). Devolve se o passo é um desses.
   */
  async function acionarNaAba(acao) {
    const naAba = { "gerar-ata": "ata", "abrir-no-email": "abrir-no-email", "conferir-ata": "conferir" }[acao];
    if (!naAba) return false;
    // Espera a aba montar: o botão que se vai clicar nasce dentro dela.
    await mostrar("ata", { focar: true });
    // O g do botão pode estar velho (a ata nasceu fora desta aba): a leitura
    // da aba o atualizou, e só se o passo continua o mesmo é que se clica.
    // Senão, "Gerar" viraria um refazer sem pergunta.
    pintarPrincipal();
    if (passo.acao !== acao || !raiz.isConnected) return true;
    abas.get("ata").painel.querySelector(`[data-acao='${naAba}']`)?.click();
    return true;
  }

  // A barra se remonta por peças, porque o ⋯ muda com o vínculo ("Abrir o
  // projeto" só existe com os dois).
  function barra() {
    const itens = [
      { rotulo: "Exportar a transcrição…", acao: () => abrirPainelDaRevisao("exportar") },
      ...(g.cliente && g.projeto
        ? [{ rotulo: "Abrir o projeto", acao: () => abrirProjeto(g.cliente, g.projeto) }] : []),
      { rotulo: "Mudar cliente e projeto…",
        acao: () => { const b = chip.raiz.querySelector("button"); b.focus(); b.click(); } },
      ...(aoRefazer ? [{ rotulo: "Transcrever de novo", acao: refazer }] : []),
      "-",
      { rotulo: "Apagar gravação…", perigo: true, acao: () => apagarGravacao(g) },
    ];
    acoesDaBarra(botaoFalantes, principal, menuDeAcoes("Mais ações da reunião", itens));
  }
  pintarPrincipal();
  barra();
  // A tarefa de ata que começa ou termina muda o passo ("Acompanhar a ata").
  let ataRodava = emCurso(g.caminho)?.tarefa === "ata";
  const deixarDeOuvir = assinarTranscricoes(() => {
    if (!raiz.isConnected) { deixarDeOuvir(); return; }
    pintarPrincipal();
    const rodando = emCurso(g.caminho)?.tarefa === "ata";
    const terminou = ataRodava && !rodando;
    ataRodava = rodando;
    if (!terminou) return;
    // A ata pode ter nascido sem a aba nunca ter sido montada: nada leu o
    // disco, e o botão ficaria em "Gerar a ata" com a ata pronta. Falhar na
    // releitura deixa como estava.
    pedir("ata", { gravacao: g.caminho }).then((r) => {
      if (!raiz.isConnected) return;
      g.tem_ata = Boolean(r?.ata);
      g.ata_velha = Boolean(r?.ata_velha);
      g.ata_estado = r?.conferencia?.estado ?? null;
      atencao = r?.conferencia ? contarAtencao(r.conferencia) : null;
      pintarSelos();
    }).catch(() => {});
  });

  // ── a conferência um item por vez (prancha 3B)
  //
  // Enquanto ela dura, o cabeçalho é dela: "Conferindo a ata · <título>", onde
  // se está, e na barra só "Sair da sequência" — as abas somem. Quem desenha a
  // sequência é conferencia.js, que avisa por estes três; a barra é daqui.
  // Todos conferem `raiz.isConnected`: a resposta do núcleo pode chegar depois
  // de a pessoa ter ido para outra tela, e o cabeçalho já é de outra.
  let naSequencia = null;   // { sair, pintado } enquanto ela dura
  const sequencia = {
    aoEntrarNaSequencia: ({ sair }) => {
      if (!raiz.isConnected) return;
      naSequencia = { sair, pintado: null };
      const sairB = document.createElement("button");
      sairB.type = "button";
      sairB.className = "aa-btn aa-btn-secundario";
      sairB.dataset.acao = "sair-da-sequencia";
      sairB.textContent = "Sair da sequência";
      sairB.addEventListener("click", () => sair());
      acoesDaBarra(sairB);
      abasDaBarra();
    },
    aoMudarNaSequencia: ({ item, total, vistos }) => {
      if (!raiz.isConnected || !naSequencia) return;
      const t = `Conferindo a ata · ${tituloDe(g)}`;
      const quantos = `${vistos} ${vistos === 1 ? "visto" : "vistos"}`;
      const sub = item ? `item ${item} de ${total} · ${quantos}` : `fim · ${vistos} de ${total} vistos`;
      // cabecalho() para o áudio, e a resposta do núcleo a um Aprovar que chega
      // depois de um clique no mapa repinta o cabeçalho (mudou o "vistos"): sem
      // manterAudio ela cortaria a fala do item que a pessoa acabou de abrir.
      // Quem para a fala ao trocar de item é a conferência (ir()).
      if (naSequencia.pintado === `${t}\n${sub}`) return;
      naSequencia.pintado = `${t}\n${sub}`;
      cabecalho(t, sub, false, { manterAudio: true });
    },
    aoSairDaSequencia: () => {
      naSequencia = null;
      if (!raiz.isConnected) return;
      pintarCabecalho();
      barra();
      abasDaBarra(lista);
    },
  };

  // Os dois selos que dependem de leitura: o da ata (quantos itens pedem
  // atenção) e o das notas (quantos momentos). Pintados de uma vez.
  let atencao = null;
  const pintarSelos = () => {
    contar(abas.get("ata").botao, seloDaAta(g, atencao));
    contar(abas.get("notas").botao, seloDasNotas(textoDasNotas));
    pintarPrincipal();
  };
  let textoDasNotas = null;
  // A mesma conta da conferência (com a abertura), para o selo e a tela dizerem
  // o mesmo número.
  const contarAtencao = (c) => (c ? contagens(c).atencao : null);
  // Ao abrir, sem esperar a aba: o selo do rascunho diz quantos itens pedem
  // atenção antes de a pessoa entrar nela. Falhar deixa só "rascunho".
  if (g.ata_estado === "rascunho") {
    pedir("ata", { gravacao: g.caminho }).then((r) => {
      atencao = contarAtencao(r.conferencia);
      pintarSelos();
    }).catch(() => {});
  }
  // As notas, idem: o selo existe sem abrir a aba. O bloco, quando montado,
  // mantém o texto em dia pelo aoMudarTexto.
  pedir("notas", { gravacao: g.caminho }).then((r) => {
    if (textoDasNotas === null) { textoDasNotas = r.notas ?? ""; pintarSelos(); }
  }).catch(() => {});

  const montar = {
    // A revisão recebe um cabeçalho que não faz nada: quem diz o título da
    // barra é a reunião, e não a aba.
    transcricao: (p) => telaDeRevisao(g, dados, { cabecalho: () => {}, tela: p }),
    video: (p) => { video = painelDoVideo(g, dados); p.appendChild(video.raiz); },
    ata: (p) => {
      // O estado e a contagem chegam a cada leitura e a cada ação; o selo e o
      // botão principal saem de g, que é o que eles leem (reuniao-regras.js).
      return montarAta(p, g, {
        aoContar: (n) => { g.pendencias = n; pintarSelos(); },
        aoMudarEstado: (e, c) => {
          g.ata_estado = e;
          if (c) atencao = contarAtencao(c);
          pintarSelos();
        },
        aoCarregar: (r) => {
          g.tem_ata = Boolean(r?.ata);
          g.ata_velha = Boolean(r?.ata_velha);
          g.ata_estado = r?.conferencia?.estado ?? null;
          atencao = r?.conferencia ? contarAtencao(r.conferencia) : null;
          pintarSelos();
        },
        sequencia,
      });
    },
    notas: (p) => p.appendChild(blocoDeNotas(g.caminho, {
      linhas: 12, aoTocar: (s) => ouvir(g, s).catch(() => {}),
      aoMudarTexto: (t) => { textoDasNotas = t; contar(abas.get("notas").botao, seloDasNotas(t)); },
    }).raiz),
  };

  // A página inteira rola num lugar só (.conteudo), e uma aba mais curta a
  // traria de volta ao topo: cada aba guarda onde estava. Sem isto, ir anotar e
  // voltar perdia o trecho em que se estava — o que a gaveta de notas existia
  // para proteger.
  const rolador = () => raiz.closest(".conteudo") ?? document.scrollingElement;

  function mostrar(id, { focar = false } = {}) {
    const alvo = abas.has(id) ? id : "transcricao";
    // Outra aba pedida pelo endereço no meio da sequência: sai dela antes, para
    // o cabeçalho e as abas voltarem.
    if (naSequencia && alvo !== "ata") naSequencia.sair();
    const antes = [...abas.values()].find((a) => !a.painel.hidden);
    if (antes) antes.rolagem = rolador().scrollTop;
    for (const [outro, a] of abas) {
      const esta = outro === alvo;
      a.botao.setAttribute("aria-selected", String(esta));
      // Uma parada de Tab só para as abas; as setas andam entre elas.
      a.botao.tabIndex = esta ? 0 : -1;
      a.painel.hidden = !esta;
    }
    const a = abas.get(alvo);
    // O CSS esconde a dica do tocador fora da Transcrição: é o trecho que ela
    // descreve (clicar para ouvir), e nas outras abas ela só ocupa linha.
    raiz.dataset.aba = alvo;
    if (!a.montada) {
      a.montada = true;
      a.montagem = montar[alvo](a.painel);
    }
    if (antes && antes !== a) rolador().scrollTop = a.rolagem ?? 0;
    if (alvo === "video") video?.mostrar();
    if (focar) a.botao.focus();
    // Quem precisa de um botão que nasce dentro da aba (o principal) espera a
    // montagem, que pode ainda estar lendo o disco.
    return Promise.resolve(a.montagem);
  }

  /** O padrão de abas: setas, Home e End andam, e a aba escolhida já se mostra. */
  function aoTeclar(e, id) {
    const i = ABAS.indexOf(id);
    const destino = {
      ArrowRight: (i + 1) % ABAS.length, ArrowLeft: (i - 1 + ABAS.length) % ABAS.length,
      Home: 0, End: ABAS.length - 1,
    }[e.key];
    if (destino === undefined) return;
    e.preventDefault();
    mostrar(ABAS[destino], { focar: true });
  }

  // **A transcrição monta sempre**, mesmo aberta noutra aba. A gaveta de
  // falantes lê o estado da revisão, que é de módulo: sem isto, a reunião aberta
  // direto na Ata mostrava — e renomeava — os falantes da reunião aberta antes.
  // A lista é virtual, e montar escondida custa uma leva de 80 linhas.
  const t = abas.get("transcricao");
  t.montada = true;
  montar.transcricao(t.painel);

  mostrarAba = mostrar;
  mostrar(aba, { focar: aba !== "transcricao" });
  if (acaoInicial) acionarNaAba(acaoInicial);
}

/** Põe, troca ou tira o selo de contagem de uma aba. */
function contar(botao, texto) {
  let selo = botao.querySelector(".reuniao-aberta__conta");
  if (!texto) { selo?.remove(); return; }
  if (!selo) {
    selo = document.createElement("span");
    selo.className = "reuniao-aberta__conta";
    botao.appendChild(selo);
  }
  selo.textContent = texto;
}

/**
 * Abre por cima o que o endereço pedir: uma aba da reunião, ou um painel da
 * revisão (falantes, exportar, editar:N), que continua sendo dela.
 */
export function abrirPainel(qual) {
  if (TODAS.includes(qual)) return mostrarAba?.(qual, { focar: true });
  return abrirPainelDaRevisao(qual);
}
