#!/usr/bin/env python3
"""Prova a tela do Gravador num Chromium de verdade — o plano 3 do redesenho.

A tela da única hora em que o app não pode falhar se prova no navegador, não no
raciocínio (spec §4). Mesmo molde do ``tools/provar_reunioes.py``: o app inteiro
(``index.html`` com a moldura, o trilho e o chip de gravando), uma ponte falsa
que responde o que o núcleo responderia, e afirmações que falham com mensagem.

O estado do gravador é o do núcleo (``EstadoDoGravador`` em ``App/Ponte.cs``) e
chega pelo ``id: 0`` como lá; a prova o empurra com ``window.__empurrar()``. A
legenda chega pelo evento ``aovivo`` com ``{novo, tentativo, dono}`` — sem tempo,
como o núcleo manda —, e o relógio que a tela usa para carimbá-la é o
``duracao_s`` do último estado empurrado.

Uso::

    uv run --with playwright python tools/provar_gravador.py [--so prova_a,prova_b] [--fotos PASTA]
"""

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

# A ponte falsa. As horas da agenda nascem de "agora", porque o herói diz
# "começa em N min" e a lista marca o que já terminou.
PONTE_FALSA = r"""
(() => {
  const agora = Date.now();
  const hora = (min) => new Date(agora + min * 60000).toISOString();
  const p = (n) => String(n).padStart(2, "0");
  const hoje = new Date();
  const nome = (h, m) => `${hoje.getFullYear()}-${p(hoje.getMonth() + 1)}-${p(hoje.getDate())}_${p(h)}-${p(m)}-00`;

  const faixa = (nome, dispositivo, extra) => Object.assign({
    nome, dispositivo, nivel: 0.05, ja_ouviu: true, mudo: false, silencio_s: 0,
    desconectado: false, falha: null }, extra);

  window.__estado = {
    gravando: false, mudo: false, mudo_ha_s: 0, cor: "cinza", status: "Parado",
    duracao_s: 0, pasta: "C:\\Users\\andre\\Gravacoes", gravacao: null,
    titulo: null, participantes: null, fixado: null, notificacoes: true,
    usar_agenda: true, agenda_configurada: true, conta: "andre@beegol.com",
    faixas: [faixa("mic", "Headset AN01 Hands-Free"), faixa("system", "Alto-falantes (Realtek Audio)")],
  };

  const EVENTOS = [
    { id: "e1", titulo: "Sherlock Diário — Status e Ações", inicio: hora(-300), fim: hora(-270), participantes: 4, organizador: "vivo.com.br" },
    { id: "e2", titulo: "Reunião de lideranças", inicio: hora(-170), fim: hora(-130), participantes: 9, organizador: "beegol.com" },
    { id: "e3", titulo: "Comunicação Beegol + App", inicio: hora(5), fim: hora(35), participantes: 7, organizador: "algar.com.br",
      nomes: ["Carol Souza", "Rafael Prado", "André Yuri"] },
    { id: "e4", titulo: "Update Squad Beegol — Faturamento B2B", inicio: hora(125), fim: hora(155), participantes: 5, organizador: "beegol.com" },
  ];
  window.__proximas = { status: "ok", eventos: EVENTOS, pre_definido: "e3" };

  const G = (n, extra) => Object.assign({
    nome: n, caminho: "C:\\Rec\\" + n, duracao_s: 1800, titulo: null, convidados: 0,
    transcrita: true, cliente: null, projeto: null, com_notas: false, avisos: [],
    tem_ata: false, ata_velha: false, pendencias: 0, pendencias_inicio: [],
    resumo: null, nomes: [], notas_inicio: null,
  }, extra);
  window.__gravacoes = [
    G(nome(11, 2), { titulo: "Reunião de lideranças", cliente: "Beegol (interno)", projeto: "Gestão",
                     duracao_s: 2220, transcrita: false, convidados: 9 }),
    G(nome(9, 0), { titulo: "Sherlock Diário — Status e Ações", cliente: "Vivo", projeto: "Sherlock" }),
    G("2026-09-18_14-00-00", { titulo: "Comunicação Beegol + App", cliente: "Algar", projeto: "Agentes" }),
  ];
  window.__transcricoes = { atual: null, ultimo: null };
  window.__aovivo = { aovivo_modo: "legenda", aovivo_impedimento: null, aovivo_ate: [], perguntar_impedimento: null };
  window.__notas = {};
  window.__vinculos = {};
  window.__pedidos = [];

  const G_ = () => JSON.parse(JSON.stringify(window.__estado));
  const responder = (q) => {
    const e = window.__estado;
    switch (q.op) {
      case "gravador": return { gravador: G_() };
      case "dispositivos": return { dispositivos: {
        entradas: [{ id: "m1", nome: "Headset AN01 Hands-Free", padrao: true }, { id: "m2", nome: "Microfone (Realtek)" }],
        saidas: [{ id: "s1", nome: "Alto-falantes (Realtek Audio)", padrao: true }],
        mic_id: null, loopback_id: null } };
      case "agenda-proximas": return { proximas: window.__proximas };
      case "gravacoes": return { gravacoes: window.__gravacoes };
      case "transcricoes": return { transcricoes: window.__transcricoes };
      case "clientes": return { clientes: { "Algar": ["Agentes", "Agente de Crédito"], "Beegol (interno)": ["Gestão", "App"], "Vivo": ["Sherlock"] } };
      case "aovivo": return window.__aovivo;
      case "config": return { config: {} };
      case "notas": return { notas: window.__notas[q.gravacao] ?? "" };
      case "salvar-notas": window.__notas[q.gravacao] = q.conteudo; return {};
      case "reuniao": return window.__vinculos[q.gravacao] ?? { cliente: "", projeto: "" };
      case "salvar-reuniao": window.__vinculos[q.gravacao] = { cliente: q.cliente, projeto: q.projeto }; return {};
      case "fixar-evento": {
        e.fixado = q.evento || null;
        const ev = EVENTOS.find((x) => x.id === e.fixado);
        if (!e.gravando) { e.titulo = ev?.titulo ?? null; e.participantes = ev?.nomes ?? null; }
        return { gravador: G_() };
      }
      case "gravar": {
        const ev = EVENTOS.find((x) => x.id === (e.fixado || window.__proximas.pre_definido));
        Object.assign(e, { gravando: true, cor: "vermelho", status: "Gravando", duracao_s: 0,
          gravacao: "C:\\Rec\\" + nome(14, 0), titulo: ev?.titulo ?? null, participantes: ev?.nomes ?? null });
        return { gravador: G_() };
      }
      case "parar-gravacao":
        Object.assign(e, { gravando: false, cor: "cinza", status: "Parado", gravacao: null, fixado: null, mudo: false, mudo_ha_s: 0 });
        return { gravador: G_() };
      case "mutar":
        e.mudo = !e.mudo; e.mudo_ha_s = 0; e.cor = e.mudo ? "laranja" : "vermelho";
        e.faixas[0].mudo = e.mudo;
        return { gravador: G_() };
      case "escolher-dispositivo": return { gravador: G_() };
      case "catalogo": return { catalogo: [] };
      default: return {};
    }
  };

  window.chrome = { webview: {
    _ouvintes: [],
    addEventListener(_, f) { this._ouvintes.push(f); },
    postMessage(cru) {
      const q = JSON.parse(cru);
      window.__pedidos.push(q);
      const falha = window.__falhar && window.__falhar[q.op];
      if (falha) delete window.__falhar[q.op];
      const r = falha ? { id: q.id, erro: falha } : Object.assign({ id: q.id }, responder(q));
      const atraso = (window.__atrasoPorOp && window.__atrasoPorOp[q.op]) || 0;
      setTimeout(() => { for (const f of this._ouvintes) f({ data: JSON.stringify(r) }); }, atraso);
    },
  } };
  window.__emitir = (ev) => {
    for (const f of window.chrome.webview._ouvintes)
      f({ data: JSON.stringify(Object.assign({ id: 0 }, ev)) });
  };
  // Empurra o estado como o núcleo faz a cada 200 ms, mudando o que se pedir.
  window.__empurrar = (mudar) => {
    Object.assign(window.__estado, mudar || {});
    window.__emitir({ tipo: "gravador", gravador: G_() });
  };
  window.__legenda = (novo, tentativo, dono) =>
    window.__emitir({ tipo: "aovivo", legenda: { novo, tentativo, dono } });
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


def abrir(navegador, porta: int, largura: int = 1280, altura: int = 800, tema: str | None = None,
          antes: str | None = None, hash_: str = "gravador"):
    pagina = navegador.new_page(viewport={"width": largura, "height": altura})
    erros: list[str] = []
    pagina.on("pageerror", lambda e: erros.append(str(e)))
    pagina.add_init_script(PONTE_FALSA)
    # O que a prova muda na ponte antes de a tela montar (sem agenda, sem legenda…).
    if antes:
        pagina.add_init_script(antes)
    if tema:
        pagina.add_init_script(
            "document.addEventListener('DOMContentLoaded', () => "
            f"document.documentElement.dataset.tema = '{tema}')")
    pagina.goto(f"http://127.0.0.1:{porta}/index.html#{hash_}", wait_until="load")
    pagina.wait_for_selector("#tela[aria-busy='false']", timeout=5000)
    pagina.wait_for_timeout(100)
    return pagina, erros


def pedidos(pagina, op: str) -> list[dict]:
    return pagina.evaluate("(op) => window.__pedidos.filter((q) => q.op === op)", op)


SEM_ROLAGEM_LATERAL = """() => {
  const c = document.querySelector('.conteudo');
  return c.scrollWidth <= c.clientWidth && document.documentElement.scrollWidth <= innerWidth;
}"""


# ─────────────────────────────────────────────────────────────── as provas

def prova_monta(pagina) -> None:
    conferir(pagina.text_content("#titulo") == "Gravador", "o Gravador monta, com o título na barra")


GRAVANDO = """
Object.assign(window.__estado, { gravando: true, cor: "vermelho", status: "Gravando",
  duracao_s: 1884, gravacao: "C:\\\\Rec\\\\hoje_14-00-00", titulo: "Comunicação Beegol + App",
  participantes: ["Carol Souza", "Rafael Prado", "André Yuri"], fixado: "e3" });
window.__vinculos["C:\\\\Rec\\\\hoje_14-00-00"] = { cliente: "Algar", projeto: "Agentes" };
"""


def legenda(pagina, t: float, novo: str, tentativo: str = "", dono: bool = False) -> None:
    """Um pedaço da legenda chegando no segundo `t` da gravação."""
    pagina.evaluate("(t) => window.__empurrar({ duracao_s: t })", t)
    pagina.evaluate("([n, te, d]) => window.__legenda(n, te, d)", [novo, tentativo, dono])


LINHAS = """() => [...document.querySelectorAll('.aovivo .fala')].map((e) => ({
  tempo: e.querySelector('.fala__tempo').textContent,
  dono: e.querySelector('.fala__dono').textContent,
  texto: e.querySelector('.fala__texto').textContent,
  volatil: e.classList.contains('fala--volatil') }))"""


def prova_legenda_quebra_na_pausa(pagina) -> None:
    pedacos = [(100, "eu vou"), (101.1, "consolidar"), (102.2, "as referências"),
               (103.3, "e compartilhar"),
               (106.7, "aí a gente"), (107.8, "valida"), (108.9, "com o Rafael"), (110.0, "antes de fechar"),
               (113.4, "concordo e"), (114.5, "o jurídico"), (115.6, "precisa ver"), (116.7, "os textos")]
    for t, novo in pedacos:
        legenda(pagina, t, " " + novo)
    linhas = pagina.evaluate(LINHAS)
    conferir(len(linhas) == 3, f"doze pedaços dos Outros com duas pausas viram três linhas ({len(linhas)})")
    conferir([l["tempo"] for l in linhas] == ["00:01:40", "00:01:46", "00:01:53"],
             f"cada linha com o próprio tempo ({[l['tempo'] for l in linhas]})")
    conferir([l["dono"] for l in linhas] == ["Outros", "", ""],
             f"e \"Outros\" só na primeira da sequência ({[l['dono'] for l in linhas]})")
    conferir(linhas and linhas[0]["texto"] == "eu vou consolidar as referências e compartilhar",
             f"o texto cresce na mesma linha ({linhas[0]['texto'] if linhas else None!r})")

    legenda(pagina, 118, "", "também vale validar", True)
    linhas = pagina.evaluate(LINHAS)
    vol = [l for l in linhas if l["volatil"]]
    conferir(len(vol) == 1 and vol[0]["tempo"] == "agora" and vol[0]["dono"] == "Você",
             f"o rascunho é uma linha só, \"agora\", com o dono ({vol})")
    italico = pagina.evaluate("() => getComputedStyle(document.querySelector('.fala--volatil .fala__texto')).fontStyle")
    conferir(italico == "italic", "e em itálico")
    legenda(pagina, 119, " também vale validar", "", True)
    linhas = pagina.evaluate(LINHAS)
    conferir(not any(l["volatil"] for l in linhas) and linhas[-1]["dono"] == "Você",
             "o rascunho some quando firma, e a fala firme é do Você")
    no_fim = pagina.evaluate("""() => { const c = document.querySelector('.aovivo__corpo');
        return c.scrollHeight - c.scrollTop - c.clientHeight < 4; }""")
    conferir(no_fim, "a rolagem segue o fim")


prova_legenda_quebra_na_pausa.antes = GRAVANDO


def texto(pagina, seletor: str) -> str:
    return (pagina.text_content(seletor) or "").strip()


def prova_antes_heroi(pagina) -> None:
    conferir(texto(pagina, "#subtitulo") == "pronto para gravar", "o subtítulo diz \"pronto para gravar\"")
    rotulo = texto(pagina, ".grav-heroi__rotulo")
    conferir(rotulo.startswith("Próxima na agenda · começa em") and "min" in rotulo,
             f"o herói diz quando a próxima começa ({rotulo!r})")
    conferir(texto(pagina, ".grav-heroi__titulo") == "Comunicação Beegol + App", "com o título da reunião")
    fatos = texto(pagina, ".grav-heroi__fatos")
    conferir("7 convidados · organizada por algar.com.br" in fatos, f"horário, convidados e organizador ({fatos!r})")
    conferir(texto(pagina, ".grav-heroi .grav-vinculo") == "Algar › Agentes"
             and "o mesmo da última reunião com este título" in texto(pagina, ".grav-heroi__vinculo"),
             "sugere o cliente › projeto da última reunião com este título")
    conferir(pagina.is_visible("text=Gravar esta reunião"), "o botão de gravar a reunião")
    vai = pagina.eval_on_selector_all(".grav-vai__valor", "els => els.map((e) => e.textContent)")
    conferir(vai == ["Headset AN01 Hands-Free", "Alto-falantes (Realtek Audio)", "não gravada", "andre@beegol.com"],
             f"\"Vai gravar\" diz microfone, áudio da reunião, o vídeo (não gravada) e a conta ({vai})")
    conferir(pagina.is_visible("text=Trocar em Ajustes › Gravador"), "com o link para Ajustes")
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "sem rolagem lateral")


def prova_antes_agenda(pagina) -> None:
    fins = pagina.eval_on_selector_all(".grav-agenda__linha",
        "els => els.map((e) => e.lastElementChild.textContent.trim())")
    conferir(fins == ["gravada", "gravada", "a próxima", "Gravar esta"],
             f"hoje na agenda: gravada, gravada, a próxima, Gravar esta ({fins})")
    conferir("três horas" in texto(pagina, ".grav-agenda__dica"), "com a dica das três horas")
    pagina.click(".grav-agenda__linha[data-evento='e4'] >> text=Gravar esta")
    pagina.wait_for_selector(".grav-gravando:not([hidden])", timeout=3000)
    ops = [q["op"] for q in pagina.evaluate("() => window.__pedidos")
           if q["op"] in ("fixar-evento", "gravar")]
    fix = pedidos(pagina, "fixar-evento")
    conferir(ops == ["fixar-evento", "gravar"] and fix[0]["evento"] == "e4",
             f"\"Gravar esta\" numa linha fixa a reunião e grava ({ops})")
    conferir(not pedidos(pagina, "salvar-reuniao"),
             "e não leva a sugestão do herói, que era de outra reunião")


def prova_antes_gravar_esta(pagina) -> None:
    pagina.click("text=Gravar esta reunião")
    pagina.wait_for_selector(".grav-gravando:not([hidden])", timeout=3000)
    pagina.wait_for_timeout(300)
    fix = pedidos(pagina, "fixar-evento")
    conferir(fix and fix[0]["evento"] == "e3", "Gravar esta reunião fixa a do herói")
    salvos = pedidos(pagina, "salvar-reuniao")
    conferir(len(salvos) == 1 and salvos[0]["cliente"] == "Algar" and salvos[0]["projeto"] == "Agentes",
             f"e grava a sugestão na gravação nova, uma vez só ({len(salvos)})")
    pagina.evaluate("() => { for (let i = 0; i < 10; i++) window.__empurrar({ duracao_s: 3 + i }); }")
    pagina.wait_for_timeout(200)
    conferir(len(pedidos(pagina, "salvar-reuniao")) == 1, "cinco estados por segundo não a gravam de novo")
    conferir(texto(pagina, ".grav-faixa .grav-vinculo") == "Algar › Agentes", "a faixa mostra o par")


def prova_antes_sem_agenda(pagina) -> None:
    conferir(not pagina.is_visible(".grav-agenda"), "sem credencial do Google, a agenda some")
    conferir(texto(pagina, ".grav-heroi__titulo") == "Pronto para gravar", "o herói diz que está pronto")
    conferir(pagina.get_by_role("button", name="Gravar", exact=True).is_visible()
             and not pagina.is_visible("text=Gravar esta reunião"),
             "com um botão só: Gravar")
    pagina.get_by_role("button", name="Gravar", exact=True).click()
    pagina.wait_for_selector(".grav-gravando:not([hidden])", timeout=3000)
    conferir(True, "e ele grava")


prova_antes_sem_agenda.antes = """
window.__proximas = { status: "nao_configurado", eventos: [] };
window.__estado.agenda_configurada = false; window.__estado.conta = null;
"""


def prova_antes_ultima_gravacao(pagina) -> None:
    conferir(texto(pagina, ".grav-ultima__titulo") == "Reunião de lideranças", "a última gravação, pelo título")
    fatos = texto(pagina, ".grav-ultima__fatos")
    conferir(fatos == "hoje, 11:02 · 37 min · Beegol (interno) › Gestão", f"com quando, duração e cliente ({fatos!r})")
    conferir(texto(pagina, ".grav-ultima__rotulo").startswith("Transcrev") and texto(pagina, ".grav-ultima__pct") == "46%"
             and pagina.is_visible(".grav-ultima__barra"), "transcrevendo, com a porcentagem e a barra")
    pagina.click(".grav-ultima >> text=Abrir reunião")
    pagina.wait_for_function("document.getElementById('titulo').textContent === 'Reunião de lideranças'", timeout=3000)
    conferir(True, "Abrir reunião abre a reunião")


prova_antes_ultima_gravacao.antes = None  # preenchido abaixo, depois de TRANSCREVENDO


def prova_antes_transcrever(pagina) -> None:
    conferir(texto(pagina, ".grav-ultima .aa-btn") == "Transcrever",
             "a última, só gravada, oferece Transcrever sem ir a Reuniões")
    conferir(texto(pagina, ".grav-ultima__rotulo") == "Não transcrita", "e diz o estado")


def prova_resto_embaixo(pagina) -> None:
    ordem = pagina.evaluate("""() => [...document.querySelectorAll('.gravador-tela > *')]
        .filter((e) => !e.hidden).map((e) => e.className)""")
    conferir(ordem == ["grav-antes", "grav-resto"], f"o resto vem abaixo do que a prancha mostra ({ordem})")
    titulos = pagina.eval_on_selector_all(".grav-resto .bloco__titulo", "els => els.map((e) => e.textContent)")
    conferir("Dispositivos" not in titulos and "Pasta das gravações" not in titulos,
             f"dispositivos e pasta foram para Ajustes ({titulos})")


def prova_gravando_faixa_e_grade(pagina) -> None:
    conferir(texto(pagina, "#subtitulo").startswith("gravando desde"), "o subtítulo diz desde quando grava")
    conferir(texto(pagina, "#acoes-da-barra") == "Placa: legenda ao vivo", "e o selo da placa na barra")
    conferir(texto(pagina, ".grav-faixa__tempo") == "00:31:24", "a faixa tem o relógio")
    # Os convidados moram no title do título: à vista, o comprimento do chip
    # (que muda com o cliente) decidia se eles saíam inteiros ou cortados.
    conferir(texto(pagina, ".grav-faixa__titulo") == "Comunicação Beegol + App"
             and pagina.get_attribute(".grav-faixa__titulo", "title") == "Comunicação Beegol + App · 3 convidados",
             "o título, com os convidados no title")
    pagina.wait_for_timeout(200)
    conferir(texto(pagina, ".grav-faixa .grav-vinculo") == "Algar › Agentes", "o cliente › projeto da gravação")
    cortes = pagina.evaluate("""() => ['.grav-faixa__info', '.grav-faixa__titulo', '.grav-faixa .grav-vinculo__texto'
        ].map((s) => [...document.querySelectorAll(s)].filter((e) => e.checkVisibility())
        .map((e) => [s, e.scrollWidth, e.clientWidth])).flat()""")
    conferir(all(sw <= cw for _, sw, cw in cortes), f"a 1280, nada do título e do vínculo sai cortado ({cortes})")
    rotulos = pagina.eval_on_selector_all(".grav-faixa .faixa", "els => els.map((e) => [e.textContent, e.title])")
    # 1B: os medidores dividem a linha do relógio, com o rótulo curto.
    conferir(rotulos == [["mic", "Headset AN01 Hands-Free"], ["reunião", "Alto-falantes (Realtek Audio)"]],
             f"os medidores, com o dispositivo no title ({rotulos})")
    linha = pagina.evaluate("""() => ['.grav-faixa__tempo', '.grav-faixa__medidores'].map((s) => {
        const r = document.querySelector(s).getBoundingClientRect(); return [r.top, r.bottom]; })""")
    conferir(linha[1][0] < linha[0][1] and linha[1][1] > linha[0][0],
             f"na mesma linha do relógio ({linha})")
    botoes = pagina.eval_on_selector_all(".grav-faixa__acoes button", "els => els.map((e) => e.textContent)")
    conferir(botoes == ["Marcar momento", "Capturar tela", "Mutar", "Parar"],
             f"Marcar momento · Capturar tela · Mutar · Parar ({botoes})")
    # 1B: as abas têm a largura da grade; a legenda inteira só abre ao lado.
    caixas = pagina.evaluate("""() => ['.grav-grade', '.grav-grade > .grav-abas'].map((s) => {
        const r = document.querySelector(s).getBoundingClientRect(); return [Math.round(r.left), Math.round(r.width)]; })""")
    conferir(caixas[0] == caixas[1] and not pagina.is_visible(".grav-grade > .aovivo"),
             f"as notas com a largura toda, e a legenda inteira fechada ({caixas})")
    campo = pagina.evaluate("() => document.querySelector('.notas__texto').getBoundingClientRect().height")
    rodape = pagina.evaluate("() => document.querySelector('.grav-abas__dica').getBoundingClientRect().bottom")
    conferir(campo >= 350 and rodape <= 800, f"a 1280×800, campo alto e rodapé à vista ({campo:.0f}, {rodape:.0f})")
    conferir(pagina.is_visible(".grav-capturar .grav-rotulo-largo"), "e, com largura, o Capturar tela mostra o nome")
    abas = pagina.eval_on_selector_all("[role='tab']", "els => els.map((e) => [e.textContent, e.getAttribute('aria-selected')])")
    conferir(abas == [["Notas", "true"], ["Perguntar", "false"]], f"Notas e Perguntar em abas ({abas})")
    pagina.focus("#grav-aba-notas")
    pagina.keyboard.press("ArrowRight")
    conferir(pagina.is_visible(".perguntar") and not pagina.is_visible(".notas__texto")
             and pagina.evaluate("() => document.activeElement.id") == "grav-aba-perguntar",
             "a seta troca de aba e leva o foco junto")
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "sem rolagem lateral")


def prova_gravando_nao_rouba_foco(pagina) -> None:
    pagina.click(".notas__texto")
    pagina.keyboard.type("Definir o tom")
    antes = pagina.evaluate("() => document.querySelector('.grav-faixa').outerHTML.length")
    pagina.evaluate("() => { for (let i = 0; i < 20; i++) window.__empurrar({ duracao_s: 1890 + i }); }")
    pagina.keyboard.type(" da comunicação")
    conferir(pagina.evaluate("() => document.activeElement.className").find("notas__texto") >= 0
             and pagina.input_value(".notas__texto").endswith("Definir o tom da comunicação"),
             "vinte estados seguidos não tiram o cursor das notas")
    conferir(texto(pagina, ".grav-faixa__tempo") == "00:31:49", "e o relógio andou")


def prova_gravando_marcar_momento(pagina) -> None:
    legenda(pagina, 1838, " Precisamos alinhar o tom de comunicação", "", True)
    pagina.click("#grav-aba-perguntar")
    pagina.fill(".perguntar__caixa .aa-entrada", "quem ficou")
    pagina.click(".grav-faixa__acoes >> text=Marcar momento")
    conferir("[00:30:38]" in pagina.input_value(".notas__texto"),
             "Marcar momento escreve nas notas com a aba Perguntar ativa")
    conferir(pagina.evaluate("() => document.activeElement.textContent") == "Marcar momento",
             "sem levar o foco ao campo de notas escondido")
    conferir(pagina.input_value(".perguntar__caixa .aa-entrada") == "quem ficou", "e a pergunta continua lá")
    conferir(texto(pagina, ".aovivo .fala .fala__momento") == "momento marcado", "e o momento aparece no trecho")


for _p in (prova_gravando_faixa_e_grade, prova_gravando_nao_rouba_foco, prova_gravando_marcar_momento):
    _p.antes = GRAVANDO

def prova_mudo_na_faixa(pagina) -> None:
    conferir(not pagina.is_visible(".grav-avisos .aa-alerta"), "sem mudo, sem aviso")
    pagina.click(".grav-faixa__acoes >> text=Mutar")
    pagina.wait_for_selector(".grav-avisos [data-aviso='mudo']", timeout=2000)
    conferir(pagina.get_attribute(".grav-faixa", "data-mudo") == "true", "mudo, a faixa se marca")
    borda = pagina.evaluate("""() => [getComputedStyle(document.querySelector('.grav-faixa')).borderTopColor,
        getComputedStyle(document.querySelector('.aa-alerta--erro, .grav-avisos .aa-alerta')).borderTopColor]""")
    conferir(borda[0] != pagina.evaluate("() => getComputedStyle(document.querySelector('.grav-abas')).borderTopColor"),
             f"com a borda de erro ({borda[0]})")
    conferir(texto(pagina, ".grav-avisos [data-aviso='mudo']").startswith("Microfone mudo. Sua voz não está sendo gravada."),
             "o aviso entra já no primeiro segundo")
    irmao = pagina.evaluate("() => document.querySelector('.grav-faixa').nextElementSibling.className")
    conferir(irmao == "grav-avisos", f"logo abaixo da faixa ({irmao})")
    conferir(texto(pagina, ".grav-faixa__acoes button:nth-child(3)") == "Desmutar", "o botão da faixa vira Desmutar")
    pagina.evaluate("() => { window.__desmutar = document.querySelector('.grav-desmutar'); }")
    pagina.evaluate("() => { for (let i = 0; i < 10; i++) window.__empurrar({ mudo_ha_s: 5 + i }); }")
    conferir(pagina.evaluate("() => window.__desmutar === document.querySelector('.grav-desmutar')"),
             "o Desmutar do aviso sobrevive a cinco estados por segundo")
    pagina.evaluate("() => window.__empurrar({ mudo_ha_s: 75 })")
    conferir("há 1 min" in texto(pagina, ".grav-avisos [data-aviso='mudo']"), "aos 60 s, a frase dos minutos")
    pagina.click(".grav-desmutar")
    pagina.wait_for_timeout(100)
    conferir(len(pedidos(pagina, "mutar")) == 2 and not pagina.is_visible(".grav-avisos .aa-alerta"),
             "Desmutar manda mutar, e o aviso some")


def prova_dispositivo_caiu(pagina) -> None:
    pagina.evaluate("""() => { const f = JSON.parse(JSON.stringify(window.__estado.faixas));
        f[1].desconectado = true; window.__empurrar({ faixas: f }); }""")
    conferir("O dispositivo de áudio da reunião caiu." == texto(pagina, ".grav-avisos [data-aviso='caiu']"),
             "o dispositivo que caiu aparece no mesmo lugar")


for _p in (prova_mudo_na_faixa, prova_dispositivo_caiu):
    _p.antes = GRAVANDO

def prova_vinculo_durante_a_gravacao(pagina) -> None:
    pagina.wait_for_timeout(200)
    pagina.click(".grav-faixa .grav-vinculo")
    pagina.wait_for_selector(".popover .grav-vinculo__form", timeout=2000)
    conferir(pagina.input_value("#grav-faixa-cliente") == "Algar" and pagina.input_value("#grav-faixa-projeto") == "Agentes",
             "o editor abre com o par gravado")
    pagina.fill("#grav-faixa-projeto", "Agente de Crédito")
    pagina.click(".popover >> text=Usar")
    pagina.wait_for_timeout(100)
    salvos = pedidos(pagina, "salvar-reuniao")
    conferir(len(salvos) == 1 and salvos[0]["gravacao"].endswith("hoje_14-00-00")
             and salvos[0]["projeto"] == "Agente de Crédito",
             f"trocar o projeto gravando manda salvar-reuniao com a gravação corrente ({salvos})")
    conferir(texto(pagina, ".grav-faixa .grav-vinculo") == "Algar › Agente de Crédito", "a faixa mostra o novo par")
    pagina.evaluate("() => window.__empurrar({ duracao_s: 1900 })")
    conferir(texto(pagina, ".grav-faixa__tempo") == "00:31:40" and not pedidos(pagina, "parar-gravacao"),
             "e a gravação segue")
    pagina.click(".grav-faixa__acoes >> text=Parar")
    pagina.wait_for_selector(".grav-antes:not([hidden])", timeout=2000)
    conferir(len(pedidos(pagina, "salvar-reuniao")) == 1, "parar não escreve o vínculo de novo")


prova_vinculo_durante_a_gravacao.antes = GRAVANDO

def prova_sem_legenda(pagina) -> None:
    pagina.wait_for_timeout(200)
    conferir(not pagina.is_visible(".grav-grade > .aovivo"), "sem legenda, nenhuma coluna de legenda vazia")
    # 1B: o cartão virou linha; o que a legenda faria e por que não há, no title.
    dica = pagina.get_attribute(".grav-sem-legenda", "title") or ""
    conferir(pagina.is_visible(".grav-sem-legenda") and "placa de vídeo" in dica
             and "Por que não há: nem a legenda" in dica,
             "a linha diz, no title, o que a legenda faria, quanto custa e por que não há")
    conferir(not pagina.is_visible(".grav-grade > .grav-sem-legenda"), "e não ocupa coluna na grade")
    pagina.click(".grav-sem-legenda >> text=Abrir Ajustes › Gravador")
    pagina.wait_for_selector("#ir-config[aria-current='page']", timeout=3000)
    conferir(True, "o link leva a Ajustes")
    conferir(texto(pagina, "#acoes-da-barra") == "", "e o selo da placa some")


prova_sem_legenda.antes = GRAVANDO + """
window.__aovivo = { aovivo_modo: "nada", aovivo_ate: [], perguntar_impedimento: "desligado",
  aovivo_impedimento: "nem a legenda nem a prévia em blocos estão ligadas em Ajustes › Transcrição." };
"""

def prova_chip_nas_outras_telas(pagina) -> None:
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    pagina.wait_for_selector("#chip-gravando:not([hidden])", timeout=2000)
    conferir(texto(pagina, "#chip-gravando") == "Gravando 00:31:24 · voltar ao Gravador",
             f"em Reuniões, o chip diz que está gravando ({texto(pagina, '#chip-gravando')!r})")
    pagina.evaluate("() => { window.__chip = document.querySelector('#chip-gravando'); }")
    pagina.click("#busca-reunioes")
    pagina.keyboard.type("lider")
    pagina.evaluate("() => { for (let i = 0; i < 10; i++) window.__empurrar({ duracao_s: 1885 + i }); }")
    pagina.keyboard.type("anças")
    conferir(pagina.evaluate("() => document.activeElement.id") == "busca-reunioes"
             and pagina.input_value("#busca-reunioes") == "lideranças",
             "digitar na busca com o chip andando não perde o foco")
    conferir(texto(pagina, "#chip-gravando").startswith("Gravando 00:31:34")
             and pagina.evaluate("() => window.__chip === document.querySelector('#chip-gravando')"),
             "o relógio do chip anda sem o chip ser refeito")
    pagina.click("#chip-gravando")
    pagina.wait_for_selector(".grav-gravando:not([hidden])", timeout=3000)
    conferir(texto(pagina, "#titulo") == "Gravador" and not pagina.is_visible("#chip-gravando"),
             "o chip volta ao Gravador, e lá ele não aparece")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    conferir(pagina.is_visible("#chip-gravando"), "de volta a Reuniões, o chip volta")
    pagina.evaluate("() => window.__empurrar({ gravando: false, gravacao: null, cor: 'cinza' })")
    conferir(not pagina.is_visible("#chip-gravando"), "parado, o chip some")


prova_chip_nas_outras_telas.antes = GRAVANDO
prova_chip_nas_outras_telas.hash = "reunioes"

def prova_janela_estreita_antes(pagina) -> None:
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "a 900 px, antes de gravar, sem rolagem lateral")


def prova_janela_estreita_gravando(pagina) -> None:
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "a 900 px, gravando, sem rolagem lateral")
    conferir(pagina.is_visible(".grav-faixa__acoes >> text=Parar"), "e o Parar à vista")
    for t, novo, dono in QUATRO_FALAS:
        legenda(pagina, t, novo, "", dono)
    pagina.click(".grav-legenda >> text=Ver a legenda ›")
    ordem = pagina.evaluate("""() => {
        const campo = document.querySelector('.notas__texto').getBoundingClientRect();
        const paineis = [...document.querySelectorAll('.aovivo')].filter((e) => e.checkVisibility());
        return [paineis.length, paineis.every((e) => e.getBoundingClientRect().top >= campo.bottom)]; }""")
    conferir(ordem[0] == 1 and ordem[1], f"a 900 px, as notas vêm antes da legenda aberta, de cima para baixo ({ordem})")
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "e, aberta, sem rolagem lateral")


prova_janela_estreita_antes.janela = (900, 700)
prova_janela_estreita_gravando.janela = (900, 700)
prova_janela_estreita_gravando.antes = GRAVANDO

def prova_gravar_sem_so_quando_e_verdade(pagina) -> None:
    # O núcleo rotula com o pre_definido quando nada está fixado: "sem reunião"
    # seria mentira, e o botão não aparece.
    conferir(not pagina.is_visible("text=Gravar sem reunião da agenda"),
             "com uma reunião que o núcleo rotularia sozinho, \"Gravar sem reunião\" não aparece")


def prova_gravar_sem_quando_nada_rotula(pagina) -> None:
    conferir(pagina.is_visible("text=Gravar sem reunião da agenda"),
             "sem reunião que o núcleo rotularia, o botão aparece")
    pagina.click("text=Gravar sem reunião da agenda")
    pagina.wait_for_selector(".grav-gravando:not([hidden])", timeout=3000)
    conferir(not pedidos(pagina, "fixar-evento") and len(pedidos(pagina, "gravar")) == 1,
             "e grava sem fixar nada")


prova_gravar_sem_quando_nada_rotula.antes = "window.__proximas.pre_definido = null;"


def prova_assinante_que_quebra(pagina) -> None:
    pagina.evaluate("""() => import('/ponte.js').then((m) =>
        m.assinar('gravador', () => { throw new Error('assinante quebrado'); }))""")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    pagina.click("#ir-gravador")
    pagina.wait_for_selector(".grav-gravando:not([hidden])", timeout=3000)
    pagina.evaluate("() => window.__empurrar({ duracao_s: 2000 })")
    conferir(texto(pagina, ".grav-faixa__tempo") == "00:33:20",
             "um assinante que quebra não para a faixa do Gravador")


prova_assinante_que_quebra.antes = GRAVANDO


def prova_mutar_duas_vezes(pagina) -> None:
    pagina.evaluate("() => { window.__atrasoPorOp = { mutar: 300 }; }")
    pagina.click(".grav-faixa__acoes >> text=Mutar")
    pagina.click(".grav-faixa__acoes button:nth-child(3)", force=True)
    pagina.wait_for_timeout(500)
    conferir(len(pedidos(pagina, "mutar")) == 1, f"dois cliques rápidos mandam um mutar só ({len(pedidos(pagina, 'mutar'))})")
    conferir(not pagina.is_disabled(".grav-faixa__acoes button:nth-child(3)"), "e o botão volta")


prova_mutar_duas_vezes.antes = GRAVANDO


def prova_erro_do_vinculo_some(pagina) -> None:
    pagina.wait_for_timeout(200)
    pagina.evaluate("() => { window.__falhar = { 'salvar-reuniao': 'disco cheio' }; }")
    for projeto in ["Agente de Crédito", "Agentes"]:
        pagina.click(".grav-faixa .grav-vinculo")
        pagina.wait_for_selector(".popover .grav-vinculo__form", timeout=2000)
        pagina.fill("#grav-faixa-projeto", projeto)
        pagina.click(".popover >> text=Usar")
        pagina.wait_for_timeout(100)
        if projeto == "Agente de Crédito":
            conferir("disco cheio" in texto(pagina, ".grav-gravando"), "a falha de guardar o cliente aparece")
    conferir("disco cheio" not in texto(pagina, ".grav-gravando"), "e some quando guardar dá certo")


prova_erro_do_vinculo_some.antes = GRAVANDO


def prova_bandeirinha(pagina) -> None:
    legenda(pagina, 1838, " Precisamos alinhar", "", True)
    pagina.click(".grav-faixa__acoes >> text=Marcar momento")
    conferir(pagina.locator(".grav-faixa__acoes button:first-child svg use[href='#i-marca']").count() == 1,
             "Marcar momento tem a bandeirinha")
    conferir(pagina.locator(".fala__momento svg use[href='#i-marca']").count() == 1,
             "e o \"momento marcado\" também")


prova_bandeirinha.antes = GRAVANDO

# ─────────────────────────── a onda 2 (1B): as notas ficam com a tela

QUATRO_FALAS = [(1752, " a gente pode usar o mesmo padrão do app de cobrança", False),
                (1780, " pode ser, mas lá o público é outro", True),
                (1838, " uma coisa que preocupa é o volume no primeiro dia", False),
                (1851, " a gente espera uns dois mil acessos", True)]


def caixa(pagina, seletor: str) -> dict | None:
    return pagina.evaluate("""(s) => { const e = document.querySelector(s); if (!e) return null;
        const r = e.getBoundingClientRect();
        return { left: r.left, right: r.right, top: r.top, bottom: r.bottom, width: r.width, height: r.height }; }""",
                           seletor)


def prova_notas_em_primeiro(pagina) -> None:
    for t, novo, dono in QUATRO_FALAS:
        legenda(pagina, t, novo, "", dono)
    falas = pagina.eval_on_selector_all(".grav-legenda__fala:not([hidden])", "els => els.map((e) => e.textContent)")
    conferir(pagina.is_visible(".grav-legenda") and falas == [
        "Você · pode ser, mas lá o público é outro",
        "Outros · uma coisa que preocupa é o volume no primeiro dia",
        "Você · a gente espera uns dois mil acessos"],
        f"a faixa da legenda mostra as três últimas falas, a mais recente por último ({falas})")
    # (a) a faixa de controle numa linha só: relógio, medidores e botões lado a
    # lado, e o Capturar tela só com o ícone — com o nome no aria-label.
    tempo, medidores, acoes = (caixa(pagina, s) for s in
                               (".grav-faixa__tempo", ".grav-faixa__medidores", ".grav-faixa__acoes"))
    numa_linha = all(c["top"] < tempo["bottom"] and c["bottom"] > tempo["top"] for c in (medidores, acoes))
    rotulo_captura = caixa(pagina, ".grav-capturar .grav-rotulo-largo")
    conferir(numa_linha and rotulo_captura["width"] <= 1
             and pagina.get_attribute(".grav-capturar", "aria-label") == "Capturar tela",
             f"a faixa de controle numa linha, o Capturar tela só com o ícone "
             f"(faixa {caixa(pagina, '.grav-faixa')['height']:.0f} px de altura)")
    # O título e o vínculo com largura: é o vínculo que se confere gravando. O
    # "N convidados" vai para o title do título, e o Marcar momento diz "Marcar".
    pagina.wait_for_timeout(200)
    info = caixa(pagina, ".grav-faixa__info")
    chip = pagina.evaluate("""() => { const e = document.querySelector('.grav-faixa .grav-vinculo__texto');
        return [e.textContent, e.scrollWidth <= e.clientWidth]; }""")
    conferir(info["width"] >= 240 and chip == ["Algar › Agentes", True],
             f"o título e o vínculo com pelo menos 240 px, e o chip inteiro ({info['width']:.0f}, {chip})")
    conferir(pagina.locator(".grav-faixa__convidados").count() == 0
             and pagina.get_attribute(".grav-faixa__titulo", "title") == "Comunicação Beegol + App · 3 convidados",
             "os convidados vão para o title do título, e não há elemento deles na faixa")
    conferir(caixa(pagina, ".grav-marcar .grav-rotulo-largo")["width"] <= 1
             and pagina.get_attribute(".grav-marcar", "aria-label") == "Marcar momento",
             "o Marcar momento diz só \"Marcar\", com o nome inteiro no aria-label")
    # (b) a faixa da legenda e a fileira das abas, mais baixas.
    faixa_legenda = caixa(pagina, ".grav-legenda")
    abas = caixa(pagina, ".grav-abas__lista")
    conferir(faixa_legenda["height"] <= 70 and abas["height"] <= 35,
             f"a faixa da legenda até 70 px e as abas até 35 px "
             f"({faixa_legenda['height']:.0f}, {abas['height']:.0f})")
    # (c) o campo das notas logo abaixo, e com altura.
    campo = caixa(pagina, ".notas__texto")
    conferir(campo["top"] <= 320 and campo["height"] >= 220,
             f"o campo das notas começa até 320 px do topo e tem pelo menos 220 px "
             f"(top {campo['top']:.0f}, altura {campo['height']:.0f})")
    # (d) o rodapé das notas dentro da janela, sem rolar.
    rodape = caixa(pagina, ".grav-abas__dica")
    conferir(rodape["bottom"] <= 610, f"o rodapé das notas dentro dos 610 px (fundo {rodape['bottom']:.0f})")
    conferir(not pagina.is_visible(".aovivo"), "o painel da legenda nasce fechado")
    pagina.click(".grav-legenda >> text=Ver a legenda ›")
    aovivo = caixa(pagina, ".aovivo")
    campo = caixa(pagina, ".notas__texto")
    conferir(pagina.is_visible(".aovivo") and aovivo["left"] > campo["right"],
             f"\"Ver a legenda ›\" abre o painel à direita das notas ({aovivo['left']:.0f} > {campo['right']:.0f})")
    pagina.click(".aovivo >> text=Fechar")
    conferir(not pagina.is_visible(".aovivo"), "e o Fechar dele o fecha de novo")
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "sem rolagem lateral")


CORPO_NO_FIM = """() => { const c = document.querySelector('.aovivo .aovivo__corpo');
    return [Math.round(c.scrollHeight - c.scrollTop - c.clientHeight), c.scrollHeight,
            document.querySelector('.aovivo__seguindo').checkVisibility()]; }"""


def prova_legenda_abre_no_fim(pagina) -> None:
    for i in range(60):
        legenda(pagina, 100 + i * 20, f" fala número {i}, com texto bastante para ocupar a linha inteira", "", i % 2 == 0)
    pagina.click(".grav-legenda >> text=Ver a legenda ›")
    pagina.wait_for_timeout(200)
    resto, altura, seguindo = pagina.evaluate(CORPO_NO_FIM)
    conferir(altura > 1000 and resto < 40 and seguindo,
             f"o painel abre no fim da reunião, seguindo a fala (faltam {resto} de {altura} px)")
    pagina.click(".aovivo >> text=Fechar")
    for i in range(60, 80):
        legenda(pagina, 100 + i * 20, f" fala número {i}, que chegou com o painel fechado", "", i % 2 == 0)
    pagina.click(".grav-legenda >> text=Ver a legenda ›")
    pagina.wait_for_timeout(200)
    resto, altura, seguindo = pagina.evaluate(CORPO_NO_FIM)
    conferir(resto < 40 and seguindo and "fala número 79" in texto(pagina, ".aovivo .fala:last-of-type"),
             f"e, fechado e aberto de novo, volta no fim, com o que chegou nesse meio tempo (faltam {resto} de {altura} px)")


prova_legenda_abre_no_fim.janela = (945, 610)
prova_legenda_abre_no_fim.antes = GRAVANDO


def prova_momentos_ao_lado_das_notas(pagina) -> None:
    pagina.fill(".notas__texto", "abertura da reunião\n[00:00:12] Carol confirma o ambiente\n"
                "[00:00:30] pico de dois mil corretores")
    rotulo = texto(pagina, ".notas__momentos-rotulo")
    conferir(rotulo == "Momentos · 2", f"a coluna diz quantos momentos ({rotulo!r})")
    campo = caixa(pagina, ".notas__texto")
    coluna = caixa(pagina, ".notas__momentos")
    conferir(pagina.is_visible(".notas__momentos") and coluna["left"] >= campo["right"]
             and coluna["top"] < campo["bottom"],
             f"ao lado do campo ({coluna['left']:.0f} >= {campo['right']:.0f})")
    pagina.locator(".notas__momento").nth(1).click()
    selecao = pagina.evaluate("""() => { const c = document.querySelector('.notas__texto');
        return [c.selectionStart, c.selectionEnd, document.activeElement === c]; }""")
    inicio = len("abertura da reunião\n[00:00:12] Carol confirma o ambiente\n")
    conferir(selecao == [inicio, inicio, True],
             f"clicar no segundo põe o cursor no começo da segunda linha marcada ({selecao}, esperado {inicio})")
    # No fim do texto: no começo de uma linha marcada, a marca nova a dividiria.
    pagina.keyboard.press("Control+End")
    pagina.click(".grav-faixa__acoes >> text=Marcar momento")
    conferir(texto(pagina, ".notas__momentos-rotulo") == "Momentos · 3",
             "e a linha que o Marcar momento põe entra na coluna")


def prova_sem_legenda_notas_largas(pagina) -> None:
    pagina.wait_for_timeout(200)
    conferir(not pagina.is_visible(".grav-legenda"), "sem legenda, a faixa da legenda não aparece")
    linha = texto(pagina, ".grav-sem-legenda")
    conferir(pagina.is_visible(".grav-sem-legenda")
             and linha == "Sem legenda nesta gravação: nem a legenda nem a prévia em blocos estão ligadas"
                          " em Ajustes › Transcrição · Abrir Ajustes › Gravador",
             f"no lugar dela, uma linha discreta, com o motivo por extenso ({linha!r})")
    # O motivo é longo: corta com reticência, e a linha continua uma só.
    motivo = pagina.evaluate("""() => { const e = document.querySelector('.grav-sem-legenda__texto');
        return { corta: e.scrollWidth > e.clientWidth, estilo: getComputedStyle(e).textOverflow }; }""")
    link = caixa(pagina, ".grav-sem-legenda .aa-btn")
    rotulo = caixa(pagina, ".grav-sem-legenda__texto")
    conferir(abs(link["top"] - rotulo["top"]) < 8 and motivo["estilo"] == "ellipsis",
             f"numa linha só, com reticência se não couber ({motivo}, {rotulo['top']:.0f} × {link['top']:.0f})")
    campo = caixa(pagina, ".notas__texto")
    grade = caixa(pagina, ".grav-grade")
    conferir(abs(campo["width"] - grade["width"]) <= 40,
             f"e as notas ficam com a largura toda ({campo['width']:.0f} × {grade['width']:.0f})")


for _p in (prova_notas_em_primeiro, prova_momentos_ao_lado_das_notas, prova_sem_legenda_notas_largas):
    _p.janela = (945, 610)
    _p.antes = GRAVANDO
prova_sem_legenda_notas_largas.antes = GRAVANDO + """
window.__aovivo = { aovivo_modo: "nada", aovivo_ate: [], perguntar_impedimento: "desligado",
  aovivo_impedimento: "nem a legenda nem a prévia em blocos estão ligadas em Ajustes › Transcrição." };
"""

PROVAS = [prova_monta, prova_notas_em_primeiro, prova_legenda_abre_no_fim, prova_momentos_ao_lado_das_notas, prova_sem_legenda_notas_largas, prova_gravar_sem_so_quando_e_verdade, prova_gravar_sem_quando_nada_rotula,
          prova_assinante_que_quebra, prova_mutar_duas_vezes, prova_erro_do_vinculo_some, prova_bandeirinha, prova_janela_estreita_antes, prova_janela_estreita_gravando, prova_chip_nas_outras_telas, prova_sem_legenda, prova_vinculo_durante_a_gravacao, prova_mudo_na_faixa, prova_dispositivo_caiu, prova_gravando_faixa_e_grade, prova_gravando_nao_rouba_foco,
          prova_gravando_marcar_momento, prova_legenda_quebra_na_pausa, prova_antes_heroi, prova_antes_agenda,
          prova_antes_gravar_esta, prova_antes_sem_agenda, prova_antes_ultima_gravacao,
          prova_antes_transcrever, prova_resto_embaixo]


# A cena da prancha grav-gravando.png, para a foto.
CENA = [
    (1752, " A gente pode usar o mesmo padrão do app de cobrança, que o jurídico já aprovou.", False),
    (1780, " Pode ser, mas lá o público é outro. Aqui o agente fala direto com o cliente final.", True),
    (1838, " Precisamos alinhar o tom de comunicação antes de seguir para o próximo desenho.", True),
    (1851, " eu vou consolidar as referências e compartilhar uma proposta ainda esta semana", False),
    (1862, " aí a gente valida com o Rafael antes de fechar", False),
    (1870, " concordo e o jurídico precisa ver os textos de cobrança antes", False),
]
TRANSCREVENDO = """
window.__transcricoes = { atual: { gravacao: window.__gravacoes[0].caminho, tarefa: "transcricao",
  nome: "Reunião de lideranças", etapa: "asr", fracao: 0.46, texto: "transcrevendo" }, ultimo: null };
"""


prova_antes_ultima_gravacao.antes = TRANSCREVENDO


def cena_gravando(pagina) -> None:
    for t, novo, dono in CENA:
        legenda(pagina, t, novo, "", dono)
        if t == 1838:
            pagina.click(".grav-faixa__acoes >> text=Marcar momento")
    legenda(pagina, 1884, "", "Também vale validar quais mensagens funcionam melhor com o cliente e aí a gente fecha…", True)
    pagina.evaluate("() => window.__empurrar({ duracao_s: 1884 })")
    pagina.fill(".notas__texto", "Definir o tom da comunicação com o cliente antes do novo desenho.\n\n"
                "[00:30:38] Carol compartilha as referências até sexta.\n\nJurídico revisa os textos de cobrança.")
    pagina.locator(".notas__texto").blur()
    pagina.wait_for_timeout(1000)


def fotografar(navegador, porta: int, pasta: Path) -> None:
    pasta.mkdir(parents=True, exist_ok=True)
    for tema in ["escuro", "claro"]:
        for largura, altura in [(1280, 800), (900, 800)]:
            sufixo = f"{tema}" + ("" if largura == 1280 else f"-{largura}")
            pagina, _ = abrir(navegador, porta, largura, altura, tema=tema, antes=TRANSCREVENDO)
            pagina.screenshot(path=str(pasta / f"gravador-antes-{sufixo}.png"))
            pagina.close()
            pagina, _ = abrir(navegador, porta, largura, altura, tema=tema, antes=GRAVANDO)
            cena_gravando(pagina)
            pagina.screenshot(path=str(pasta / f"gravador-gravando-{sufixo}.png"))
            pagina.close()
    # A janela que se prova (945×610): com a legenda em faixa, com ela aberta ao
    # lado das notas, e sem legenda.
    pagina, _ = abrir(navegador, porta, 945, 610, antes=GRAVANDO)
    cena_gravando(pagina)
    pagina.screenshot(path=str(pasta / "gravador-gravando-945.png"))
    pagina.click(".grav-legenda >> text=Ver a legenda ›")
    pagina.wait_for_timeout(200)
    pagina.screenshot(path=str(pasta / "gravador-legenda-aberta-945.png"))
    pagina.close()
    pagina, _ = abrir(navegador, porta, 945, 610, antes=prova_sem_legenda.antes)
    pagina.wait_for_timeout(200)
    pagina.screenshot(path=str(pasta / "gravador-sem-legenda-945.png"))
    pagina.close()


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--fotos", type=Path, help="pasta onde deixar as fotos das telas")
    ap.add_argument("--so", help="só estas provas, separadas por vírgula")
    args = ap.parse_args()
    provas = PROVAS
    if args.so:
        pedidas = set(args.so.split(","))
        provas = [p for p in PROVAS if p.__name__ in pedidas]
        if len(provas) != len(pedidas):
            print(f"prova desconhecida: {sorted(pedidas - {p.__name__ for p in PROVAS})}", file=sys.stderr)
            return 2

    try:
        from playwright.sync_api import sync_playwright
    except ImportError:
        print("falta o playwright: uv run --with playwright python tools/provar_gravador.py", file=sys.stderr)
        return 2

    socketserver.TCPServer.allow_reuse_address = True
    with socketserver.TCPServer(("127.0.0.1", 0), Servidor) as srv:
        porta = srv.server_address[1]
        threading.Thread(target=srv.serve_forever, daemon=True).start()
        with sync_playwright() as pw:
            navegador = pw.chromium.launch(executable_path=os.environ.get("PROVA_CHROMIUM") or None)
            for prova in provas:
                print(f"── {prova.__name__}")
                largura, altura = getattr(prova, "janela", (1280, 800))
                pagina, erros = abrir(navegador, porta, largura, altura,
                                      antes=getattr(prova, "antes", None),
                                      hash_=getattr(prova, "hash", "gravador"))
                try:
                    prova(pagina)
                except Exception as e:  # noqa: BLE001 — qualquer estouro é falha da prova
                    conferir(False, f"{prova.__name__} estourou: {str(e).splitlines()[0]}")
                conferir(not erros, f"sem erro de JavaScript {erros[:2] if erros else ''}")
                pagina.close()
            if args.fotos:
                fotografar(navegador, porta, args.fotos)
            navegador.close()
        srv.shutdown()

    if falhas:
        print(f"\n{len(falhas)} falha(s).", file=sys.stderr)
        return 1
    print("\ntudo certo.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
