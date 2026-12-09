#!/usr/bin/env python3
"""Prova a lista de Projetos agrupada por urgência, num Chromium de verdade.

**Por que existe.** O agrupamento mora em projeto-regras.js e o node o prova, mas
só o navegador diz se a tabela cabe em 945x610, se a linha abre o projeto certo
e se a agenda lenta deixa a tela em branco. E "sem agenda" é o caso em que um
grupo inteiro (Sem reunião marcada) tem de sumir, em vez de afirmar o que não se sabe.

Monta o app com uma ponte falsa, no molde de tools/provar_reunioes.py (a mesma
`window.__pedidos`), e responde `gravacoes` e `painel-de-projetos`. As datas
nascem de "agora": "amanhã, 10:00" não pode quebrar no dia seguinte.

Uso::

    uv run --with playwright python tools/provar_projetos.py [--fotos PASTA]
"""

from __future__ import annotations

import argparse
import http.server
import os
import socketserver
import sys
import threading
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
WEB = RAIZ / "app-net" / "App" / "web"
DS = RAIZ / "assets" / "ds"

PONTE_FALSA = r"""
(() => {
  const agora = new Date();
  const p = (n) => String(n).padStart(2, "0");
  const nome = (dias, h, m) => {
    const d = new Date(agora.getFullYear(), agora.getMonth(), agora.getDate() - dias);
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}_${p(h)}-${p(m)}-00`;
  };
  // Daqui a `dias` dias às `h`:00, em ISO — como a agenda devolve.
  const em = (dias, h) => new Date(agora.getFullYear(), agora.getMonth(), agora.getDate() + dias, h, 0, 0).toISOString();
  const G = (n, extra) => Object.assign({
    nome: n, caminho: "C:\\Rec\\" + n, duracao_s: 1800, titulo: null, convidados: 0,
    transcrita: true, cliente: null, projeto: null, com_notas: false, avisos: [],
    tem_ata: true, ata_velha: false, ata_estado: "conferida", pendencias: 0,
  }, extra);
  const gravacoes = [
    G(nome(6, 10, 0), { cliente: "Ponte Logística", projeto: "Roteirização", ata_estado: "rascunho" }),
    G(nome(2, 10, 0), { cliente: "Atlas Seguros", projeto: "Portal do Corretor", transcrita: false, tem_ata: false, ata_estado: null }),
    G(nome(5, 10, 0), { cliente: "Grupo Vértice", projeto: "Data Lake" }),
    G(nome(9, 10, 0), { cliente: "Beegol", projeto: "Gestão", ata_velha: true }),
    G(nome(12, 10, 0), { cliente: "Algar", projeto: "Agentes" }),
  ];
  const P = (cliente, projeto, extra) => Object.assign({
    cliente, projeto, abertas_cliente: 0, abertas_nossas: 0, vencidas: 0, proxima: null }, extra);
  const painel = { agenda: "ok", projetos: [
    P("Ponte Logística", "Roteirização", { abertas_cliente: 2, abertas_nossas: 1, vencidas: 1, proxima: em(1, 10) }),
    P("Atlas Seguros", "Portal do Corretor", { proxima: new Date(agora.getTime() + 3 * 3600 * 1000).toISOString() }),
    P("Grupo Vértice", "Data Lake", { abertas_cliente: 1, proxima: em(3, 16) }),
    P("Beegol", "Gestão", { proxima: em(4, 9) }),
    P("Algar", "Agentes"),
    P("Nova", "Sem Reunião"),
  ] };
  window.__painel = painel;
  window.chrome = { webview: {
    _ouvintes: [],
    addEventListener(_, f) { this._ouvintes.push(f); },
    postMessage(cru) {
      const q = JSON.parse(cru);
      window.__pedidos.push(q);
      let r = {};
      switch (q.op) {
        case "gravacoes": r = { gravacoes }; break;
        case "painel-de-projetos": r = window.__painel; break;
        case "projeto": r = { painel: { itens: [], series: [], perdidas: [], nao_conferidas: [], vai_ate: null },
                              estado_proposto: null }; break;
        case "config": r = { config: {} }; break;
        case "atualizacao": r = { atualizacao: { nova: null, versao_instalada: "0.7.1" } }; break;
        case "prefs": r = { prefs: null }; break;
        case "clientes": r = { clientes: {} }; break;
      }
      r = Object.assign({ id: q.id }, r);
      const atraso = (window.__atrasoPorOp && window.__atrasoPorOp[q.op]) || 0;
      setTimeout(() => { for (const f of this._ouvintes) f({ data: JSON.stringify(r) }); }, atraso);
    },
  } };
  window.__pedidos = [];
})();
"""


class Servidor(http.server.SimpleHTTPRequestHandler):
    """Mapeia /ds/ para o design system, como o app faz por recurso embutido."""

    def log_message(self, *args):
        pass

    def translate_path(self, path):
        path = path.split("?")[0]
        if path.startswith("/ds/"):
            return str(DS / path[4:])
        return str(WEB / path.lstrip("/"))


falhas: list[str] = []


def conferir(condicao: bool, o_que: str) -> None:
    print(("  ok     " if condicao else "  FALHA  ") + o_que)
    if not condicao:
        falhas.append(o_que)


def abrir(navegador, porta: int, largura: int = 945, altura: int = 610, tema: str | None = None,
          antes: str | None = None):
    pagina = navegador.new_page(viewport={"width": largura, "height": altura})
    erros: list[str] = []
    pagina.on("pageerror", lambda e: erros.append(str(e)))
    pagina.add_init_script(PONTE_FALSA)
    if antes:
        pagina.add_init_script(antes)
    if tema:
        pagina.add_init_script(
            "document.addEventListener('DOMContentLoaded', () => "
            f"document.documentElement.dataset.tema = '{tema}')")
    pagina.goto(f"http://127.0.0.1:{porta}/index.html#projetos", wait_until="load")
    pagina.wait_for_selector(".projetos__linha", timeout=5000)
    return pagina, erros


def grupos(pagina) -> list[str]:
    return pagina.eval_on_selector_all(".projetos__grupo td", "els => els.map((e) => e.textContent)")


def linha(pagina, projeto: str) -> list[str]:
    """As cinco células da linha do projeto, em texto."""
    return pagina.evaluate("""(p) => {
      const l = [...document.querySelectorAll('.projetos__linha')]
        .find((r) => r.querySelector('.projetos__abrir').textContent === p);
      return l ? [...l.children].map((c) => c.textContent) : [];
    }""", projeto)


# ─────────────────────────────────────────────────────────────── as provas

def prova_grupos_e_linhas(pagina) -> None:
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
    conferir(pagina.inner_text("#subtitulo") == "4 com reunião · 2 precisam de você",
             f"o cabeçalho conta quem tem reunião e quem precisa de você ({pagina.inner_text('#subtitulo')!r})")
    conferir(grupos(pagina) == ["Precisa de você · 2", "Em dia · 2", "Sem reunião marcada · 2"],
             f"os grupos vêm na ordem, com a contagem ({grupos(pagina)})")
    ponte = linha(pagina, "Roteirização")
    conferir(ponte[0] == "RoteirizaçãoPonte Logística", f"a linha traz projeto e cliente ({ponte[0]!r})")
    conferir(ponte[1] == "amanhã, 10:00", f"a próxima reunião ({ponte[1]!r})")
    conferir(ponte[2] == "2 · 1", f"as abertas, cliente · nós ({ponte[2]!r})")
    conferir(ponte[3] == "1 vencidaata a conferir", f"o que pede atenção ({ponte[3]!r})")
    conferir(len(ponte[4]) == 5 and ponte[4][2] == "/", f"a última reunião ({ponte[4]!r})")
    atlas = linha(pagina, "Portal do Corretor")
    conferir(atlas[3] == "não transcrita" and atlas[1].startswith("hoje, "),
             f"em menos de 24 h puxa, e a não transcrita só avisa ({atlas[1]!r}, {atlas[3]!r})")
    vazia = linha(pagina, "Sem Reunião")
    conferir(vazia[1] == "—" and vazia[2] == "—" and vazia[4] == "—",
             f"o projeto sem reunião nenhuma tem '—' nas colunas ({vazia})")
    conferir(linha(pagina, "Gestão")[3] == "ata desatualizada", "a ata desatualizada aparece na atenção")
    rodape = pagina.inner_text(".projetos__dica:last-child")
    conferir("página dele" in rodape, f"a dica do pé manda os parâmetros para a página do projeto ({rodape!r})")


def prova_cabe_em_945(pagina) -> None:
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
    larg = pagina.evaluate("""() => {
      const c = document.querySelector('.conteudo');
      return [c.scrollWidth <= c.clientWidth, document.documentElement.scrollWidth <= innerWidth,
              document.querySelector('.projetos__tabela').getBoundingClientRect().right <= innerWidth];
    }""")
    conferir(all(larg), f"a tabela cabe em 945, sem rolagem lateral ({larg})")
    primeiro = pagina.evaluate("() => document.querySelector('.projetos__linha').getBoundingClientRect().bottom")
    conferir(primeiro <= 610, f"a primeira linha está à vista, sem rolar ({primeiro:.0f} px)")


def prova_clicar_abre_o_projeto(pagina) -> None:
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
    pagina.evaluate("() => { window.__pedidos.length = 0; }")
    pagina.click("text=Data Lake")
    pagina.wait_for_selector(".projeto", timeout=5000)
    pedidos = pagina.evaluate("() => window.__pedidos.filter((q) => q.op === 'projeto')")
    conferir(any(q.get("cliente") == "Grupo Vértice" and q.get("projeto") == "Data Lake" for q in pedidos),
             f"clicar na linha pede o projeto dela ({pedidos[:1]})")
    conferir(pagina.inner_text("#voltar") == "← Projetos", "a página que abre tem o ← Projetos na barra")


def prova_teclado_abre_o_projeto(pagina) -> None:
    pagina.focus(".projetos__linha .projetos__abrir")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".projeto", timeout=5000)
    conferir(True, "o nome da linha é um botão: Enter abre o projeto")


def prova_sem_agenda(pagina) -> None:
    pagina.wait_for_selector(".projetos__dica", timeout=5000)
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('projetos')")
    conferir(pagina.inner_text("#subtitulo") == "6 projetos · 1 precisa de você",
             f"sem agenda o cabeçalho conta projetos ({pagina.inner_text('#subtitulo')!r})")
    conferir(not any("Sem reunião" in g for g in grupos(pagina)),
             f"sem agenda não há grupo 'Sem reunião marcada' ({grupos(pagina)})")
    proximas = pagina.eval_on_selector_all(".projetos__linha td:nth-child(2)", "els => els.map((e) => e.textContent)")
    conferir(all(p == "—" for p in proximas), f"a próxima reunião é '—' em todas ({proximas})")
    conferir(linha(pagina, "Portal do Corretor")[3] == "não transcrita",
             "a reunião em menos de 24 h não conta como urgência sem agenda")
    nota = pagina.inner_text(".projetos")
    conferir("agenda não está conectada" in nota, "uma nota discreta diz que a agenda não está conectada")


# Mesma lista de projetos, com a agenda desconectada: o init script roda depois
# da ponte falsa e só troca o `agenda`.
prova_sem_agenda.antes = "window.__painel.agenda = 'desconectada';"


def prova_agenda_lenta(pagina) -> None:
    # Com a agenda levando 1,5 s, a lista já está na tela, sem esperar.
    conferir(pagina.locator(".projetos__linha").count() > 0, "a lista aparece antes de a agenda responder")
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')",
                             timeout=4000)
    conferir(grupos(pagina)[-1].startswith("Sem reunião marcada"), "e se completa quando a agenda responde")


prova_agenda_lenta.antes = "window.__atrasoPorOp = { 'painel-de-projetos': 1500 };"


def prova_agenda_falhou(pagina) -> None:
    pagina.wait_for_selector("text=não respondeu", timeout=4000)
    conferir(not any("Sem reunião" in g for g in grupos(pagina)), "agenda que falhou também não afirma 'sem reunião'")


prova_agenda_falhou.antes = "window.__painel.agenda = 'falhou';"

PROVAS = [prova_grupos_e_linhas, prova_cabe_em_945, prova_clicar_abre_o_projeto, prova_teclado_abre_o_projeto,
          prova_sem_agenda, prova_agenda_lenta, prova_agenda_falhou]


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--fotos", type=Path, help="pasta onde deixar as fotos das telas")
    args = ap.parse_args()
    try:
        from playwright.sync_api import sync_playwright
    except ImportError:
        print("falta o playwright: uv run --with playwright python tools/provar_projetos.py", file=sys.stderr)
        return 2

    socketserver.TCPServer.allow_reuse_address = True
    with socketserver.TCPServer(("127.0.0.1", 0), Servidor) as srv:
        porta = srv.server_address[1]
        threading.Thread(target=srv.serve_forever, daemon=True).start()
        with sync_playwright() as pw:
            navegador = pw.chromium.launch(executable_path=os.environ.get("PROVA_CHROMIUM") or None)
            for prova in PROVAS:
                print(f"── {prova.__name__}")
                pagina, erros = abrir(navegador, porta, antes=getattr(prova, "antes", None))
                try:
                    prova(pagina)
                except Exception as e:  # noqa: BLE001 — qualquer estouro é falha da prova
                    conferir(False, f"{prova.__name__} estourou: {str(e).splitlines()[0]}")
                conferir(not erros, f"sem erro de JavaScript {erros[:2] if erros else ''}")
                pagina.close()

            if args.fotos:
                args.fotos.mkdir(parents=True, exist_ok=True)
                for tema in ["claro", "escuro"]:
                    for largura, altura in [(945, 610), (1280, 800)]:
                        pagina, _ = abrir(navegador, porta, largura, altura, tema)
                        pagina.wait_for_function(
                            "() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
                        pagina.screenshot(path=str(args.fotos / f"projetos-{tema}-{largura}.png"))
                        pagina.close()
                pagina, _ = abrir(navegador, porta, 945, 610, "claro",
                                  antes="window.__painel.agenda = 'desconectada';")
                pagina.wait_for_selector("text=não está conectada", timeout=4000)
                pagina.screenshot(path=str(args.fotos / "projetos-sem-agenda-claro-945.png"))
                pagina.close()
            navegador.close()
        srv.shutdown()

    if falhas:
        print(f"\n{len(falhas)} falha(s).", file=sys.stderr)
        return 1
    print("\ntudo certo.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
