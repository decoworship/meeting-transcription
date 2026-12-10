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
    G(nome(5, 10, 0), { titulo: "Desenho do lake", cliente: "Grupo Vértice", projeto: "Data Lake" }),
    G(nome(2, 14, 0), { titulo: "Revisão do modelo", cliente: "Grupo Vértice", projeto: "Data Lake" }),
    G(nome(9, 9, 0), { titulo: "Kickoff", cliente: "Grupo Vértice", projeto: "Data Lake" }),
    G(nome(9, 10, 0), { cliente: "Beegol", projeto: "Gestão", ata_velha: true }),
    G(nome(12, 10, 0), { cliente: "Algar", projeto: "Agentes" }),
  ];
  const item = (id, tipo, texto, avisos, extra) => Object.assign({
    id, tipo, tema: "Geral", texto, lado: "", responsavel: "", prazo: "", revisao: "a_conferir",
    avisos: [], falas: [] }, extra);
  const CONFERENCIA = { estado: "rascunho", escrita_por: "modelo", abertura: "", itens: [
    item("p1", "pendente", "Revisar o teto de gastos.", [], { lado: "nosso", responsavel: "André" }),
    item("p2", "pendente", "Marcar a validação.", [], { lado: "cliente" }),
  ] };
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
  // O cadastro, para Ajustes › Clientes: os mesmos projetos do painel.
  const clientes = {};
  for (const x of painel.projetos) (clientes[x.cliente] ??= []).push(x.projeto);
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
        // Só a Roteirização tem ata por conferir: é onde "Conferir agora" se prova.
        case "projeto": r = { painel: { itens: [], series: [], perdidas: [], vai_ate: null,
                                        nao_conferidas: q.projeto === "Roteirização"
                                          ? [{ reuniao: nome(6, 10, 0), quando: new Date().toISOString().slice(0, 10), titulo: null }]
                                          : [] },
                              estado_proposto: null }; break;
        case "catalogo": r = { catalogo: [{ pacote: { id: "large-v3", nome: "Large v3", familia: "asr" } }],
                               diarizadores: ["nemotron-3"] }; break;
        case "modelos-de-ata": r = { tipos: [{ id: "geral", nome: "Reunião geral" }, { id: "formalizacao", nome: "Formalização" }] }; break;
        case "briefing": r = { briefing: { avisos: [], tem_o_que_dizer: false, secoes: [] } }; break;
        case "transcricao": r = { transcricao: JSON.stringify({ language: "pt", segments: [
                                  { start: 0, end: 4, text: " Bom dia.", speaker: "André" }] }) }; break;
        case "ata": r = { ata: "# Ata\n", ata_velha: false, conferencia: CONFERENCIA }; break;
        case "conferencia": r = { ata: "# Ata\n", ata_velha: false, conferencia: CONFERENCIA }; break;
        case "config": r = { config: {} }; break;
        case "atualizacao": r = { atualizacao: { nova: null, versao_instalada: "0.7.1" } }; break;
        case "prefs": r = { prefs: null }; break;
        case "clientes": r = { clientes }; break;
        case "vozes": r = { vozes: [], parecidos: [] }; break;
        case "gravador": r = { gravador: {} }; break;
        case "dispositivos": r = { dispositivos: null }; break;
        // Como o núcleo (RenomeacaoDeProjetos, UI-10): o cadastro muda de nome
        // e as reuniões vão junto — as gravações e o painel passam a conhecer só
        // o nome novo, e a resposta diz quantas foram.
        case "renomear-projeto": {
          const l = clientes[q.cliente];
          l[l.indexOf(q.projeto)] = q.nome;
          let n = 0;
          for (const g of gravacoes)
            if (g.cliente === q.cliente && g.projeto === q.projeto) { g.projeto = q.nome; n++; }
          for (const x of painel.projetos)
            if (x.cliente === q.cliente && x.projeto === q.projeto) x.projeto = q.nome;
          r = { clientes };
          if (n) r.texto = n === 1 ? "1 reunião foi junto para o nome novo." : `${n} reuniões foram junto para o nome novo.`;
          break;
        }
      }
      r = Object.assign({ id: q.id }, r);
      const atraso = (window.__atrasoPorOp && window.__atrasoPorOp[q.op]) || 0;
      setTimeout(() => { for (const f of this._ouvintes) f({ data: JSON.stringify(r) }); }, atraso);
    },
  } };
  window.__pedidos = [];
  window.__gravacoes = gravacoes;
  // Eventos empurrados pelo núcleo (id 0), como o "janela" quando o foco volta.
  window.__emitir = (ev) => {
    for (const f of window.chrome.webview._ouvintes) f({ data: JSON.stringify(Object.assign({ id: 0 }, ev)) });
  };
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
    esperado = pagina.evaluate("""() => {
      const l = document.querySelector('.projetos__linha');
      return { projeto: l.querySelector('.projetos__abrir').firstChild.textContent.trim(),
               cliente: l.querySelector('.projetos__cliente').textContent.trim() };
    }""")
    pagina.evaluate("() => { window.__pedidos.length = 0; }")
    pagina.focus(".projetos__linha .projetos__abrir")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".projeto", timeout=5000)
    pedidos = pagina.evaluate("() => window.__pedidos.filter((q) => q.op === 'projeto')")
    conferir(any(q.get("cliente") == esperado["cliente"] and q.get("projeto") == esperado["projeto"] for q in pedidos),
             f"o nome da linha é um botão: Enter abre o projeto dela ({esperado}, pedido {pedidos[:1]})")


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


# ─────────────────────────────────────────────── a página do projeto, em três abas

ABAS_DA_BARRA = "() => [...document.querySelectorAll('.barra [role=tab]')].map((b) => [b.textContent, b.getAttribute('aria-selected')])"


def abrir_o_projeto(pagina, nome: str) -> None:
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
    pagina.click(f".projetos__abrir:text-is('{nome}')")
    pagina.wait_for_selector(".projeto", timeout=5000)


def aba_selecionada(pagina) -> str:
    return pagina.evaluate("() => document.querySelector('.barra [role=tab][aria-selected=true]')?.dataset.aba ?? null")


def prova_tres_abas_na_barra(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    abas = pagina.evaluate(ABAS_DA_BARRA)
    conferir(abas == [["Visão geral", "true"], ["Reuniões", "false"], ["Parâmetros", "false"]],
             f"o projeto abre com as três abas na barra, na Visão geral ({abas})")
    conferir(pagina.locator(".projeto [role=tab]").count() == 0, "as abas moram na barra, e não na página")
    conferir(pagina.is_visible("text=Pendentes"), "a Visão geral tem as pendentes")
    conferir(pagina.evaluate("() => document.documentElement.scrollWidth <= innerWidth"), "sem rolagem lateral em 945")
    pagina.focus(".barra [data-aba=geral]")
    pagina.keyboard.press("ArrowRight")
    conferir(aba_selecionada(pagina) == "reunioes", "a seta para a direita passa para Reuniões")
    pagina.keyboard.press("ArrowLeft")
    conferir(aba_selecionada(pagina) == "geral", "e a seta para a esquerda volta")
    pagina.click("#voltar")
    pagina.wait_for_selector(".projetos__linha", timeout=5000)
    conferir(pagina.locator(".barra [role=tab]").count() == 0, "voltar à lista esvazia as abas da barra")


def prova_reunioes_do_projeto(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click(".barra [data-aba=reunioes]")
    pagina.wait_for_selector(".projeto .reuniao-linha", timeout=5000)
    titulos = pagina.eval_on_selector_all(".projeto .reuniao-linha__titulo", "els => els.map((e) => e.textContent)")
    conferir(titulos == ["Revisão do modelo", "Desenho do lake", "Kickoff"],
             f"as reuniões do projeto, a mais recente em cima ({titulos})")
    conferir(pagina.locator(".projeto .reuniao-linha").count() == 3, "só as reuniões deste projeto")
    conferir(pagina.locator(".projeto .reuniao-linha[aria-pressed]").count() == 0,
             "e as linhas não têm aria-pressed: aqui clicar abre, e não escolhe")
    conferir(pagina.locator(".projeto .reuniao-linha .reuniao-linha__hora").count() == 3
             and pagina.locator(".projeto .reuniao-linha [data-estado]").count() == 3,
             "com o desenho da lista de Reuniões: hora, título e etiqueta de estado")
    pagina.evaluate("() => { window.__pedidos.length = 0; }")
    pagina.click(".projeto .reuniao-linha >> nth=1")
    pagina.wait_for_function("() => window.__pedidos.some((q) => q.op === 'transcricao')", timeout=5000)
    caminho = pagina.evaluate("() => window.__pedidos.find((q) => q.op === 'transcricao').gravacao")
    conferir("Desenho" not in caminho and "Rec" in caminho and "_10-00-00" in caminho,
             f"clicar numa reunião pede a transcrição dela ({caminho})")
    pagina.wait_for_selector(".reuniao-aberta", timeout=5000)
    conferir(pagina.locator(".barra [role=tab]").count() == 3
             and pagina.evaluate("() => document.querySelector('#aba-transcricao') !== null"),
             "e a barra passa a ter as abas da reunião, não as do projeto")


def prova_parametros(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click(".barra [data-aba=parametros]")
    pagina.wait_for_selector("#projeto-idioma", timeout=5000)
    conferir(aba_selecionada(pagina) == "parametros", "a aba Parâmetros fica selecionada")
    pagina.evaluate("() => { window.__pedidos.length = 0; }")
    pagina.select_option("#projeto-idioma", "en")
    pagina.wait_for_function("() => window.__pedidos.some((q) => q.op === 'salvar-projeto')", timeout=5000)
    salvo = pagina.evaluate("() => window.__pedidos.find((q) => q.op === 'salvar-projeto')")
    conferir(salvo["cliente"] == "Grupo Vértice" and salvo["projeto"] == "Data Lake" and salvo["prefs"].get("language") == "en",
             f"mudar o idioma grava o projeto com o valor novo ({salvo})")
    # Voltar de aba e entrar de novo não perde o que se escolheu: o editor é um só.
    pagina.click(".barra [data-aba=geral]")
    pagina.click(".barra [data-aba=parametros]")
    conferir(pagina.input_value("#projeto-idioma") == "en", "o editor guarda o idioma ao trocar de aba")


def prova_parametros_em_duas_colunas(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click(".barra [data-aba=parametros]")
    pagina.wait_for_selector("#projeto-painel", timeout=5000)
    ids = ["idioma", "modelo", "falantes", "tipo", "briefing", "diarizacao", "painel"]
    caixas = {i: pagina.evaluate("(i) => { const r = document.querySelector('#projeto-' + i).getBoundingClientRect();"
                                 " return [r.left, r.right, r.top]; }", i) for i in ids}
    conferir(caixas["idioma"][2] == caixas["modelo"][2] and caixas["idioma"][0] < caixas["modelo"][0],
             f"idioma e modelo lado a lado ({caixas['idioma']}, {caixas['modelo']})")
    conferir(caixas["falantes"][2] == caixas["tipo"][2] and caixas["falantes"][2] > caixas["idioma"][2],
             "falantes e tipo de ata na linha de baixo")
    conferir(abs(caixas["diarizacao"][0] - caixas["idioma"][0]) < 1 and abs(caixas["painel"][0] - caixas["modelo"][0]) < 1,
             "a diarização e o painel entram na mesma grade de duas colunas")
    cortados = pagina.evaluate("""() => [...document.querySelectorAll('.projeto__parametros .campo > span')]
      .filter((s) => s.scrollWidth > s.clientWidth).map((s) => s.textContent)""")
    conferir(not cortados, f"nenhum rótulo cortado ({cortados})")
    rotulos = pagina.eval_on_selector_all(".projeto__parametros .campo > span", "els => els.map((e) => e.textContent)")
    conferir({"Idioma", "Modelo", "Falantes", "Tipo de ata", "Briefing", "Modelo de diarização", "Painel de pendências"} <= set(rotulos),
             f"os rótulos inteiros ({rotulos})")
    largo = pagina.evaluate("""() => { const p = document.querySelector('.projeto__parametros .clientes__parametros').getBoundingClientRect();
      const v = document.querySelector('#projeto-vocabulario')?.closest('.campo, .etiquetas')?.getBoundingClientRect()
        ?? document.querySelector('.projeto__parametros .etiquetas').getBoundingClientRect();
      return v.width / p.width; }""")
    conferir(largo > 0.95, f"o vocabulário ocupa as duas colunas ({largo:.2f})")
    conferir(pagina.evaluate("() => document.documentElement.scrollWidth <= innerWidth"), "sem rolagem lateral em 945")


def prova_sem_reuniao_abre_em_parametros(pagina) -> None:
    abrir_o_projeto(pagina, "Sem Reunião")
    pagina.wait_for_selector("#projeto-idioma", timeout=5000)
    conferir(aba_selecionada(pagina) == "parametros", "o projeto sem reunião abre em Parâmetros")
    pagina.click(".barra [data-aba=reunioes]")
    conferir(pagina.is_visible("text=Nenhuma reunião foi gravada"), "e a aba Reuniões diz que não há reunião")


def prova_aba_pedida_pelo_endereco(pagina) -> None:
    pagina.evaluate("() => import('/app.js').then((m) => m.abrirProjeto('Grupo Vértice', 'Data Lake', { aba: 'parametros' }))")
    pagina.wait_for_selector("#projeto-idioma", timeout=5000)
    conferir(aba_selecionada(pagina) == "parametros", "abrirProjeto(c, p, { aba: 'parametros' }) abre nos parâmetros")


def prova_preparar_o_briefing(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click(".barra [data-aba=parametros]")
    pagina.evaluate("() => { window.__pedidos.length = 0; }")
    conferir(pagina.text_content("#acoes-da-barra [data-acao=preparar-briefing]") == "Preparar o briefing",
             "o 'Preparar o briefing' está na barra, em qualquer aba")
    pagina.click("#acoes-da-barra [data-acao=preparar-briefing]")
    pagina.wait_for_selector("text=Nada aberto neste projeto.", timeout=5000)
    pedido = pagina.evaluate("() => window.__pedidos.find((q) => q.op === 'briefing')")
    conferir(pedido and pedido["cliente"] == "Grupo Vértice" and pedido["projeto"] == "Data Lake",
             f"pede o briefing do projeto ({pedido})")
    conferir(aba_selecionada(pagina) == "geral", "e leva à Visão geral, onde o texto aparece")
    conferir(pagina.locator(".projeto >> text=Preparar o briefing").count() == 0, "a página não tem um segundo botão igual")
    conferir(pagina.evaluate("() => document.activeElement?.dataset?.acao") == "preparar-briefing",
             "e o foco continua no botão, mesmo com a barra refeita")


def prova_conferir_agora(pagina) -> None:
    abrir_o_projeto(pagina, "Roteirização")
    pagina.wait_for_selector(".projeto__conferir", timeout=5000)
    conferir("ainda não foi conferida" in pagina.inner_text(".projeto .aa-alerta"), "o aviso de ata não conferida está na Visão geral")
    pagina.click(".projeto__conferir")
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    conferir(pagina.is_visible(".conferencia-seq") and pagina.inner_text("#titulo").startswith("Conferindo a ata"),
             f"'Conferir agora' abre a reunião direto na sequência ({pagina.inner_text('#titulo')!r})")


def prova_pendentes_e_marcos_continuam(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    for t in ["Pendentes", "Decisões vigentes", "Linha do tempo"]:
        conferir(pagina.is_visible(f".projeto h2:text-is('{t}')"), f"a Visão geral continua com '{t}'")
    conferir(pagina.is_visible("text=Acrescentar item fora de reunião"), "e com o acrescentar fora de reunião")


def prova_nota_da_agenda_acima_da_tabela(pagina) -> None:
    pagina.wait_for_selector(".projetos__dica", timeout=5000)
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('projetos')")
    pos = pagina.evaluate("""() => {
      const nota = [...document.querySelectorAll('.projetos__dica')].find((p) => p.textContent.includes('agenda'));
      return [nota.getBoundingClientRect().bottom, document.querySelector('.projetos__tabela').getBoundingClientRect().top]; }""")
    conferir(pos[0] <= pos[1], f"a nota da agenda fica acima da tabela ({pos[0]:.0f} <= {pos[1]:.0f})")
    conferir(pos[0] < 610, "e à vista em 945x610")


prova_nota_da_agenda_acima_da_tabela.antes = prova_sem_agenda.antes

def prova_janela_nao_redesenha_a_pagina_velha(pagina) -> None:
    # A → ← → B em Parâmetros, e a janela volta a ter foco: B continua B, com os parâmetros.
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click("#voltar")
    pagina.wait_for_selector(".projetos__linha", timeout=5000)
    abrir_o_projeto(pagina, "Roteirização")
    pagina.click(".barra [data-aba=parametros]")
    pagina.wait_for_selector("#projeto-idioma", timeout=5000)
    pagina.evaluate("() => window.__emitir({ tipo: 'janela' })")
    pagina.wait_for_timeout(400)
    conferir(pagina.inner_text("#titulo") == "Ponte Logística › Roteirização",
             f"o evento da janela não troca o projeto ({pagina.inner_text('#titulo')!r})")
    conferir(aba_selecionada(pagina) == "parametros" and pagina.locator("#projeto-idioma").count() == 1,
             "e B continua em Parâmetros, com o editor")


def prova_janela_atualiza_as_reunioes(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click(".barra [data-aba=reunioes]")
    pagina.wait_for_selector(".projeto .reuniao-linha", timeout=5000)
    pagina.evaluate("""() => { window.__gravacoes.push(Object.assign({}, window.__gravacoes[2],
      { nome: window.__gravacoes[2].nome.slice(0, 11) + '20-00-00', caminho: 'C:\\\\Rec\\\\nova', titulo: 'Chegou agora' })); }""")
    pagina.evaluate("() => window.__emitir({ tipo: 'janela' })")
    pagina.wait_for_function("() => document.querySelectorAll('.projeto .reuniao-linha').length === 4", timeout=5000)
    conferir(True, "a reunião que chegou com a janela de lado entra na aba Reuniões")


def prova_projeto_so_nas_gravacoes(pagina) -> None:
    # Um projeto que o cadastro não tem (renomeado, apagado, posto pelo chip) e
    # que as gravações conhecem: o núcleo o conta, e a vencida dele puxa.
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
    frete = linha(pagina, "Frete (antigo)")
    conferir(frete[2:4] == ["2 · 0", "1 vencida"], f"o projeto só das gravações traz as abertas e a vencida ({frete})")
    grupo = pagina.evaluate("""() => {
      const l = [...document.querySelectorAll('.projetos__linha')]
        .find((r) => r.querySelector('.projetos__abrir').textContent === 'Frete (antigo)');
      return l.closest('tbody').querySelector('.projetos__grupo td').textContent; }""")
    conferir(grupo.startswith("Precisa de você"), f"e cai em 'Precisa de você' ({grupo!r})")


prova_projeto_so_nas_gravacoes.antes = """
  window.__gravacoes.push(Object.assign({}, window.__gravacoes[6], {
    nome: window.__gravacoes[6].nome.slice(0, 11) + '15-00-00', caminho: 'C:\\Rec\\frete',
    cliente: 'Ponte Logística', projeto: 'Frete (antigo)' }));
  window.__painel.projetos.push({ cliente: 'Ponte Logística', projeto: 'Frete (antigo)',
    abertas_cliente: 2, abertas_nossas: 0, vencidas: 1, proxima: null });
"""


def prova_renomear_pelo_ajustes(pagina) -> None:
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
    pagina.click("#ir-config")
    pagina.click(".aba >> text=Clientes")
    pagina.click(".clientes__cliente >> text=Grupo Vértice")
    pagina.locator(".clientes__projeto", has=pagina.locator(".clientes__nome:text-is('Data Lake')")) \
        .locator(".menu-acoes__gatilho").click()
    pagina.click(".popover .menu-acoes__item:text-is('Renomear…')")
    pagina.fill("dialog[open] input", "Data Lake 2")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".clientes__projeto .clientes__nome:text-is('Data Lake 2')", timeout=3000)
    recado = pagina.inner_text(".ajustes__estado")
    conferir(recado == "3 reuniões foram junto para o nome novo.",
             f"a tela diz quantas reuniões foram junto, com o texto do núcleo ({recado!r})")
    pagina.click("#ir-projetos")
    pagina.wait_for_function("() => document.querySelector('#subtitulo').textContent.includes('com reunião')")
    novo, antigo = linha(pagina, "Data Lake 2"), linha(pagina, "Data Lake")
    conferir(bool(novo) and novo[2] == "1 · 0",
             f"a lista de Projetos mostra o nome novo com as reuniões e as abertas (UI-10) ({novo})")
    conferir(antigo == [], f"e o nome antigo sai da lista: não sobrou reunião nele ({antigo})")
    pagina.click(".projetos__abrir:text-is('Data Lake 2')")
    pagina.wait_for_selector(".projeto", timeout=5000)
    conferir(pagina.inner_text("#titulo") == "Grupo Vértice › Data Lake 2", "a página do projeto tem o nome novo")
    pagina.click(".barra [data-aba=reunioes]")
    pagina.wait_for_selector(".projeto .reuniao-linha", timeout=5000)
    conferir(pagina.locator(".projeto .reuniao-linha").count() == 3,
             "e as três reuniões, que foram junto para o nome novo")
    # O endereço antigo (#projeto=Grupo Vértice/Data Lake), guardado de antes,
    # abre a página do nome antigo — vazia, e não uma tela em branco.
    pagina.evaluate("() => import('/app.js').then((m) => m.abrirProjeto('Grupo Vértice', 'Data Lake'))")
    pagina.wait_for_function("() => document.querySelector('#titulo').textContent === 'Grupo Vértice › Data Lake'")
    conferir(pagina.is_visible(".projeto"), "o endereço antigo não deixa a tela em branco")


def prova_reuniao_volta_ao_projeto(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click(".barra [data-aba=reunioes]")
    pagina.wait_for_selector(".projeto .reuniao-linha", timeout=5000)
    pagina.click(".projeto .reuniao-linha >> nth=0")
    pagina.wait_for_selector(".reuniao-aberta", timeout=5000)
    conferir(pagina.inner_text("#voltar") == "← Data Lake",
             f"a reunião aberta pelo projeto volta para ele ({pagina.inner_text('#voltar')!r})")
    conferir(pagina.get_attribute("#ir-projetos", "aria-current") == "page", "e o trilho continua em Projetos")
    pagina.click("#voltar")
    pagina.wait_for_selector(".projeto", timeout=5000)
    conferir(pagina.inner_text("#titulo") == "Grupo Vértice › Data Lake" and aba_selecionada(pagina) == "reunioes",
             f"o ← leva à aba Reuniões do projeto ({pagina.inner_text('#titulo')!r}, {aba_selecionada(pagina)})")
    # Do "Conferir agora" da Visão geral, a volta é para a Visão geral.
    pagina.click("#voltar")
    abrir_o_projeto(pagina, "Roteirização")
    pagina.click(".projeto__conferir")
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    pagina.click("[data-acao=sair-da-sequencia]")
    pagina.wait_for_function("() => document.querySelector('#voltar').textContent === '← Roteirização'", timeout=5000)
    pagina.click("#voltar")
    pagina.wait_for_selector(".projeto", timeout=5000)
    conferir(aba_selecionada(pagina) == "geral", "e de 'Conferir agora' volta à Visão geral do projeto")


def prova_linha_no_projeto(pagina) -> None:
    abrir_o_projeto(pagina, "Data Lake")
    pagina.click(".barra [data-aba=reunioes]")
    pagina.wait_for_selector(".projeto .reuniao-linha", timeout=5000)
    metas = pagina.eval_on_selector_all(".projeto .reuniao-linha__meta", "els => els.map((e) => e.textContent)")
    conferir(all("›" not in m and m.endswith("min") for m in metas), f"dentro do projeto a linha não repete cliente › projeto ({metas})")
    pagina.evaluate("() => { window.__pedidos.length = 0; }")
    pagina.dblclick(".projeto .reuniao-linha >> nth=0")
    pagina.wait_for_selector(".reuniao-aberta", timeout=5000)
    pagina.wait_for_timeout(300)
    n = pagina.evaluate("() => window.__pedidos.filter((q) => q.op === 'transcricao').length")
    conferir(n == 1, f"duplo clique abre a reunião uma vez só ({n} pedidos de transcrição)")


PROVAS = [prova_grupos_e_linhas, prova_cabe_em_945, prova_clicar_abre_o_projeto, prova_teclado_abre_o_projeto,
          prova_sem_agenda, prova_agenda_lenta, prova_agenda_falhou, prova_nota_da_agenda_acima_da_tabela,
          prova_tres_abas_na_barra, prova_reunioes_do_projeto, prova_parametros, prova_parametros_em_duas_colunas,
          prova_sem_reuniao_abre_em_parametros, prova_aba_pedida_pelo_endereco, prova_preparar_o_briefing,
          prova_conferir_agora, prova_pendentes_e_marcos_continuam, prova_janela_nao_redesenha_a_pagina_velha,
          prova_janela_atualiza_as_reunioes, prova_linha_no_projeto, prova_projeto_so_nas_gravacoes,
          prova_renomear_pelo_ajustes, prova_reuniao_volta_ao_projeto]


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
                # As três abas da página do projeto, em 945x610.
                for largura, altura in [(945, 610), (1280, 800)]:
                    for aba in ["geral", "reunioes", "parametros"]:
                        pagina, _ = abrir(navegador, porta, largura, altura, "claro")
                        abrir_o_projeto(pagina, "Data Lake")
                        pagina.click(f".barra [data-aba={aba}]")
                        pagina.wait_for_selector("#projeto-painel" if aba == "parametros" else ".projeto h2", timeout=5000)
                        pagina.screenshot(path=str(args.fotos / f"projeto-{aba}-claro-{largura}.png"))
                        pagina.close()
                # A reunião aberta pela aba Reuniões do projeto: o ← diz o projeto.
                pagina, _ = abrir(navegador, porta, 945, 610, "claro")
                abrir_o_projeto(pagina, "Data Lake")
                pagina.click(".barra [data-aba=reunioes]")
                pagina.click(".projeto .reuniao-linha >> nth=0")
                pagina.wait_for_selector(".reuniao-aberta", timeout=5000)
                pagina.wait_for_timeout(300)
                pagina.screenshot(path=str(args.fotos / "reuniao-pelo-projeto-claro-945.png"))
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
