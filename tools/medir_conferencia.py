#!/usr/bin/env python3
"""A régua da ata conferida: o que a pessoa mexeu em cada ata (12/11/2026).

O desenho é docs/superpowers/specs/2026-11-11-ata-conferida-design.md §9. Com a
proposta original guardada no ``conferencia.json``, cada ata conferida diz, sem
trabalho a mais de ninguém:

- quantos itens o modelo **propôs**;
- quantos a pessoa **aprovou sem mudança**;
- quantos **corrigiu** (o que ele leu errado);
- quantos **tirou** (o que ele inventou, ou não cabia);
- quantos **acrescentou** à mão (o que ele omitiu);
- e quanto tempo a conferência levou — a meta é cinco minutos.

É a resposta contínua a "dá para confiar?" e a "valeu pedir ao Claude?", e por
isso a tabela sai separada por quem escreveu o rascunho (``local`` ou
``claude``).

**O que ela não mede**: a ata que foi ao cliente. O gabarito continua sendo o
``ata-email.md`` — e ata escrita pelo Claude não mede ata escrita pelo Claude.

Só lê. Só a biblioteca padrão::

    uv run python tools/medir_conferencia.py [--pasta <acervo>] [--todas]

Sem ``--pasta``, a pasta padrão do app (``Documentos\\MeetingRecordings``).
Com ``--todas``, as atas em rascunho também entram, marcadas.
"""

from __future__ import annotations

import argparse
import json
import statistics
import sys
from datetime import datetime
from pathlib import Path


def pasta_padrao() -> Path:
    """A mesma do ``PastaDasGravacoes.Padrao``; no WSL, a dos Documentos do Windows."""
    aqui = Path.home() / "Documents" / "MeetingRecordings"
    if aqui.is_dir():
        return aqui
    usuarios = Path("/mnt/c/Users")
    if usuarios.is_dir():
        for u in sorted(usuarios.iterdir()):
            candidata = u / "Documents" / "MeetingRecordings"
            if candidata.is_dir():
                return candidata
    return aqui


def minutos(comecou: str | None, concluida: str | None) -> float | None:
    if not comecou or not concluida:
        return None
    try:
        return (datetime.fromisoformat(concluida) - datetime.fromisoformat(comecou)).total_seconds() / 60
    except ValueError:
        return None


def medir(c: dict) -> dict:
    """As contas de uma ata, pelos nomes de Nucleo/Atas/Conferencia.cs."""
    itens = [i for i in c.get("itens") or [] if isinstance(i, dict)]
    proposta = [i for i in c.get("proposta") or [] if isinstance(i, dict)]
    # O que já nasceu retirado (a escrita local engoliu) não foi a pessoa que tirou.
    nasceu_fora = {i.get("id") for i in proposta if i.get("revisao") == "retirado"}

    def do_modelo(i: dict) -> bool:
        return i.get("origem", "modelo") == "modelo"

    return {
        "propostos": len(proposta),
        "aprovados": sum(1 for i in itens if do_modelo(i) and i.get("revisao") == "aprovado"),
        "corrigidos": sum(1 for i in itens if do_modelo(i) and i.get("revisao") == "corrigido"),
        "tirados": sum(1 for i in itens
                       if do_modelo(i) and i.get("revisao") == "retirado" and i.get("id") not in nasceu_fora),
        "acrescentados": sum(1 for i in itens if i.get("origem") == "manual"),
        "min": minutos(c.get("comecou_em"), c.get("concluida_em")),
    }


def num(x: float | None) -> str:
    return "—" if x is None else f"{x:.1f}".replace(".", ",")


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--pasta", type=Path, default=None, help="o acervo (padrão: o do app)")
    ap.add_argument("--todas", action="store_true", help="inclui as atas ainda em rascunho")
    args = ap.parse_args()

    acervo: Path = args.pasta or pasta_padrao()
    if not acervo.is_dir():
        print(f"não achei o acervo em {acervo}", file=sys.stderr)
        return 2

    linhas: list[tuple[str, str, bool, dict]] = []
    for arquivo in sorted(acervo.glob("*/conferencia.json")):
        reuniao = arquivo.parent.name
        try:
            c = json.loads(arquivo.read_text(encoding="utf-8"))
            if not isinstance(c, dict) or c.get("versao", 1) > 1:
                raise ValueError("formato desconhecido")
        except (OSError, ValueError):
            print(f"{reuniao}: registro ilegível", file=sys.stderr)
            continue
        conferida = c.get("estado") == "conferida"
        if not conferida and not args.todas:
            continue
        linhas.append((reuniao, c.get("escrita_por") or "?", conferida, medir(c)))

    if not linhas:
        print("Nenhuma ata conferida ainda." + ("" if args.todas else " (--todas mostra os rascunhos)"))
        return 0

    print("reunião · quem · propostos · aprovados · corrigidos · tirados · acrescentados · min")
    for reuniao, quem, conferida, m in linhas:
        marca = "" if conferida else "  (rascunho)"
        print(f"{reuniao} · {quem} · {m['propostos']} · {m['aprovados']} · {m['corrigidos']} · "
              f"{m['tirados']} · {m['acrescentados']} · {num(m['min'])}{marca}")

    for quem in sorted({q for _, q, _, _ in linhas}):
        doQuem = [m for _, q, conf, m in linhas if q == quem and conf]
        if not doQuem:
            continue
        soma = {k: sum(m[k] for m in doQuem) for k in
                ("propostos", "aprovados", "corrigidos", "tirados", "acrescentados")}
        tempos = [m["min"] for m in doQuem if m["min"] is not None]
        fracao = f"{100 * soma['aprovados'] / soma['propostos']:.0f}%" if soma["propostos"] else "—"
        print()
        print(f"{quem}: {len(doQuem)} ata(s) conferida(s)")
        print(f"  {soma['aprovados']} de {soma['propostos']} aprovados sem mudança ({fracao})")
        print(f"  {soma['corrigidos']} corrigidos · {soma['tirados']} tirados · "
              f"{soma['acrescentados']} acrescentados à mão")
        print(f"  mediana da conferência: {num(statistics.median(tempos)) if tempos else '—'} min")
    return 0


if __name__ == "__main__":
    sys.exit(main())
