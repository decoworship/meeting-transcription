"""Da fala à ata num Mac de verdade, pela mesma ponte que a página usa.

    python3 mac/Testes/ponta_a_ponta.py [--ata]

Usa o núcleo e os motores do PulseMeet já instalado, e baixa o Parakeet se ele
ainda não estiver lá. A fala é do ``say``, o sintetizador do macOS: uma voz entra
como microfone, a outra como áudio do sistema. Configurações e gravações ficam
numa pasta temporária; as da pessoa não são lidas nem tocadas.

**A captura fica de fora**: quem a prova é o captura_real.py.

``--ata`` baixa também o modelo de ata (2,5 GB) e escreve uma.
"""
import json
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import time
import unicodedata
import wave
from array import array

APOIO = pathlib.Path.home() / "Library/Application Support/PulseMeet"
os.environ.setdefault("NUCLEO", "/Applications/PulseMeet.app/Contents/Resources/nucleo/PulseMeetNucleo")
os.environ.setdefault("PULSEMEET_MOTORES", str(APOIO / "motores"))
MOTORES = pathlib.Path(os.environ["PULSEMEET_MOTORES"])
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[2] / "tools"))
from provar_nucleo_mac import TAXA, Casca, ok  # noqa: E402

# (faixa, fala): 0 é o microfone, 1 é o sistema.
CONVERSA = [
    (0, "Bom dia, pessoal. Vamos começar a reunião de hoje pelo orçamento do projeto."),
    (1, "Bom dia. O orçamento foi aprovado ontem pela diretoria, sem nenhuma alteração."),
    (0, "Perfeito. Então eu envio a proposta para o cliente na sexta-feira."),
    (1, "Combinado. Eu preparo o contrato e mando para você até quarta-feira."),
]


def palavras(texto):
    sem = unicodedata.normalize("NFD", texto.lower())
    return re.findall(r"[a-z]+", "".join(c for c in sem if not unicodedata.combining(c)))


def vozes():
    """Duas vozes de português, de preferência; senão, as duas primeiras."""
    lista = re.findall(r"^(.+?)\s+([a-z]{2,3}[_-]\w+)\s+#",
                       subprocess.run(["say", "-v", "?"], capture_output=True, text=True).stdout, re.M)
    pt = [n for n, l in lista if l.startswith("pt")]
    assert pt, f"nenhuma voz de português neste Mac: {lista}"
    return pt[0], pt[1] if len(pt) > 1 else pt[0]


def falar(voz, texto, pasta):
    arquivo = pasta / "fala.wav"
    subprocess.run(["say", "-v", voz, "-o", str(arquivo), f"--data-format=LEI16@{TAXA}", texto],
                   check=True, timeout=60)
    with wave.open(str(arquivo)) as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (TAXA, 1, 2)
        a = array("h", w.readframes(w.getnframes()))
    assert len(a) > TAXA, f"o say devolveu {len(a)} amostras para {texto!r}"
    return array("f", (x / 32768 for x in a))


def montar(pasta):
    """As duas faixas, com cada fala na sua vez."""
    faixas = [array("f"), array("f")]
    v = vozes()
    print(f"     vozes: {v[0]} e {v[1]}")
    for faixa, texto in CONVERSA:
        fala = falar(v[faixa], texto, pasta)
        fala.extend([0.0] * (TAXA // 2))
        faixas[faixa].extend(fala)
        faixas[1 - faixa].extend([0.0] * len(fala))
    return faixas


def gravar(c, faixas):
    c.comando("dispositivos", entradas=[{"id": "m1", "nome": "Microfone de teste", "padrao": True}])
    assert c.pedir("gravar")["gravador"]["gravando"]
    c.esperar_comando("capturar")
    # No compasso do relógio, porque é a ele que o gravador alinha as faixas.
    bloco, t0 = TAXA // 50, time.monotonic()
    for i in range(0, len(faixas[0]), bloco):
        time.sleep(max(0, t0 + i / TAXA - time.monotonic()))
        for n in (0, 1):
            c.enviar("A", bytes([n]) + faixas[n][i:i + bloco].tobytes())
    c.pedir("parar-gravacao")
    return len(faixas[0]) / TAXA


def memoria_dos_motores():
    """Quanto os motores ocupam agora, em GB."""
    linhas = subprocess.run(["ps", "-axo", "rss=,command="], capture_output=True, text=True).stdout.splitlines()
    return sum(int(l.split()[0]) for l in linhas if str(MOTORES) in l) / 1e6


def esperar(c, pasta, prazo):
    """Espera o trabalho em curso (transcrição ou ata) acabar."""
    inicio, etapas, pico = time.monotonic(), {}, 0
    while time.monotonic() - inicio < prazo:
        t = c.pedir("transcricoes", prazo=60)["transcricoes"]
        if t.get("atual"):
            etapas.setdefault(t["atual"].get("etapa"), time.monotonic())
            pico = max(pico, memoria_dos_motores())
        elif (u := t.get("ultimo")) and u["gravacao"] == pasta:
            assert not u.get("erro"), u["erro"]
            fim = time.monotonic()
            marcas = list(etapas.items()) + [("", fim)]
            print("     " + " · ".join(f"{e} {b - a:.1f}s" for (e, a), (_, b) in zip(marcas, marcas[1:]))
                  + f" · pico de {pico:.1f} GB nos motores")
            return fim - inicio
        time.sleep(0.2)
    raise AssertionError(f"não acabou em {prazo}s: {t}")


def main():
    with tempfile.TemporaryDirectory() as tmp:
        casa = pathlib.Path(tmp).resolve()
        grav, dados = casa / "gravacoes", casa / ".meeting-transcription"
        dados.mkdir()
        # Numa máquina virtual o Metal pode faltar. A prova segue na CPU e diz
        # em qual rodou, em vez de parar no aviso que o app dá.
        (dados / "app.json").write_text(json.dumps({"permitir_cpu": True, "legenda_ao_vivo": True}))
        c = Casca(casa, "--gravacoes", str(grav))
        c.esperar_comando("pronto", 30)
        try:
            provar(c, casa, grav)
        finally:
            c.p.stdin.close()
            c.p.wait(20)
            registro = dados / "registro.log"
            print("── registro.log\n" + (registro.read_text() if registro.exists() else "(não há)"))
    print("tudo certo")


def provar(c, casa, grav):
    for modelo in ("parakeet-ultra", "nemotron-asr-streaming"):
        r = c.pedir("baixar-pacote", prazo=900, modelo=modelo)
        assert not r.get("erro"), r["erro"]
    ok("o motor de modelos baixou o Parakeet Ultra e o da legenda")

    duracao = gravar(c, montar(casa))
    pasta = str(next(grav.iterdir()))
    ok(f"gravou {duracao:.0f} s de conversa em duas faixas")

    # Uma etapa que reprova não esconde a seguinte: cada rodada no Mac custa
    # minutos de fila.
    falhas = []
    for etapa in (legenda, transcricao, ata):
        try:
            etapa(c, pasta, duracao)
        except AssertionError as e:
            print(f"  FALHOU · {etapa.__name__}: {e}", flush=True)
            falhas.append(etapa.__name__)
    assert not falhas, falhas


def conferir_palavras(textos, minimo):
    ditas = set(palavras(" ".join(f for _, f in CONVERSA)))
    achadas = ditas & set(palavras(" ".join(textos)))
    assert len(achadas) >= minimo * len(ditas), f"faltaram {sorted(ditas - achadas)}"
    return f"{len(achadas)} de {len(ditas)} palavras"


def legenda(c, pasta, duracao):
    # Ela fecha depois da gravação, e só então separa os falantes.
    limite = time.monotonic() + 180
    while not (r := c.pedir("legenda-gravada", gravacao=pasta)).get("legenda_falantes"):
        assert time.monotonic() < limite, f"não fechou: {r}"
        time.sleep(1)
    falas = r.get("legenda_gravada") or []
    for f in falas:
        print(f"       {f.get('falante')}: {f['texto'].strip()}")
    ok(f"legenda ao vivo: {conferir_palavras([f['texto'] for f in falas], 0.5)}")


def transcricao(c, pasta, duracao):
    if sys.platform == "darwin":
        padrao = c.pedir("config")["config"]
        escolhas = padrao["modelo_padrao"], padrao["diarizacao_padrao"]
        assert escolhas == ("parakeet-ultra", "nemotron-3"), f"os padrões do Mac são outros: {escolhas}"
    for diarizador in ("community-1", "nemotron-3"):
        r = c.pedir("transcrever", gravacao=pasta, modelo="parakeet-ultra", idioma="pt", diar_model=diarizador)
        assert not r.get("erro"), r["erro"]
        levou = esperar(c, pasta, 900)
        trechos = json.loads(c.pedir("transcricao", gravacao=pasta)["transcricao"])["segments"]
        for s in trechos:
            print(f"       {s.get('speaker')}: {s['text'].strip()}")
        achadas = conferir_palavras([s["text"] for s in trechos], 0.7)
        falantes = {s.get("speaker") for s in trechos}
        assert len(falantes) >= 2 and None not in falantes, falantes
        ok(f"{diarizador}: {achadas}, {len(falantes)} falantes, {duracao / levou:.1f}× o tempo real")


def ata(c, pasta, duracao):
    r = c.pedir("baixar-motor-de-ata", prazo=300)
    assert not r.get("erro") and r["motor_de_ata"]["instalado"], r
    servidor = pathlib.Path(r["motor_de_ata"]["pasta"]) / "llama-server"
    v = subprocess.run([servidor, "--version"], capture_output=True, text=True, timeout=60)
    assert v.returncode == 0, v
    ok("o motor de ata baixou, extraiu e abre")
    if "--ata" not in sys.argv:
        return

    r = c.pedir("baixar-pacote", prazo=900, modelo="qwen3-4b-instruct")
    assert not r.get("erro"), r["erro"]
    ok("o modelo de ata baixou")
    r = c.pedir("gerar-ata", gravacao=pasta, modelo="cliente-update")
    assert not r.get("erro"), r["erro"]
    levou = esperar(c, pasta, 1500)
    texto = (pathlib.Path(pasta) / "ata.md").read_text()
    print(texto)
    assert len(texto) > 200, texto
    ok(f"escreveu uma ata em {levou:.0f} s")


if __name__ == "__main__":
    main()
