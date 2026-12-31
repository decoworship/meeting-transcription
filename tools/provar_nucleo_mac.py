"""Prova o núcleo do Mac sem um Mac: faz o papel da casca em Swift.

Sobe o ``PulseMeetNucleo`` (net8.0 puro, roda no Linux) num HOME temporário,
fala os quadros de ``AppMac/Hospedeiro.cs`` e confere o que a casca vai
precisar: a página inteira, a ponte, uma gravação de alguns segundos com as
duas faixas alinhadas, a faixa que cai no meio, e o fim abrupto do canal.

    dotnet build app-net/AppMac/MeetingApp.Mac.csproj
    python3 tools/provar_nucleo_mac.py
"""
import json
import math
import os
import pathlib
import queue
import re
import struct
import subprocess
import tempfile
import threading
import time
import wave
from array import array

RAIZ = pathlib.Path(__file__).resolve().parent.parent
DLL = RAIZ / "app-net/AppMac/bin/Debug/net8.0/PulseMeetNucleo.dll"
# NUCLEO aponta para um binário publicado, que é como o trimming se prova.
NUCLEO = os.environ.get("NUCLEO")
DOTNET = os.environ.get("DOTNET", str(pathlib.Path.home() / ".dotnet/dotnet"))
COMANDO = [NUCLEO] if NUCLEO else [DOTNET, str(DLL)]
TAXA = 48000


class Casca:
    def __init__(self, casa, *args, **ambiente):
        amb = dict(os.environ, HOME=str(casa), DOTNET_CLI_HOME=str(casa), **ambiente)
        self.p = subprocess.Popen([*COMANDO, *args], stdin=subprocess.PIPE,
                                  stdout=subprocess.PIPE, stderr=subprocess.PIPE, env=amb)
        self.filas = {t: queue.Queue() for t in "PCR"}
        self.avisos = []
        self.trava = threading.Lock()
        threading.Thread(target=self._ler, daemon=True).start()
        self.id = 0

    def _ler(self):
        s = self.p.stdout
        while len(c := s.read(5)) == 5:
            t, n = chr(c[0]), struct.unpack("<I", c[1:])[0]
            q = s.read(n)
            if t == "C" and (c := json.loads(q))["cmd"] == "notificar":
                self.avisos.append(c["texto"])
            self.filas[t].put(q)

    def enviar(self, tipo, corpo):
        with self.trava:
            self.p.stdin.write(tipo.encode() + struct.pack("<I", len(corpo)) + corpo)
            self.p.stdin.flush()

    def comando(self, cmd, **c):
        self.enviar("C", json.dumps({"cmd": cmd, **c}).encode())

    def esperar_comando(self, cmd, s=10):
        fim = time.monotonic() + s
        while time.monotonic() < fim:
            try:
                c = json.loads(self.filas["C"].get(timeout=0.5))
            except queue.Empty:
                continue
            if c["cmd"] == cmd:
                return c
        raise AssertionError(f"o núcleo não mandou {cmd!r}")

    def pedir(self, op, prazo=15, **c):
        self.id += 1
        self.enviar("P", json.dumps({"id": self.id, "op": op, **c}).encode())
        fim = time.monotonic() + prazo
        while (falta := fim - time.monotonic()) > 0:
            r = json.loads(self.filas["P"].get(timeout=falta))
            if r["id"] == self.id and r.get("tipo") != "progresso":
                return r
        raise AssertionError(f"sem resposta a {op}")

    def recurso(self, caminho):
        self.id += 1
        self.comando("recurso", id=self.id, caminho=caminho)
        q = self.filas["R"].get(timeout=10)
        i, status, n = struct.unpack("<IHH", q[:8])
        assert i == self.id
        return status, q[8:8 + n].decode(), q[8 + n:]


def tom(hz, inicio, n):
    return array("f", (0.2 * math.sin(2 * math.pi * hz * (inicio + i) / TAXA) for i in range(n))).tobytes()


def ler(p):
    with wave.open(str(p)) as w:
        assert (w.getframerate(), w.getnchannels(), w.getsampwidth()) == (16000, 1, 2)
        return array("h", w.readframes(w.getnframes()))


def rms(a):
    return math.sqrt(sum(x * x for x in a) / max(1, len(a))) / 32768


def ok(texto):
    print("  ok ·", texto, flush=True)


def main():
    with tempfile.TemporaryDirectory() as tmp:
        casa = pathlib.Path(tmp)
        grav = casa / "gravacoes"
        c = Casca(casa, "--gravacoes", str(grav))
        pronto = c.esperar_comando("pronto")
        assert pronto["gravacoes"] == str(grav) and grav.is_dir()
        ok(f"subiu, versão {pronto['versao']}")

        # A página: tudo o que o index e os módulos citam tem de existir.
        fila, vistos = ["index.html"], set()
        while fila:
            nome = fila.pop()
            if nome in vistos:
                continue
            vistos.add(nome)
            status, tipo, corpo = c.recurso("/" + nome)
            assert status == 200, f"{nome}: {status}"
            if nome.endswith((".html", ".js", ".css")):
                t = re.sub(r"/\*.*?\*/", "", corpo.decode(), flags=re.S)
                pasta_url = os.path.dirname(nome)
                achados = re.findall(r'(?:src|href)="/([\w./-]+)"', t) if nome.endswith(".html") else []
                if nome.endswith(".js"):
                    achados += re.findall(r'from "\.?/([\w.-]+)"', t)
                if nome.endswith(".css"):
                    for u in re.findall(r"""(?:url\(\s*|@import\s+)['"]?([^'")\s]+\.(?:css|ttf))""", t):
                        achados.append(u.lstrip("/") if u.startswith("/") else os.path.normpath(os.path.join(pasta_url, u)))
                fila += achados
        assert c.recurso("/nao-existe.js")[0] == 404
        assert len(vistos) > 25, vistos
        ok(f"página completa: {len(vistos)} recursos")

        c.comando("dispositivos", entradas=[{"id": "m1", "nome": "Microfone do MacBook", "padrao": True}])
        time.sleep(0.3)
        d = c.pedir("dispositivos")["dispositivos"]
        assert d["entradas"][0]["nome"] == "Microfone do MacBook" and not d.get("telas"), d
        assert c.pedir("gravador")["gravador"]["gravando"] is False
        ok("ponte responde")

        # Uma gravação de 6 s; o sistema emudece aos 3 e a captura dele cai aos 4.
        # A casca segue tentando, e cada tentativa diz de novo que falhou.
        r = c.pedir("gravar")
        assert r["gravador"]["gravando"], r
        c.esperar_comando("capturar")
        t0, n = time.monotonic(), 0
        bloco = TAXA // 50
        quedas = 0
        while (t := time.monotonic() - t0) < 6:
            while n * bloco / TAXA < t:
                c.enviar("A", b"\0" + tom(440, n * bloco, bloco))
                if n * bloco / TAXA < 3:
                    c.enviar("A", b"\1" + tom(880, n * bloco, bloco))
                n += 1
            if t > 4 + quedas * 0.5:
                quedas += 1
                c.comando("captura-falhou", faixa="system", motivo="teste")
            time.sleep(0.005)
        c.pedir("parar-gravacao")
        c.esperar_comando("parar-captura")
        pasta = next(grav.iterdir())
        mic, sis = ler(pasta / "mic.wav"), ler(pasta / "system.wav")
        print(f"     mic {len(mic)/16000:.2f}s  system {len(sis)/16000:.2f}s")
        assert abs(len(mic) / 16000 - 6) < 0.4 and abs(len(sis) - len(mic)) / 16000 < 1.6
        assert 0.12 < rms(mic[16000:80000]) < 0.16, rms(mic[16000:80000])
        assert rms(sis[16000:40000]) > 0.12 and rms(sis[-16000:]) < 0.001
        meta = json.loads((pasta / "meta.json").read_text())
        avisos = [a for a in c.avisos if a.startswith("Sem ")]
        assert quedas > 2 and avisos == ["Sem áudio do sistema: teste"], (quedas, c.avisos)
        assert (casa / ".meeting-transcription/registro.log").read_text().count("captura de system falhou") == 1
        ok("gravou duas faixas alinhadas; a que caiu virou silêncio, com um aviso só; meta.json escrito")
        assert "Microfone do MacBook" in json.dumps(meta, ensure_ascii=False)

        # Casca morta no meio da gravação: o núcleo fecha os arquivos e sai.
        time.sleep(1.1)
        c.pedir("gravar")
        for i in range(50):
            c.enviar("A", b"\0" + tom(440, i * bloco, bloco))
            time.sleep(0.02)
        c.p.stdin.close()
        assert c.p.wait(15) == 0
        ultima = sorted(grav.iterdir())[-1]
        assert (ultima / "meta.json").exists() and len(ler(ultima / "mic.wav")) > 8000
        ok("canal fechado no meio: gravação salva e processo encerrado")

        # O servidor do Claude, no mesmo executável.
        amb = dict(os.environ, HOME=str(casa))
        m = subprocess.run([*COMANDO, "--mcp", "--gravacoes", str(grav)], env=amb, text=True, timeout=30,
                           capture_output=True, input=json.dumps({
                               "jsonrpc": "2.0", "id": 1, "method": "initialize",
                               "params": {"protocolVersion": "2025-06-18", "capabilities": {},
                                          "clientInfo": {"name": "t", "version": "1"}}}) + "\n")
        assert json.loads(m.stdout.splitlines()[0])["result"]["serverInfo"], m
        ok("--mcp responde")
    print("tudo certo")


if __name__ == "__main__":
    main()
