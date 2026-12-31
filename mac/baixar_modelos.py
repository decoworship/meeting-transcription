"""Baixa só os modelos de dentro do pacote de motores publicado nos releases.

    uv run --no-project --with py7zr==1.1.0 python mac/baixar_modelos.py <destino>

O pacote é o do instalador do Windows: 1,77 GB, quase tudo CUDA. O release do
GitHub atende pedidos de um pedaço do arquivo, e o .7z comprime cada arquivo em
separado; então se lê o índice e só os modelos (~250 MB). O py7zr confere o CRC
de cada um.
"""
import io
import pathlib
import shutil
import sys
import tempfile
import time
import urllib.request

import py7zr

URL = ("https://github.com/decoworship/meeting-transcription/releases/download/"
       "motores-d35c295a1994/PulseMeet-motores-d35c295a1994.7z")
PASTAS = ("diarizacao/modelos/", "ocr/modelos/")


class Remoto(io.RawIOBase):
    """Um arquivo do servidor que se lê com seek, um pedaço por vez."""

    def __init__(self, url):
        self.url, self.pos, self.lidos = url, 0, 0
        with self._pedir("bytes=0-0") as r:
            assert r.status == 206, "o servidor não atende pedidos parciais"
            self.tamanho = int(r.headers["Content-Range"].split("/")[1])

    def _pedir(self, faixa):
        return urllib.request.urlopen(
            urllib.request.Request(self.url, headers={"Range": faixa}), timeout=60)

    def readable(self):
        return True

    def seekable(self):
        return True

    def tell(self):
        return self.pos

    def seek(self, n, de=io.SEEK_SET):
        self.pos = {io.SEEK_SET: 0, io.SEEK_CUR: self.pos, io.SEEK_END: self.tamanho}[de] + n
        return self.pos

    def readinto(self, destino):
        fim = min(self.pos + len(destino), self.tamanho) - 1
        if fim < self.pos:
            return 0
        for tentativa in range(5):
            try:
                with self._pedir(f"bytes={self.pos}-{fim}") as r:
                    dados = r.read()
                break
            except OSError:
                if tentativa == 4:
                    raise
                time.sleep(2 ** tentativa)
        destino[:len(dados)] = dados
        self.pos += len(dados)
        self.lidos += len(dados)
        print(f"\r    {self.lidos / 1e6:.0f} MB", end="", file=sys.stderr, flush=True)
        return len(dados)


def main():
    destino = pathlib.Path(sys.argv[1])
    feito = destino / ".completo"
    if feito.exists() and feito.read_text() == URL:
        print("    modelos já baixados")
        return
    remoto = Remoto(URL)
    with py7zr.SevenZipFile(io.BufferedReader(remoto, 8 << 20)) as z:
        # Os .bin são os pesos do torch, que o app não usa mais.
        quais = [n for n in z.getnames() if n.startswith(PASTAS) and not n.endswith(".bin")]
        destino.mkdir(parents=True, exist_ok=True)
        with tempfile.TemporaryDirectory(dir=destino) as t:
            z.extract(path=t, targets=quais)
            for p in PASTAS:
                shutil.rmtree(destino / p, ignore_errors=True)
                shutil.copytree(pathlib.Path(t) / p, destino / p)
    feito.write_text(URL)
    print(file=sys.stderr)


main()
