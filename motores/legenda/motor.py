#!/usr/bin/env python3
"""A legenda ao vivo: ASR em streaming, texto sub-segundo durante a reunião.

**O que ele é, e o que ele não é.** Este motor faz **só texto**, e faz enquanto a
pessoa ainda está falando — 0,11 s de mediana entre a palavra sair da boca e
firmar na tela, medido em 60 minutos contínuos
(``docs/FASE7-ROTA.md`` §4). Ele **não** separa falantes, e isso é desenho, não
falta: ao vivo o app afirma só o que sabe com certeza, e o que ele sabe é o que
veio pela faixa do microfone — decidido pelo núcleo, sem custar GPU.

**Ele não substitui a transcrição.** A passada final roda como sempre rodou,
depois da reunião, e é ela que vale. Esta é a camada 1 das três da
``docs/FASE7-ROTA.md`` §3: o rascunho.

Protocolo (``docs/SIDECAR.md``), com uma extensão: **a requisição fica aberta**.

.. code-block:: text

    →  {"id":1,"op":"legendar","idioma":"pt-BR"}
    →  {"id":1,"op":"audio","pcm":"<int16 little-endian em base64>"}   (repetido)
    ←  {"id":1,"tipo":"progresso","firme":"…","tentativo":"…","ate_ms":N}
    →  {"id":1,"op":"encerrar"}
    ←  {"id":1,"tipo":"resultado","texto":"…","duracao":N}

**Por que o áudio vem do núcleo e não é lido daqui.** Seria mais simples este
processo abrir o ``system.wav`` e segui-lo crescendo. Mas ler um WAV **que está
sendo gravado** no Windows depende de semântica de compartilhamento que custou
uma medição para acertar — ``File.OpenRead`` falha e só ``FileShare.ReadWrite``
abre (``Nucleo/Faixas.cs``, o ``T0.5``). Esse conhecimento está no C# e foi
verificado lá; replicá-lo em Python seria refazer a aposta. **Quem já sabe ler,
lê; este motor só recebe.**

**E é o núcleo que mistura as duas faixas**, pela mesma razão de sempre: o
``Faixas.Mix`` soma e normaliza de um jeito que a passada final também usa, e
duas implementações da mesma conta divergem.

Regras que não podem ser esquecidas, e todas já custaram tempo neste projeto:

* **duplicar o fd 1 antes de qualquer import.** O ggml escreve no stdout por
  conta própria, e uma linha dele corrompe o protocolo com um sintoma que não
  aponta para a causa;
* **o texto vem do ``full``, não do ``committed``.** Este modelo não volta atrás:
  o que ele escreve já é definitivo, e o ``tentativo`` do protocolo vai sempre
  vazio. O ``committed`` da biblioteca compara o texto aparado com as peças
  cruas, e basta o modelo soltar dois espaços seguidos para os dois nunca mais
  conferirem — era a legenda que "não firmava nunca" (docs/FASE7-ROTA.md, R6);
* **o modelo fica quente** enquanto a sessão vive. Recarregar por quadro pagaria
  a carga do GGUF cinco vezes por segundo.
"""

import os
import sys

# ANTES de qualquer import pesado, e pela mesma razão dos outros motores.
_protocolo = os.fdopen(os.dup(1), "w", encoding="utf-8", newline="\n")
os.dup2(2, 1)

import base64          # noqa: E402
import json            # noqa: E402
import time            # noqa: E402
from collections import deque  # noqa: E402

VERSAO = "1"

#: O modelo medido no ``R1``. Streaming de verdade, ``pt-BR`` declarado.
ARQUIVO_GGUF = "nemotron-3.5-asr-streaming-0.6b-Q8_0.gguf"
REPO_GGUF = "handy-computer/nemotron-3.5-asr-streaming-0.6b-gguf"

def _threads() -> int:
    """Quantas threads de CPU dar à sessão.

    **O padrão da biblioteca (0) é o pior dos três, medido em 17/09/2026** na
    máquina do dono do produto (Ryzen 5 3400G, 4 núcleos / 8 lógicos), com o
    modelo na CUDA, 10 minutos de reunião real::

        n_threads   velocidade   núcleos   commits
        padrão (0)     4,78x       3,46      475
        2              5,09x       1,43      475
        4              6,50x       1,97      475

    Mesma saída nos três — 475 commits, o primeiro aos 1,2 s. **Limitar aos
    núcleos físicos dá 36% mais velocidade com 43% menos CPU**: o padrão
    sobre-inscreve threads nos lógicos e perde o tempo em disputa.

    Isso importa mais aqui que em qualquer outro motor: a legenda divide a
    máquina com a gravação, com o Meet e com o navegador. Em 17/09 o sidecar
    comia dois núcleos de quatro, e o texto atrasava.

    ``os.cpu_count()`` devolve os **lógicos**; metade é a aproximação dos
    físicos que vale em toda CPU com SMT, e o piso de 2 protege a máquina
    pequena. O teto de 8 existe porque acima disso não se mediu nada.
    """
    logicos = os.cpu_count() or 4
    return max(2, min(8, logicos // 2))


#: A cada quantos quadros mandar um parcial, quando nada firmou. Serve para a
#: tela saber que o motor está vivo durante um silêncio longo, sem inundá-la.
SINAL_DE_VIDA = 25

#: Quantos segundos sem palavra nova até trocar o fluxo por um limpo.
#:
#: Quem passa muito tempo ouvindo silêncio perde o começo da fala seguinte. Em 21
#: voltas de silêncio do acervo, os primeiros 30 s saíram com 74 a 76% das palavras
#: da transcrição final trocando aos 15 s, e com 72% aos 45 s. Trocar antes, aos 5
#: ou aos 10 s, não melhora (31/12/2026).
SEGUNDOS_SEM_TEXTO = 15

#: Quantos quadros o fluxo novo ouve de novo (2 s), para a palavra que começava
#: bem na troca sair inteira. Não repete nada: o fluxo antigo só é trocado
#: depois de muito mais tempo que isso sem escrever.
QUADROS_REOUVIDOS = 10


def _enviar(**campos) -> None:
    _protocolo.write(json.dumps(campos, ensure_ascii=False) + "\n")
    _protocolo.flush()


def _log(texto: str) -> None:
    print(texto, file=sys.stderr, flush=True)


def _gguf_local() -> str | None:
    aqui = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                        "modelos", ARQUIVO_GGUF)
    return aqui if os.path.exists(aqui) else None


class Legendador:
    """O modelo, quente, e o fluxo de streaming aberto sobre ele."""

    def __init__(self) -> None:
        self._modelo = None
        self._fluxo = None
        self._opcoes: dict = {}
        #: Tudo o que já foi escrito desde o começo, e até que ponto do áudio.
        #: O texto **só cresce**: é assim que o núcleo sabe o que é novo.
        self.texto = ""
        self.ate_ms = 0
        # O texto e o áudio de antes do fluxo corrente, que conta os dois do zero.
        self._texto_de_antes = ""
        self._ms_de_antes = 0
        self._ms_ouvidos = 0
        self._amostras_sem_texto = 0
        self._ultimos: deque = deque(maxlen=QUADROS_REOUVIDOS)
        self.recomecos = 0
        self.dispositivo = "?"
        self.motivo: str | None = None

    def carregar(self, id_req: int) -> None:
        if self._modelo is not None:
            return

        _enviar(id=id_req, tipo="progresso", pct=0.0, texto="carregando o modelo")
        import transcribe_cpp as t

        caminho = _gguf_local()
        if caminho:
            _log(f"GGUF local: {caminho}")
        else:
            from huggingface_hub import hf_hub_download
            _log(f"GGUF do HuggingFace: {REPO_GGUF}/{ARQUIVO_GGUF}")
            caminho = hf_hub_download(REPO_GGUF, ARQUIVO_GGUF)

        # No Mac a GPU é o Metal, que o wheel de macOS do transcribe.cpp já traz.
        gpu = "metal" if sys.platform == "darwin" else "cuda"

        # CUDA primeiro, CPU como último recurso — **e dizendo qual foi**. Cair
        # para CPU não é um modo deste app: é o que acontece quando o backend
        # nativo não está registrado, e a diferença precisa chegar ao núcleo.
        # Aqui ela importa mais que nos outros motores: em CPU o Nemotron mediu
        # 0,99× o tempo real (docs/FASE7-RESULTADOS.md §9.1), ou seja, **a
        # legenda não acompanharia a reunião**.
        try:
            self._modelo = t.Model(caminho, backend=gpu)
            self.dispositivo = gpu
        except Exception as e:
            self.motivo = (f"o backend {gpu} do transcribe.cpp não subiu: {e!r}"
                           " — em CPU a legenda não acompanha o tempo real")
            _log(f"SEM GPU: {self.motivo}")
            self._modelo = t.Model(caminho, backend="cpu")
            self.dispositivo = "cpu"

        caps = self._modelo.capabilities
        if not caps.supports_streaming:
            raise RuntimeError(
                f"{ARQUIVO_GGUF} não declara supports_streaming — não serve de legenda")

        _log(f"{ARQUIVO_GGUF} carregado em {self.dispositivo}")

    def abrir(self, id_req: int, idioma: str | None) -> None:
        self.carregar(id_req)
        self._opcoes = {"timestamps": "none"}
        if idioma:
            self._opcoes["language"] = idioma
        self.texto = self._texto_de_antes = ""
        self.ate_ms = self._ms_de_antes = self._ms_ouvidos = 0
        self._ultimos.clear()
        self.recomecos = 0
        self._abrir_fluxo()
        _enviar(id=id_req, tipo="progresso", pct=1.0, texto="pronto",
                dispositivo=self.dispositivo, motivo=self.motivo)

    def _abrir_fluxo(self) -> None:
        self._fluxo = self._modelo.session(n_threads=_threads()).stream(**self._opcoes)
        self._amostras_sem_texto = 0

    def alimentar(self, pcm) -> bool:
        """Entrega um quadro. Devolve se saiu texto novo."""
        u = self._fluxo.feed(pcm)
        self._ultimos.append(pcm)
        self._ms_ouvidos += len(pcm) // 16
        self.ate_ms = self._ms_de_antes + u.audio_committed_ms
        if self._ler():
            self._amostras_sem_texto = 0
            return True

        self._amostras_sem_texto += len(pcm)
        if self._amostras_sem_texto >= SEGUNDOS_SEM_TEXTO * 16000:
            self._recomecar()
        return False

    def _ler(self) -> bool:
        antes = self.texto
        self.texto = f"{self._texto_de_antes} {self._fluxo.text().full}".strip()
        return self.texto != antes

    def _recomecar(self) -> None:
        """Troca o fluxo por um limpo, no silêncio. Não perde nem repete texto."""
        self._fluxo.reset()
        self._texto_de_antes = self.texto
        self._ms_de_antes = self._ms_ouvidos - sum(len(q) // 16 for q in self._ultimos)
        self._abrir_fluxo()
        for quadro in self._ultimos:
            self._fluxo.feed(quadro)
        self.recomecos += 1

    def encerrar(self) -> None:
        """Fecha o fluxo: sai o que o modelo ainda segurava do último segundo."""
        self._fluxo.finalize()
        self._ler()
        self.ate_ms = self._ms_ouvidos
        self._fluxo.reset()


def _pcm_de(b64: str):
    """base64 de int16 little-endian → float32 em [-1, 1], como o motor quer."""
    import numpy as np

    cru = np.frombuffer(base64.b64decode(b64), dtype="<i2")
    return (cru.astype(np.float32) / 32768.0)


def main() -> int:
    L = Legendador()
    aberto: int | None = None
    quadros = 0
    amostras = 0
    t0 = 0.0

    _enviar(tipo="pronto", versao=VERSAO)

    for linha in sys.stdin:
        linha = linha.strip()
        if not linha:
            continue
        try:
            req = json.loads(linha)
        except json.JSONDecodeError:
            continue

        id_req = req.get("id", 0)
        op = req.get("op")

        try:
            if op == "legendar":
                L.abrir(id_req, req.get("idioma"))
                aberto, quadros, amostras, t0 = id_req, 0, 0, time.perf_counter()

            elif op == "audio":
                if aberto is None:
                    _enviar(id=id_req, tipo="erro", erro="não há sessão aberta")
                    continue
                pcm = _pcm_de(req["pcm"])
                amostras += len(pcm)
                quadros += 1

                # **Só quando muda, mais um sinal de vida.** Mandar a cada quadro
                # seria cinco mensagens por segundo para a tela redesenhar; não
                # mandar nunca faria um silêncio longo parecer travamento.
                if L.alimentar(pcm) or quadros % SINAL_DE_VIDA == 0:
                    _enviar(id=aberto, tipo="progresso", firme=L.texto,
                            tentativo="", ate_ms=L.ate_ms)

            elif op == "encerrar":
                if aberto is None:
                    _enviar(id=id_req, tipo="erro", erro="não há sessão aberta")
                    continue
                L.encerrar()
                # O fim sai como os outros parciais, que é como o núcleo grava.
                _enviar(id=aberto, tipo="progresso", firme=L.texto,
                        tentativo="", ate_ms=L.ate_ms)
                d = time.perf_counter() - t0
                _log(f"legenda encerrada: {quadros} quadros, "
                     f"{amostras/16000:.0f}s de áudio em {d:.0f}s, "
                     f"{L.recomecos} recomeço(s)")
                _enviar(id=id_req, tipo="resultado", texto=L.texto,
                        duracao=amostras / 16000.0, dispositivo=L.dispositivo,
                        recomecos=L.recomecos)
                aberto = None

            else:
                _enviar(id=id_req, tipo="erro", erro=f"op desconhecida: {op!r}")

        except Exception as e:
            # **Um erro encerra a requisição, não o motor.** A legenda é um
            # extra; o que não pode acontecer é este processo morrer e levar
            # junto a impressão de que a gravação parou.
            _log(f"erro em {op!r}: {e!r}")
            _enviar(id=id_req, tipo="erro", erro=f"{type(e).__name__}: {e}")
            if op == "legendar":
                aberto = None

    return 0


if __name__ == "__main__":
    raise SystemExit(main())
