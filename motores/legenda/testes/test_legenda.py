"""O texto da legenda: quando firma, com que horário, e até onde vai.

O modelo é medido por ``tools/medir_asr_final.py legenda``; aqui fica o que o
motor acrescenta por conta própria. A biblioteca é de mentira, mas monta o texto
como a verdadeira — inclusive no defeito que fazia a legenda não firmar.

    uv run --with pytest python -m pytest motores/legenda/testes -v
"""
import base64
import importlib.util
import json
import os
import struct
import sys
from pathlib import Path
from types import ModuleType, SimpleNamespace

import pytest

QUADRO_MS = 200


class Fluxo:
    """O ``Stream`` do ``transcribe_cpp`` 0.4.1, no que interessa ao motor.

    ``fala`` diz que peças do modelo cada quadro de áudio contém. Elas saem um
    segundo depois, quando o modelo já ouviu o que vem adiante, ou no
    ``finalize``. O ``full`` sai sem espaço repetido nem nas pontas; o
    ``committed`` é o quanto dele confere com as peças **cruas**, só sem o
    primeiro espaço. Duas peças com espaço seguidas, e os dois nunca mais conferem.
    """

    ADIANTE = 5

    def __init__(self, fala):
        self._fala, self._ouvidos, self._lidos = fala, [], 0
        self._cruas = self._firme = ""

    def _ler(self, ate, no_fim=False):
        antes = self.text()
        for quadro in self._ouvidos[self._lidos:ate]:
            self._cruas += "".join(self._fala.get(quadro, ()))
            self._lidos += 1
        cheio = " ".join(self._cruas.split())
        self._firme = cheio if no_fim else os.path.commonprefix(
            [cheio, self._cruas.removeprefix(" ")])
        agora = self.text()
        return SimpleNamespace(audio_committed_ms=self._lidos * QUADRO_MS,
                               committed_changed=agora.committed != antes.committed,
                               tentative_changed=agora.tentative != antes.tentative)

    def feed(self, pcm):
        self._ouvidos.append(round(float(pcm[0]) * 32768))
        return self._ler(max(0, len(self._ouvidos) - self.ADIANTE))

    def finalize(self):
        return self._ler(len(self._ouvidos), no_fim=True)

    def text(self):
        cheio = " ".join(self._cruas.split())
        return SimpleNamespace(full=cheio, committed=self._firme,
                               tentative=cheio[len(self._firme):])

    def reset(self):
        pass


@pytest.fixture
def legendar(monkeypatch):
    """Roda o motor pelo protocolo: os parciais com texto, e a última mensagem."""
    spec = importlib.util.spec_from_file_location(
        "motor_da_legenda", Path(__file__).resolve().parents[1] / "motor.py")
    motor = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(motor)

    def rodar(quadros, fala, recomeca_aos=motor.SEGUNDOS_SEM_TEXTO):
        ditas = []
        modelo = SimpleNamespace(
            capabilities=SimpleNamespace(supports_streaming=True),
            session=lambda **_: SimpleNamespace(stream=lambda **_: Fluxo(fala)))
        biblioteca = ModuleType("transcribe_cpp")
        biblioteca.Model = lambda *_, **__: modelo
        monkeypatch.setitem(sys.modules, "transcribe_cpp", biblioteca)
        monkeypatch.setattr(motor, "SEGUNDOS_SEM_TEXTO", recomeca_aos)
        monkeypatch.setattr(motor, "_gguf_local", lambda: "modelo.gguf")
        monkeypatch.setattr(motor, "_enviar", lambda **m: ditas.append(m))
        # cada quadro leva o próprio número no áudio: é por ele que o Fluxo sabe
        # o que foi dito, mesmo ouvindo o mesmo pedaço duas vezes
        audio = [{"id": 1, "op": "audio", "pcm": base64.b64encode(
                     struct.pack("<h", n) * (QUADRO_MS * 16)).decode()}
                 for n in range(1, quadros + 1)]
        monkeypatch.setattr(sys, "stdin", [json.dumps(p) for p in (
            {"id": 1, "op": "legendar", "idioma": "pt-BR"}, *audio,
            {"id": 1, "op": "encerrar"})])
        motor.main()
        assert not [m for m in ditas if m["tipo"] == "erro"], ditas
        return [m for m in ditas if m.get("firme")], ditas[-1]

    return rodar


def firmou(parciais, texto):
    """O horário com que ``texto`` saiu firme pela primeira vez."""
    return next((m["ate_ms"] for m in parciais if m["firme"] == texto), None)


@pytest.mark.parametrize("comeco", [(" ", " B", "om"), (" ", "B", "om"), (" B", "om")])
def test_a_fala_firma_na_hora_em_qualquer_partida(legendar, comeco):
    """Uma em cada três partidas solta ``' '`` e depois ``' B'``: não firmava nunca."""
    parciais, fim = legendar(30, {5: comeco, 10: (" dia",)})
    assert firmou(parciais, "Bom") == 1000
    assert firmou(parciais, "Bom dia") == 2000
    assert fim["texto"] == "Bom dia"


def test_espaco_repetido_no_meio_nao_para_a_legenda(legendar):
    parciais, _ = legendar(30, {5: (" oi",), 8: (" ",), 10: (" tudo", " bem")})
    assert firmou(parciais, "oi") == 1000
    assert firmou(parciais, "oi tudo bem") == 2000


def test_o_fim_da_fala_sai_como_parcial_com_horario(legendar):
    """O modelo segura o último segundo, e só o solta ao encerrar."""
    parciais, fim = legendar(20, {5: (" Bom", " dia"), 18: (" a", " todos")})
    assert firmou(parciais, "Bom dia a todos") == 4000
    assert fim["tipo"] == "resultado" and fim["texto"] == "Bom dia a todos"


def test_a_volta_do_silencio_sai_uma_vez_so_e_na_hora_certa(legendar):
    """O fluxo que recomeça no silêncio não corta nem repete palavra.

    Um quadro de cada vez, para passar por cima do instante do recomeço.
    """
    for volta in range(7, 60):
        parciais, fim = legendar(70, {5: (" Bom", " dia"), volta: (" vol", "tei")},
                                 recomeca_aos=3)
        assert firmou(parciais, "Bom dia voltei") == volta * QUADRO_MS, volta
        assert fim["texto"] == "Bom dia voltei", volta
        horarios = [m["ate_ms"] for m in parciais]
        assert horarios == sorted(horarios) and horarios[-1] == 70 * QUADRO_MS, volta


def test_quem_esta_falando_nao_ve_recomeco(legendar):
    """O recomeço custa o contexto do modelo: enquanto sai texto, o fluxo é um só."""
    _, fim = legendar(70, {n: (" pa",) for n in range(5, 60, 4)}, recomeca_aos=3)
    assert fim["texto"] == " ".join(["pa"] * 14)
    assert fim["recomecos"] == 0
