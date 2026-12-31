"""Da fala à ata num Mac de verdade, pela mesma ponte que a página usa.

    python3 mac/Testes/ponta_a_ponta.py texto [pasta onde guardar a gravação]
    python3 mac/Testes/ponta_a_ponta.py ata

``texto`` grava uma conversa com a legenda ao vivo ligada, reabre o núcleo e a
transcreve com os dois separadores de falantes. A fala é do ``say``, o
sintetizador do macOS: uma voz entra como microfone, a outra como áudio do
sistema. ``ata`` baixa o motor e o modelo (2,5 GB) e escreve a ata do começo
dessa conversa.

Usa o núcleo e os motores do PulseMeet já instalado, e baixa os modelos que ainda
não estiverem lá. Configurações e gravações ficam numa pasta temporária; as da
pessoa não são lidas nem tocadas.

**A captura fica de fora**: quem a prova é o captura_real.py.
"""
import contextlib
import json
import os
import pathlib
import re
import shutil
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
    (0, "Sobre o treinamento da equipe, conseguimos marcar para a segunda semana de janeiro."),
    (1, "Ótimo. São doze pessoas, e metade delas vai participar de forma remota."),
    (0, "Vou reservar a sala grande e confirmar os equipamentos com o pessoal da infraestrutura."),
    (1, "O relatório de vendas ainda tem um erro na coluna de descontos. Alguém já olhou isso?"),
    (0, "Eu corrigi ontem à noite, mas falta atualizar o painel com os números novos."),
    (1, "Então amanhã cedo eu reviso o painel e aviso se encontrar alguma diferença."),
    (0, "O último assunto é a mudança do servidor, que ficou para depois das férias."),
    (1, "Concordo. Mudar agora seria arriscado, porque ninguém estaria aqui para acompanhar."),
    (0, "Fechado. Obrigado a todos, e até a próxima reunião."),
]


# A placa virtual do GitHub não multiplica matrizes, e cada conta volta ao
# processador: lá a ata passou de 25 minutos, e a legenda andou à metade da
# velocidade da fala. O que depende de velocidade vai direto ao processador; num
# Mac de verdade, a prova usa a placa em tudo.
VIRTUAL = subprocess.run(["sysctl", "-n", "kern.hv_vmm_present"],
                         capture_output=True, text=True).stdout.strip() == "1"


@contextlib.contextmanager
def nucleo(casa, **na_virtual):
    """O núcleo aberto; ``na_virtual`` é o ambiente dele só na máquina do GitHub."""
    c = Casca(casa, "--gravacoes", str(casa / "gravacoes"), **(na_virtual if VIRTUAL else {}))
    c.esperar_comando("pronto", 30)
    try:
        yield c
    finally:
        c.p.stdin.close()
        c.p.wait(20)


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
    while not c.filas["P"].empty():
        c.filas["P"].get()
    bloco, t0 = TAXA // 50, time.monotonic()
    for i in range(0, len(faixas[0]), bloco):
        time.sleep(max(0, t0 + i / TAXA - time.monotonic()))
        for n in (0, 1):
            c.enviar("A", bytes([n]) + faixas[n][i:i + bloco].tobytes())
    ao_vivo = [p for p in map(json.loads, list(c.filas["P"].queue)) if p.get("legenda")]
    c.pedir("parar-gravacao")
    return len(faixas[0]) / TAXA, ao_vivo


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
        # Se o Metal faltar, a prova segue na CPU e diz em qual rodou, em vez de
        # parar no aviso que o app dá.
        (dados / "app.json").write_text(json.dumps({"permitir_cpu": True, "legenda_ao_vivo": True}))
        # O motor de ata conta aqui a que velocidade lê e escreve.
        os.environ["LLAMA_ARG_LOG_FILE"] = str(casa / "llama.log")
        try:
            {"texto": do_som_ao_texto, "ata": do_texto_a_ata}[sys.argv[1]](casa, grav)
        finally:
            for registro in (dados / "registro.log", casa / "llama.log"):
                if registro.exists():
                    print(f"── {registro.name}\n{registro.read_text(errors='replace')}")
    print("tudo certo")


def do_som_ao_texto(casa, grav):
    falhas = []

    # Uma etapa que reprova não esconde a seguinte: cada rodada no Mac custa
    # minutos de fila.
    def etapa(prova, *a):
        try:
            prova(*a)
        except AssertionError as e:
            print(f"  FALHOU · {e}", flush=True)
            falhas.append(str(e)[:80])

    with nucleo(casa, TRANSCRIBE_BACKENDS="cpu") as c:
        for modelo in ("parakeet-ultra", "nemotron-asr-streaming"):
            r = c.pedir("baixar-pacote", prazo=900, modelo=modelo)
            assert not r.get("erro"), r["erro"]
        ok("o motor de modelos baixou o Parakeet Ultra e o da legenda")
        duracao, ao_vivo = gravar(c, montar(casa))
        pasta = str(next(grav.iterdir()))
        etapa(gravacao, pasta, duracao)
        etapa(legenda, c, pasta, ao_vivo, duracao)
    with nucleo(casa) as c:
        etapa(transcricao, c, pasta, duracao)
    if len(sys.argv) > 2:
        shutil.copytree(pasta, sys.argv[2])
    assert not falhas, falhas


def conferir_palavras(textos, minimo, faixas=(0, 1)):
    ditas = set(palavras(" ".join(f for faixa, f in CONVERSA if faixa in faixas)))
    achadas = ditas & set(palavras(" ".join(textos)))
    assert len(achadas) >= minimo * len(ditas), f"faltaram {sorted(ditas - achadas)}"
    return f"{len(achadas)} de {len(ditas)} palavras"


def gravacao(pasta, duracao):
    # Uma correção é a da partida. O resto é fala cortada: foram mil nesta mesma
    # prova, com a legenda tomando o processador e o som chegando atrasado.
    faixas = json.loads((pathlib.Path(pasta) / "meta.json").read_text())["tracks"]
    vezes = {nome: f["drift_corrections"] for nome, f in faixas.items()}
    assert max(vezes.values()) <= 3, f"o gravador cortou a fala: {vezes} correções"
    ok(f"gravou {duracao:.0f} s de conversa em duas faixas, com a legenda ligada e sem cortar a fala")


def legenda(c, pasta, ao_vivo, duracao):
    horarios = [p["legenda"]["ate_s"] for p in ao_vivo if p["legenda"]["novo"].strip()]
    print(f"     durante a gravação: {len(horarios)} pedaços na tela, dos {horarios[:1]} aos {horarios[-1:]} s")
    # O horário é o do áudio: não depende da velocidade da máquina.
    assert horarios and horarios[0] < 10, "a legenda não escreveu a primeira fala"
    assert horarios == sorted(horarios) and horarios[-1] <= duracao, f"horários errados: {horarios}"

    # Ela fecha depois da gravação, e só então separa os falantes.
    limite = time.monotonic() + 180
    while not (r := c.pedir("legenda-gravada", gravacao=pasta)).get("legenda_falantes"):
        assert time.monotonic() < limite, f"a legenda não fechou: {r.get('legenda_gravada')}"
        time.sleep(1)
    falas = r["legenda_gravada"]
    for f in falas:
        print(f"       {f.get('falante')}: {f['texto'].strip()}")
    ok(f"legenda ao vivo: {conferir_palavras([f['texto'] for f in falas], 0.8)}")
    suas = [f["texto"] for f in falas if f.get("falante") == "You"]
    outros = [f["texto"] for f in falas if f.get("falante") != "You"]
    ok(f"cada fala com quem falou: suas, {conferir_palavras(suas, 0.7, [0])}; "
       f"dos outros, {conferir_palavras(outros, 0.7, [1])}")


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
        achadas = conferir_palavras([s["text"] for s in trechos], 0.9)
        falantes = {s.get("speaker") for s in trechos}
        assert len(falantes) >= 2 and None not in falantes, falantes
        ok(f"{diarizador}: {achadas}, {len(falantes)} falantes, {duracao / levou:.1f}× o tempo real")


def do_texto_a_ata(casa, grav):
    with nucleo(casa, LLAMA_ARG_DEVICE="none") as c:
        ata(c, grav)


def ata(c, grav):
    r = c.pedir("baixar-motor-de-ata", prazo=300)
    assert not r.get("erro") and r["motor_de_ata"]["instalado"], r
    servidor = pathlib.Path(r["motor_de_ata"]["pasta"]) / "llama-server"
    v = subprocess.run([servidor, "--list-devices"], capture_output=True, text=True, timeout=60)
    assert v.returncode == 0 and "MTL0" in v.stdout + v.stderr, v
    ok("o motor de ata baixou, abre e acha a placa do Mac")
    r = c.pedir("baixar-pacote", prazo=900, modelo="qwen3-4b-instruct")
    assert not r.get("erro"), r["erro"]
    ok("o modelo de ata baixou")

    # Só o começo da conversa: sem a placa, ler é lento.
    pasta = grav / "2026-12-30_10-00-00"
    pasta.mkdir()
    (pasta / "transcricao.json").write_text(json.dumps({"language": "pt", "duration": 24, "segments": [
        {"start": i * 6, "end": i * 6 + 5, "speaker": ("You", "Speaker 1")[quem], "text": fala}
        for i, (quem, fala) in enumerate(CONVERSA[:4])]}))
    r = c.pedir("gerar-ata", gravacao=str(pasta), modelo="cliente-update")
    assert not r.get("erro"), r["erro"]
    levou = esperar(c, str(pasta), 1500)
    texto = (pasta / "ata.md").read_text()
    print(texto)
    assert "orçamento" in texto and "contrato" in texto, "a ata não fala da reunião"
    ok(f"escreveu uma ata em {levou:.0f} s")


if __name__ == "__main__":
    main()
