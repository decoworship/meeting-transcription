// As bolinhas do trilho: o que está acontecendo, visto de qualquer tela.
//
// Uma por destino, e cada uma acesa pelo trabalho que pertence àquele destino:
//
//   Gravador  — gravando
//   Reuniões  — transcrevendo, separando falantes, escrevendo a ata
//   Ajustes   — saiu versão nova (parada, e não piscando: não é trabalho)
//
// A ata acendia a bolinha de Atas até 24/09/2026, quando Atas deixou de ser
// destino e virou uma aba da reunião. O rótulo da bolinha diz qual das três
// tarefas está rodando — foi a confusão entre elas o defeito de 14/08.
//
// Existem porque este app faz coisas que levam minutos e o usuário sai da tela
// enquanto elas rodam. Antes da Fase 3 nada disso aparecia fora da tela em que
// tinha começado; depois dela, a transcrição aparecia — mas a ata acendia a
// bolinha de Reuniões, porque as duas dividem o mesmo registro e a tela não
// sabia distinguir. Foi o defeito que o dono do produto viu no primeiro uso.
//
// **Gravar não disputa nada com os motores** (capturar áudio não usa GPU), então
// a bolinha do Gravador pode conviver com a de Reuniões. As tarefas de
// Reuniões nunca rodam juntas — o núcleo recusa, porque os modelos não cabem
// juntos na placa e porque a ata precisa da transcrição pronta.

import { pedir, assinar } from "/ponte.js";
import { assinarTranscricoes, transcricoes } from "/transcricoes.js";

const DESTINO_DA_TAREFA = {
  transcricao: "ir-reunioes",
  // A separação de falantes acende a mesma bolinha da transcrição: ela roda
  // sobre a legenda de uma reunião, e é em Reuniões que se vai olhar.
  falantes: "ir-reunioes",
  ata: "ir-reunioes",
};

const ROTULO_DA_TAREFA = {
  transcricao: "transcrevendo",
  falantes: "separando os falantes de",
  ata: "escrevendo a ata de",
};

function acender(id, ligado, rotuloBase, oQue = "") {
  const botao = document.getElementById(id);
  if (!botao) return;

  botao.dataset.ocupado = String(ligado);
  if (ligado) botao.setAttribute("aria-label", `${rotuloBase} — ${oQue}`);
  else botao.removeAttribute("aria-label");
}

/**
 * As tarefas de placa acendem todas a bolinha de Reuniões, e só uma roda por
 * vez — o núcleo recusa a segunda.
 *
 * **Por destino, e não por tarefa.** Transcrição e falantes acendem a MESMA
 * bolinha, e pintar tarefa a tarefa apagava na segunda o que a primeira
 * acendera: de 17/09 a 24/09/2026 a bolinha de Reuniões não acendia com uma
 * transcrição rodando. O tools/checar_transcricao.py pegou, depois de portado
 * para a lista nova.
 */
function pintarTrabalhos() {
  const atual = transcricoes().atual;
  for (const id of new Set(Object.values(DESTINO_DA_TAREFA))) {
    const minha = DESTINO_DA_TAREFA[atual?.tarefa] === id;
    acender(id, minha, "Reuniões",
            minha ? `${ROTULO_DA_TAREFA[atual.tarefa]} ${atual.nome}` : "");
  }
}

function pintarGravador(g) {
  acender("ir-gravador", Boolean(g?.gravando), "Gravador",
          g?.mudo ? "gravando, microfone mudo" : "gravando");
}

/**
 * Saiu versão nova: o ponto no item Ajustes do trilho (prancha 4A, §5.5 do
 * desenho de 08/12/2026).
 *
 * **Era uma linha no topo da lista de Reuniões**, e empurrava a lista todo dia
 * até alguém dispensar. O ponto não empurra nada, e continua à vista de
 * qualquer tela; o aviso inteiro, com o que mudou e onde baixar, mora em
 * Ajustes › Geral, que é onde a pergunta "estou atualizado?" já tinha casa.
 *
 * Conferido na subida e a cada visita à lista de Reuniões (conferirNovidade),
 * que é a cadência de quando o aviso morava nela. Uma vez só não bastava: o app
 * sobe com o Windows, a janela é criada uma vez e reaberta sem recarregar, e
 * num notebook que dorme isso é semanas. O núcleo não guarda nada e o pedido é
 * pequeno. Com o aviso desligado em Ajustes ele nem procura, e responde
 * `desligado` sem `nova`.
 *
 * **O que se dispensa é a versão, e não o ponto**: vista a 0.16.0 em Ajustes ›
 * Geral, ela não acende mais nesta sessão — mas a 0.17.0, quando sair, acende.
 */
let versaoDispensada = null;
let versaoAcesa = null;

function pintarNovidade(ligado) {
  const botao = document.getElementById("ir-config");
  if (!botao) return;
  botao.dataset.novidade = String(ligado);
  if (ligado) botao.setAttribute("aria-label", "Ajustes — saiu versão nova");
  else botao.removeAttribute("aria-label");
}

/**
 * Apaga o ponto e dispensa a versão. Quem chama é Ajustes › Geral ao mostrar o
 * aviso inteiro (configuracoes.js, blocoDeAtualizacao): visto lá, o ponto já
 * disse o que tinha a dizer sobre ela.
 *
 * @param versao a que Geral mostrou; sem ela, a que o ponto acendeu.
 */
export function apagarNovidade(versao = null) {
  versaoDispensada = versao ?? versaoAcesa ?? versaoDispensada;
  versaoAcesa = null;
  pintarNovidade(false);
}

/**
 * Pergunta ao núcleo se saiu versão nova e acende o ponto se for uma que
 * ninguém dispensou. Sem rede, sem GitHub: o ponto fica como estava, e
 * ninguém fica sabendo da tentativa.
 */
export function conferirNovidade() {
  pedir("atualizacao").then((r) => {
    const a = r.atualizacao;
    if (!a) return;
    const nova = !a.desligado && a.nova?.versao ? a.nova.versao : null;
    versaoAcesa = nova && nova !== versaoDispensada ? nova : null;
    pintarNovidade(Boolean(versaoAcesa));
  }).catch(() => {});
}

/**
 * Liga as bolinhas aos dois canais de evento.
 *
 * O estado do gravador é pedido uma vez na subida: ele só é empurrado quando
 * muda ou enquanto grava, e uma janela reaberta no meio de uma gravação ficaria
 * sem bolinha até a próxima mudança.
 */
export function ligarBolinhas() {
  assinarTranscricoes(pintarTrabalhos);
  pintarTrabalhos();

  assinar("gravador", (evento) => pintarGravador(evento.gravador));
  pedir("gravador").then((r) => pintarGravador(r.gravador)).catch(() => {});

  conferirNovidade();
}
