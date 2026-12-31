"""Motor da legenda falso: o protocolo do ``motores/legenda/motor.py``, sem modelo.

Firma "Bom dia" assim que ouve alguma coisa e segura " a todos" até o encerrar,
como o modelo faz com o último segundo de fala. O horário é o áudio que chegou:
é ele que diz ao teste até onde a gravação foi lida.
"""
import base64
import json
import sys


def enviar(**campos):
    print(json.dumps(campos), flush=True)


amostras = 0
enviar(tipo="pronto", versao="1")
for linha in sys.stdin:
    req = json.loads(linha)
    fim = req["op"] == "encerrar"
    if req["op"] == "audio":
        amostras += len(base64.b64decode(req["pcm"])) // 2
    if amostras:
        enviar(id=req["id"], tipo="progresso", firme="Bom dia a todos" if fim else "Bom dia",
               ate_ms=amostras // 16)
    if fim:
        enviar(id=req["id"], tipo="resultado", texto="Bom dia a todos", duracao=amostras / 16000)
