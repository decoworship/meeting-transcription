"""Grava com o PulseMeet instalado, pelos cliques de uma pessoa, e confere as faixas.

    python3 mac/Testes/captura_real.py <pasta das fotos> [--longa]

**Só na máquina descartável do GitHub**, e por isso ele se recusa fora dela:
escreve no banco de permissões do macOS o que uma pessoa daria em Ajustes do
Sistema, e instala uma placa de som virtual (BlackHole), que devolve no
microfone o que sai no alto-falante.

O que toca é um tom de 440 Hz. Como as duas faixas ouvem o mesmo som, a
diferença entre elas é o erro de alinhamento da captura; e o microfone, mudo no
meio, prova que cada faixa é a que diz ser. As outras gravações passam pelo que
acontece numa reunião de verdade: o processador tomado por outros programas, o som
que passa a sair pelo fone, o fone que cai, a captura do macOS que para sem avisar,
a tela que apaga; e, com ``--longa``, vinte minutos sem ninguém mexer no Mac.
"""
import ctypes
import json
import math
import os
import pathlib
import re
import subprocess
import sys
import tempfile
import time
import wave
from array import array
from statistics import median

APP = "/Applications/PulseMeet.app"
IDENTIDADE = "decoworship.PulseMeet"
PLACA = "BlackHole 2ch"
SEGUNDOS = 12          # quanto o tom toca
JANELA = 800           # 50 ms a 16 kHz, 22 ciclos inteiros de 440 Hz


def rodar(*c, exigir=True, prazo=60):
    # `replace` porque o pmset não escreve os acentos em UTF-8.
    r = subprocess.run(c, capture_output=True, text=True, errors="replace", timeout=prazo)
    if exigir and r.returncode:
        raise RuntimeError(f"{' '.join(c)[:200]}\n{r.stdout}{r.stderr}")
    return (r.stdout + r.stderr).strip()


def ok(texto):
    print("  ok ·", texto, flush=True)


def permitir():
    """As duas permissões, presas à assinatura deste app como o macOS prende."""
    exigencia = re.search(r"designated => (.+)", rodar("codesign", "-d", "-r-", APP)).group(1)
    with tempfile.TemporaryDirectory() as t:
        rodar("csreq", f"-r={exigencia}", "-b", f"{t}/r")
        prova = pathlib.Path(f"{t}/r").read_bytes().hex()
    da_pessoa = str(pathlib.Path.home() / "Library/Application Support/com.apple.TCC/TCC.db")
    do_sistema = "/Library/Application Support/com.apple.TCC/TCC.db"
    for servico, banco in (("kTCCServiceMicrophone", da_pessoa), ("kTCCServiceScreenCapture", do_sistema)):
        rodar("sudo", "sqlite3", banco,
              f"DELETE FROM access WHERE service='{servico}' AND client='{IDENTIDADE}';"
              "INSERT INTO access (service, client, client_type, auth_value, auth_reason, auth_version,"
              " csreq, indirect_object_identifier, flags) VALUES"
              f" ('{servico}', '{IDENTIDADE}', 0, 2, 4, 1, X'{prova}', 'UNUSED', 0);")
    rodar("sudo", "pkill", "-9", "tccd", exigir=False)
    # O pedido de microfone da abertura anterior ainda está na tela.
    rodar("pkill", "-x", "UserNotificationCenter", exigir=False)
    time.sleep(2)
    ok("permissões dadas")


def placa_de_som():
    os.environ.update(HOMEBREW_NO_AUTO_UPDATE="1", HOMEBREW_NO_INSTALL_CLEANUP="1")
    print("     antes:", rodar("system_profiler", "SPAudioDataType") or "nenhuma placa de som")
    rodar("brew", "install", "--cask", "blackhole-2ch", prazo=300)
    rodar("brew", "install", "switchaudio-osx", prazo=300)
    rodar("sudo", "killall", "-9", "coreaudiod", exigir=False)
    for _ in range(20):
        time.sleep(1)
        if PLACA in (todas := rodar("SwitchAudioSource", "-a", exigir=False)):
            break
    else:
        raise AssertionError(f"{PLACA} não apareceu: {todas!r}")
    for lado in ("input", "output"):
        rodar("SwitchAudioSource", "-t", lado, "-s", PLACA)
    ok(f"placa de som virtual: {', '.join(todas.splitlines())}")


def menu(item):
    """Clica num item do ícone da barra de menus.

    Abrir o menu só devolve o controle quando ele fecha, e o System Events fica
    preso junto: matá-lo é o que deixa o segundo clique acontecer.
    """
    icone = 'tell application "System Events" to tell process "PulseMeet" to '
    abrir = subprocess.Popen(["osascript", "-e", icone + "click menu bar item 1 of menu bar 2"],
                             stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    time.sleep(1)
    rodar("killall", "System Events", exigir=False)
    abrir.wait(10)
    return rodar("osascript", "-e",
                 icone + f'click menu item "{item}" of menu 1 of menu bar item 1 of menu bar 2')


def foto(pasta, nome):
    rodar("screencapture", "-x", str(pasta / f"{nome}.png"), exigir=False)


def ler(p):
    with wave.open(str(p)) as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (16000, 1, 2)
        return array("h", w.readframes(w.getnframes()))


def volume_do_tom(a):
    """A amplitude dos 440 Hz a cada 50 ms, de 0 a 1."""
    seno = [math.sin(2 * math.pi * 440 * i / 16000) for i in range(JANELA)]
    cosseno = [math.cos(2 * math.pi * 440 * i / 16000) for i in range(JANELA)]
    saida = []
    for j in range(0, len(a) - JANELA + 1, JANELA):
        t = a[j:j + JANELA]
        saida.append(2 * math.hypot(sum(map(float.__mul__, seno, map(float, t))),
                                    sum(map(float.__mul__, cosseno, map(float, t)))) / JANELA / 32768)
    return saida


def desenho(v):
    """Um caractere por 100 ms (mais, nas longas), para ler a gravação no registro."""
    passo = max(2, len(v) // 400)
    return "".join(" .:-=+*#%@"[min(9, int(max(v[i:i + passo]) * 30))] for i in range(0, len(v), passo))


def main():
    assert os.environ.get("GITHUB_ACTIONS"), "só na máquina descartável do GitHub: mexe nas permissões do macOS"
    fotos = pathlib.Path(sys.argv[1])
    fotos.mkdir(parents=True, exist_ok=True)
    print("    ", rodar("csrutil", "status", exigir=False))
    placa_de_som()
    permitir()

    trabalho = pathlib.Path(tempfile.mkdtemp())
    grav = trabalho / "gravacoes"
    tom = trabalho / "tom.wav"
    with wave.open(str(tom), "wb") as w:
        w.setnchannels(1), w.setsampwidth(2), w.setframerate(48000)
        w.writeframes(array("h", (int(0.3 * 32767 * math.sin(2 * math.pi * 440 * i / 48000))
                                  for i in range(SEGUNDOS * 48000))).tobytes())

    registro = pathlib.Path.home() / ".meeting-transcription/registro.log"
    rodar("open", "-n", APP, "--args", "--gravacoes", str(grav))
    time.sleep(12)
    foto(fotos, "aberto")
    falhas = []
    curtas = [reuniao, mac_ocupado, muda_a_saida, aparelhos_somem, captura_para, tela_apaga]
    for prova in [reuniao_longa] if "--longa" in sys.argv else curtas:
        print(f"  -- {prova.__name__}", flush=True)
        try:
            prova(grav, tom, fotos)
        except Exception as e:
            foto(fotos, f"erro-{prova.__name__}")
            # O que o serviço de captura do macOS diz do que aconteceu.
            (fotos / f"replayd-{prova.__name__}.txt").write_text(rodar(
                "log", "show", "--last", "2m", "--info", "--style", "compact",
                "--predicate", 'process == "replayd" OR process == "PulseMeet"', exigir=False, prazo=120))
            print(f"  FALHOU · {prova.__name__}: {e!r}\n     a barra de menus:", rodar(
                "osascript", "-e", 'tell application "System Events" to tell process "PulseMeet" to '
                "get {role, name, description} of every UI element of menu bar 2", exigir=False), flush=True)
            falhas.append(prova.__name__)
    print("── registro.log\n" + "\n".join(registro.read_text().splitlines()[-40:]))
    rodar("pkill", "-x", "PulseMeet", exigir=False)
    assert not falhas, falhas
    print("tudo certo")


def gravar(grav, enquanto):
    """Grava enquanto `enquanto` acontece; devolve o volume do tom em cada faixa."""
    antes = set(grav.glob("*/mic.wav"))
    menu("Gravar")
    try:
        time.sleep(3)
        enquanto()
        time.sleep(1.5)
    finally:   # a prova seguinte começa com nada gravando
        menu("Encerrar a gravação")
        time.sleep(3)
    pasta = (set(grav.glob("*/mic.wav")) - antes).pop().parent
    mic, sis = ler(pasta / "mic.wav"), ler(pasta / "system.wav")
    vm, vs = volume_do_tom(mic), volume_do_tom(sis)
    print(f"     mic    {len(mic) / 16000:6.2f} s |{desenho(vm)}|")
    print(f"     system {len(sis) / 16000:6.2f} s |{desenho(vs)}|")
    print("     " + json.dumps(json.loads((pasta / "meta.json").read_text()).get("tracks"), ensure_ascii=False))
    assert abs(len(mic) - len(sis)) < 16000 * 0.3, "as faixas têm tamanhos diferentes"
    return mic, vm, vs


def tom_inteiro(v, nome):
    """Onde o tom soa, em trechos de 50 ms, sem falha no meio."""
    ha = [i for i, x in enumerate(v) if x > max(max(v) / 2, 0.02)]
    assert ha, f"{nome}: o tom não entrou na faixa"
    trechos = ha[-1] - ha[0] + 1
    assert abs(trechos / 20 - SEGUNDOS) < 0.3 and trechos - len(ha) <= 2, (
        f"{nome}: o tom durou {trechos / 20} s, com {trechos - len(ha)} buracos de 50 ms")
    return ha


def sem_cortes(grav):
    """O gravador põe silêncio na partida, até o primeiro som. Mais que isso, sem a
    captura ter parado, é áudio cortado."""
    faixas = json.loads(max(grav.glob("*/meta.json")).read_text())["tracks"]
    vezes = {nome: f["drift_corrections"] for nome, f in faixas.items()}
    assert max(vezes.values()) <= 3, f"o gravador mexeu no áudio: {vezes}"


def tocar(tom, segundos):
    return subprocess.Popen(["afplay", "-t", str(segundos), str(tom)])


def tela_apagada():
    """Quantas vezes a tela já apagou, pelo diário de energia do macOS."""
    return rodar("pmset", "-g", "log", exigir=False).count("Display is turned off")


def mantem_a_tela_acesa():
    return bool(re.search(r"\(PulseMeet\).*PreventUserIdleDisplaySleep", rodar("pmset", "-g", "assertions")))


def reuniao(grav, tom, fotos):
    def enquanto():
        foto(fotos, "gravando")
        assert mantem_a_tela_acesa(), "gravando, a tela pode apagar"
        tocador = tocar(tom, SEGUNDOS)
        time.sleep(SEGUNDOS / 3)
        menu("Silenciar o microfone")
        time.sleep(SEGUNDOS / 3)
        foto(fotos, "mudo")
        tocador.wait(30)

    mic, vm, vs = gravar(grav, enquanto)
    assert not mantem_a_tela_acesa(), "a gravação acabou, e a tela não apaga mais"
    sem_cortes(grav)
    ha = tom_inteiro(vs, "system")
    cheio = sorted(vs[i] for i in ha)[len(ha) // 2]
    assert 0.27 < cheio < 0.33, f"o volume chegou em {cheio:.3f}, e saiu em 0.3"
    ok(f"som do Mac: {len(ha) / 20:.2f} s de tom sem corte, no volume em que saiu ({cheio:.3f})")

    hm = [i for i, x in enumerate(vm) if x > max(vm) / 2]
    assert max(vm) > 0.02, "o microfone não ouviu nada"
    atraso = (hm[0] - ha[0]) * 50
    assert abs(atraso) <= 200, f"o microfone começou {atraso} ms depois do sistema"
    fim_do_mic = (hm[-1] - ha[0]) / 20
    assert SEGUNDOS / 3 - 1 < fim_do_mic < SEGUNDOS - 1, f"o microfone parou aos {fim_do_mic} s"
    assert not any(mic[(hm[-1] + 4) * JANELA:]), "o mudo não escreveu silêncio"
    ok(f"microfone: começa a {atraso} ms do sistema, e o mudo aos {fim_do_mic:.1f} s é silêncio de verdade")


def mac_ocupado(grav, tom, fotos):
    """Outros programas tomam o processador, como fazem a chamada de vídeo e a
    legenda. O som chega atrasado ao gravador, e não pode sair cortado."""
    def enquanto():
        outros = [subprocess.Popen([sys.executable, "-c", "while True: pass"]) for _ in range(4 * os.cpu_count())]
        try:
            tocar(tom, SEGUNDOS).wait(60)
        finally:
            for p in outros:
                p.kill()

    _, vm, vs = gravar(grav, enquanto)
    sem_cortes(grav)
    tom_inteiro(vm, "mic")
    tom_inteiro(vs, "system")
    ok(f"com {4 * os.cpu_count()} programas tomando o processador, o tom saiu inteiro nas duas faixas")


def ouviram(vm, vs, mic, sistema=None):
    """Cada faixa ouviu os segundos de tom que devia."""
    for nome, v, devia in (("mic", vm, mic), ("system", vs, sistema or mic)):
        s = sum(x > 0.1 for x in v) / 20
        assert s >= devia - 0.7, f"{nome}: {s} s de tom, dos {devia} que devia ouvir"


def muda_a_saida(grav, tom, fotos):
    """A pessoa põe o fone no meio: o som passa a sair por outro aparelho."""
    outra = [l for l in rodar("SwitchAudioSource", "-a", "-t", "output").splitlines() if l != PLACA][-1]

    def enquanto():
        for saida in (PLACA, outra, PLACA):
            rodar("SwitchAudioSource", "-t", "output", "-s", saida)
            time.sleep(1)
            tocar(tom, 3).wait(30)

    _, vm, vs = gravar(grav, enquanto)
    # Só a placa virtual devolve o som no microfone.
    assert sum(x > 0.1 for x in vm) / 20 < 7, f"o som não mudou para {outra}"
    ouviram(vm, vs, mic=6, sistema=9)
    ok(f"o som passou a sair por {outra} e voltou, e a faixa do sistema não perdeu nada")


def aparelhos_somem(grav, tom, fotos):
    """O serviço de som do macOS cai, e com ele somem todos os aparelhos."""
    def enquanto():
        tocar(tom, 4).wait(30)
        rodar("sudo", "killall", "-9", "coreaudiod")
        time.sleep(10)   # 5 s até o vigia notar, e o que leva para abrir de novo
        tocar(tom, 4).wait(30)

    _, vm, vs = gravar(grav, enquanto)
    ouviram(vm, vs, 8)
    ok("todos os aparelhos de áudio sumiram e voltaram no meio, e as duas faixas seguiram ouvindo")


def captura_para(grav, tom, fotos):
    """O serviço de captura do macOS trava sem avisar, volta, e depois morre."""
    def enquanto():
        tocar(tom, 3).wait(30)
        rodar("sudo", "killall", "-STOP", "replayd")
        time.sleep(8)
        rodar("sudo", "killall", "-CONT", "replayd")
        time.sleep(3)
        tocar(tom, 3).wait(30)
        rodar("sudo", "killall", "-9", "replayd")
        time.sleep(8)
        tocar(tom, 3).wait(30)

    _, vm, vs = gravar(grav, enquanto)
    ouviram(vm, vs, 9)
    ok("a captura do macOS travou, voltou e morreu no meio, e as duas faixas seguiram ouvindo")


def tela_apaga(grav, tom, fotos):
    """A pessoa apaga a tela no meio. Sem ela o macOS não entrega o som do
    sistema; o microfone segue, e o sistema tem de voltar logo que ela acende."""
    antes = tela_apagada()

    def enquanto():
        tocador = tocar(tom, SEGUNDOS)
        time.sleep(2)
        rodar("pmset", "displaysleepnow")
        time.sleep(4)
        rodar("caffeinate", "-u", "-t", "1")
        tocador.wait(30)

    _, vm, vs = gravar(grav, enquanto)
    assert tela_apagada() > antes, "a tela não apagou"
    ouviram(vm, vs, mic=SEGUNDOS, sistema=SEGUNDOS - 4 - 2)
    ok("a tela apagou por 4 s: o microfone não perdeu nada, e o som do sistema voltou com ela")


def reuniao_longa(grav, tom, fotos, minutos=20):
    """Ninguém mexe no Mac, que apagaria a tela aos dois minutos. Um toque a cada
    30 s diz se as duas faixas seguem vivas, e juntas."""
    rodar("sudo", "pmset", "-a", "displaysleep", "2")
    vezes, antes, pesos = minutos * 2, tela_apagada(), []
    libproc = ctypes.CDLL("/usr/lib/libproc.dylib")
    nossos = {"PulseMeet", "PulseMeetNucleo", "com.apple.WebKit.WebContent"}

    def pesar():
        """Os MB de cada processo que trabalha enquanto se grava, como no Monitor de
        Atividade. O `ps` conta também a memória que o processo já devolveu e o macOS
        ainda não recolheu, e a da página cresce sem que nada esteja preso."""
        pesos.append({})
        for linha in rodar("ps", "-axwwo", "pid=,comm=").splitlines():
            pid, caminho = linha.split(None, 1)
            nome = os.path.basename(caminho)
            if nome in nossos | {"replayd"}:
                uso = (ctypes.c_uint64 * 12)()      # rusage_info_v0; uso[9] é o ri_phys_footprint
                if libproc.proc_pid_rusage(int(pid), 0, uso) == 0:
                    pesos[-1][nome, pid] = uso[9] >> 20
        # O replayd é do macOS, e pode não deixar que o leiam.
        assert nossos <= {n for n, _ in pesos[-1]}, f"sem a memória de todos: {pesos[-1]}"

    def enquanto():
        for i in range(vezes):
            tocar(tom, 1).wait(30)
            time.sleep(29)
            pesar()
            if i % (vezes // 10) == 0:
                print("     MB:", {n: mb for (n, _), mb in pesos[-1].items()}, flush=True)

    _, vm, vs = gravar(grav, enquanto)
    assert tela_apagada() == antes, "a tela apagou no meio da gravação"
    sem_cortes(grav)
    toques = [[i for i in range(10, len(v)) if v[i] > 0.1 >= max(v[i - 10:i])] for v in (vm, vs)]
    for nome, t in zip(("mic", "system"), toques):
        assert len(t) == vezes, f"{nome}: {len(t)} toques, de {vezes}, aos {[i // 20 for i in t]} s"
    pior = max(abs(m - s) for m, s in zip(*toques)) * 50
    assert pior <= 100, f"as faixas se afastaram: {[(m - s) * 50 for m, s in zip(*toques)]} ms"
    ok(f"{minutos} minutos: os {vezes} toques nas duas faixas, a {pior} ms uma da outra no pior")

    # O último quinto contra o segundo, com tudo já aberto, e pela mediana: a página
    # sobe e desce com a limpeza do JavaScript. Os 5 MB por minuto que a janela vazava
    # eram 1 GB numa reunião de três horas.
    q = vezes // 5
    cresceu = {quem: round(median(p.get(quem, 0) for p in pesos[-q:]) - median(p.get(quem, 0) for p in pesos[q:2 * q]))
               for quem in pesos[q]}
    for (nome, pid), mb in cresceu.items():
        if mb > 20:
            print(f"── {nome}\n" + rodar("sudo", "vmmap", "--summary", pid, exigir=False)[-6000:]
                  + "\n" + rodar("sudo", "heap", "-s", pid, exigir=False)[:6000])
    assert max(cresceu.values()) <= 20, f"a memória cresceu, em MB: {cresceu}"
    ok(f"a memória não cresce com o tempo: em MB, {cresceu}")


if __name__ == "__main__":
    main()
