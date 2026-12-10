#!/usr/bin/env python3
"""Prova a tela de Reuniões num Chromium de verdade.

**Por que existe.** Um filtro que esconde uma reunião não dá erro nenhum: a
lista só fica menor. E redesenhar a barra de busca a cada tecla tira o cursor
de quem digita — o F-2 de docs/FASE7-FRONTEND.md, que só aparece rodando.

Monta o app inteiro com uma ponte falsa, no molde de
tools/provar_painel_ao_vivo.py, e confere o que a tela promete
(docs/superpowers/specs/2026-09-23-ui-ux.md §3.3). Cada prova abre uma página
nova: os critérios moram no módulo, e uma prova não pode herdar os da outra.

Uso::

    uv run --with playwright python tools/provar_reunioes.py [--fotos PASTA]
"""

from __future__ import annotations

import argparse
import http.server
import os
import socketserver
import sys
import threading
from datetime import date, timedelta
from pathlib import Path

RAIZ = Path(__file__).resolve().parent.parent
WEB = RAIZ / "app-net" / "App" / "web"
DS = RAIZ / "assets" / "ds"

# A ponte falsa. As datas nascem de "hoje", porque a lista agrupa por "Hoje" e
# "Ontem" — com datas fixas, a prova quebraria no dia seguinte.
PONTE_FALSA = r"""
(() => {
  const agora = new Date();
  const p = (n) => String(n).padStart(2, "0");
  const nome = (dias, h, m) => {
    const d = new Date(agora.getFullYear(), agora.getMonth(), agora.getDate() - dias);
    return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}_${p(h)}-${p(m)}-00`;
  };
  const G = (n, extra) => Object.assign({
    nome: n, caminho: "C:\\Rec\\" + n, duracao_s: 1800, titulo: null, convidados: 0,
    transcrita: true, cliente: null, projeto: null, com_notas: false, avisos: [],
    tem_ata: false, ata_velha: false, pendencias: 0, pendencias_inicio: [],
    resumo: null, nomes: [], notas_inicio: null,
  }, extra);

  // Na ordem do núcleo: nome da pasta, decrescente — o "reuniao-…" vem primeiro.
  const gravacoes = [
    G("reuniao-importada", { titulo: "Reunião importada", duracao_s: 600 }),
    G(nome(0, 11, 2), { titulo: "Reunião de lideranças", cliente: "Beegol (interno)",
                        projeto: "Gestão", convidados: 9, nomes: ["Heitor Lima"] }),
    G(nome(0, 10, 30), { titulo: "Semanal — Beegol · Uberlândia", transcrita: false, convidados: 6 }),
    G(nome(0, 9, 0), { titulo: "Sherlock Diário — Status e Ações", cliente: "Vivo", projeto: "Sherlock" }),
    G(nome(6, 13, 59), { titulo: "Comunicação Beegol + App", cliente: "Algar", projeto: "Agentes",
      convidados: 7, nomes: ["Carol Souza", "Rafael Prado"], tem_ata: true, pendencias: 3,
      resumo: "O tom da comunicação passa a ser separado por canal.",
      pendencias_inicio: ["Consolidar as referências — Carol — sexta",
                          "Marcar a validação — André — [prazo a definir]",
                          "Revisar os textos de cobrança — Jurídico — [prazo a definir]"],
      notas_inicio: "Definir o tom antes do novo desenho." }),
    G(nome(6, 8, 59), { titulo: "Pedido Sugerido — alinhamento", cliente: "Coca-Cola — CCIL",
                        projeto: "Pedido Sugerido", tem_ata: true, ata_velha: true }),
    G(nome(7, 15, 29), { titulo: "Agente de Crédito — kickoff", cliente: "Algar",
                         projeto: "Agente de Crédito", tem_ata: true }),
    G(nome(7, 10, 30), { avisos: ["O microfone não teve áudio nenhum."] }),
    G(nome(45, 14, 0), { titulo: "Planejamento trimestral", cliente: "Beegol (interno)", projeto: "App" }),
  ];

  // Só com `window.__extras` (a prova pede com `.extras = True`): as provas de
  // contagem da lista contam as gravações de cima, e estas não podem entrar.
  // Servem ao botão principal e aos selos: um rascunho com itens que pedem
  // atenção, e notas com dois momentos marcados.
  if (window.__extras) gravacoes.push(
    G(nome(3, 9, 15), { titulo: "Revisão do orçamento", cliente: "Vivo", projeto: "Orçamento",
                        tem_ata: true, ata_estado: "rascunho" }),
    G(nome(3, 8, 10), { titulo: "Notas marcadas", com_notas: true }),
    G(nome(3, 7, 5), { titulo: "Ata de fora" }),
    G(nome(3, 6, 40), { titulo: "Ata conferida", cliente: "Vivo", projeto: "Orçamento",
                        tem_ata: true, ata_estado: "conferida" }));

  const transcricao = JSON.stringify({ language: "pt", segments: [
    { start: 0, end: 4, text: " Bom dia.", speaker: "André" },
    { start: 4, end: 9, text: " Vamos começar.", speaker: "Carol" },
  ] });
  const ata = "# Ata — Comunicação Beegol + App\n\n## Resumo\n\nO tom passa a ser separado por canal.\n\n"
            + "## Pendências\n\n- [ ] Consolidar as referências — **Carol** — sexta\n";

  const fala = (falante, inicio, texto) => ({ falante, inicio, texto });
  const item = (id, tipo, texto, avisos, extra) => Object.assign({
    id, tipo, tema: "Geral", texto, lado: "", responsavel: "", prazo: "", revisao: "a_conferir",
    avisos: avisos.map((t) => ({ texto: t })), falas: [] }, extra);
  // Os sete da prancha 3B: a abertura, dois resolvidos, três pendentes (um já
  // retirado, no meio), e um a confirmar. Pedem atenção a abertura, os dois
  // pendentes com aviso e o a confirmar.
  const CONFERENCIA = { estado: "rascunho", escrita_por: "modelo",
    abertura: "Segue o que combinamos na revisão do orçamento.", itens: [
    item("r1", "resolvido", "O orçamento fecha em março.", [],
         { falas: [fala("André", 12, "Então o orçamento fecha em março.")] }),
    item("r2", "resolvido", "O fornecedor novo entra em abril.", [],
         { falas: [fala("Carol", 40, "Abril, com o fornecedor novo.")] }),
    item("p1", "pendente", "Revisar o teto de gastos.", ["Não há fala que cite o teto."],
         { lado: "nosso", responsavel: "André", falas: [fala("André", 75, "Eu reviso isso.")] }),
    item("p2", "pendente", "Mandar a planilha antiga.", [], { revisao: "retirado" }),
    item("p3", "pendente", "Marcar a validação.", ["O prazo não aparece na fala."],
         { lado: "cliente", prazo: "sexta", falas: [fala("Carol", 98, "A gente marca a validação.")] }),
    item("a1", "a_confirmar", "Cortar 10% do marketing.", [], { motivo: "Ninguém do cliente concordou." }),
  ] };
  const CONFERIDA = { estado: "conferida", escrita_por: "modelo", abertura: "", concluida_em: "2026-12-01T10:00:00-03:00",
    itens: [item("c1", "resolvido", "O piloto segue em Campinas.", [], { revisao: "aprovado" })] };
  // A op "conferencia" do núcleo, no mínimo que a tela usa: muda o registro e
  // devolve a resposta inteira, como RevisaoDaAta faz.
  const mudarConferencia = (c, m) => {
    const i = c.itens.find((x) => x.id === m.item);
    switch (m.acao) {
      case "aprovar": i.revisao = "aprovado"; break;
      case "tirar": i.revisao = "retirado"; break;
      case "repor": i.revisao = "a_conferir"; break;
      case "aprovar-abertura": c.abertura_revisao = "aprovado"; break;
      case "corrigir": Object.assign(i, { tipo: m.tipo, texto: m.texto, revisao: "corrigido" }); break;
      case "adicionar": c.itens.push(item(`n${c.itens.length + 1}`, m.tipo, m.texto, [],
                                          { origem: "manual", revisao: "aprovado" })); break;
      case "cabecalho": if ("abertura" in m) c.abertura = m.abertura; break;
      case "concluir": c.estado = "conferida"; c.concluida_em = new Date().toISOString(); break;
    }
    return { ata, ata_velha: false, conferencia: c };
  };
  window.__notasPorGravacao = { ["C:\\Rec\\" + nome(3, 8, 10)]: "abertura\n[00:12:40] primeiro\n[00:21:15] segundo" };

  const responder = (q) => {
    // Uma prova de outra tela (tools/provar_ajustes.py) responde antes, com o
    // estado dela; o que ela não responder cai no de sempre.
    const daProva = window.__responder && window.__responder(q);
    if (daProva) return daProva;
    switch (q.op) {
      case "gravacoes": return { gravacoes };
      case "transcricoes": return { transcricoes: { atual: null, ultimo: null } };
      case "catalogo": return { catalogo: [{ pacote: { id: "large-v3", nome: "Large v3", familia: "asr" },
                                             estado: "instalado", em_uso: true }], diarizadores: [] };
      // Com `window.__atualizacao` (a prova pede com `.antes`), saiu versão nova.
      // Como o núcleo (Atualizacao.ProcurarAsync): com o aviso desligado na
      // config, ele nem procura, e diz `desligado`.
      case "atualizacao": return { atualizacao: (window.__config ?? {}).avisar_de_atualizacao === false
        ? { desligado: true, versao_instalada: "0.7.1" }
        : (window.__atualizacao ?? { nova: null, versao_instalada: "0.7.1" }) };
      // O aviso da véspera (Ponte.cs, BriefingPendente): só quando a prova o
      // pede com `window.__briefing`; senão, nenhum, como num dia sem reunião.
      case "briefing-pendente": return window.__briefing ? { briefing_pendente: window.__briefing } : {};
      case "config": return { config: window.__config ?? {} };
      case "transcricao": return { transcricao: window.__transcricao ?? transcricao };
      case "reuniao": return window.__vinculo ?? { cliente: "", projeto: "" };
      case "legenda-gravada": return { legenda_gravada: [] };
      case "clientes": return { clientes: {} };
      // Um projeto sem nada ainda: o bastante para a página desenhar e a prova
      // olhar a barra.
      case "projeto": return { painel: { itens: [], series: [], perdidas: [], nao_conferidas: [], vai_ate: null },
                               estado_proposto: null };
      // Por projeto quando a prova pede (window.__prefsPorProjeto), senão o
      // valor único de sempre — as provas antigas não sabem de projeto.
      case "prefs": return { prefs: window.__prefsPorProjeto
        ? (window.__prefsPorProjeto[`${q.cliente}::${q.projeto}`] ?? null)
        : (window.__prefs ?? null) };
      // Os termos que o núcleo tira das notas (Ponte.cs, "notas"): só quando a
      // prova os pede com `window.__termosDasNotas`.
      case "notas": return { notas: (window.__notasPorGravacao && window.__notasPorGravacao[q.gravacao])
        ?? window.__notas ?? "", termos: window.__termosDasNotas ?? [] };
      case "modelos-de-ata": return { tipos: [{ id: "geral", nome: "Reunião geral" }] };
      case "ata": if (q.gravacao.includes("Rec\\" + nome(3, 9, 15))) return { ata, ata_velha: false, conferencia: CONFERENCIA };
        if (q.gravacao.includes("Rec\\" + nome(3, 6, 40))) return { ata, ata_velha: false, conferencia: CONFERIDA };
        return window.__atas[q.gravacao] ? { ata: window.__atas[q.gravacao], ata_velha: false }
        : q.gravacao.includes("13-59") ? { ata, ata_velha: false } : { ata: null };
      case "conferencia": return mudarConferencia(
        q.gravacao.includes("Rec\\" + nome(3, 6, 40)) ? CONFERIDA : CONFERENCIA, q.mudanca);
      case "abrir-no-email": return { para: ["ana@vivo.com.br"], fora: [] };
      // Uma pendência do projeto que a ata não citou: é o que o fim da
      // sequência mostra antes de concluir.
      case "sugestoes-da-conferencia": return q.gravacao.includes("Rec\\" + nome(3, 9, 15))
        ? { sugestoes_da_conferencia: { sugestoes: [], abertos: [{ ref: "2026-11-20_09-00-00#p9", tipo: "pendencia",
            texto: "Enviar a base de novembro", lado: "cliente", nasceu_em: "2026-11-20" }] } }
        : {};
      default: return {};
    }
  };

  window.chrome = { webview: {
    _ouvintes: [],
    addEventListener(_, f) { this._ouvintes.push(f); },
    postMessage(cru) {
      const q = JSON.parse(cru);
      window.__pedidos.push(q);
      const r = Object.assign({ id: q.id }, responder(q));
      // Atraso por operação, só quando a prova pede — é a janela em que uma
      // corrida entre duas respostas fica visível.
      const atraso = (window.__atrasoPorOp && window.__atrasoPorOp[q.op]) || 0;
      setTimeout(() => { for (const f of this._ouvintes) f({ data: JSON.stringify(r) }); }, atraso);
    },
  } };
  window.__pedidos = [];
  // O Chromium sem janela não toca o mix (o endereço gravacoes.local não
  // existe aqui). A prova quer saber o que se pediu para tocar: de onde, e a
  // partir de quando. Os eventos são os que o <audio> de verdade dispara.
  HTMLMediaElement.prototype.play = function () {
    window.__tocou = { src: this.getAttribute("src"), t: this.currentTime };
    this.dispatchEvent(new Event("play"));
    return Promise.resolve();
  };
  HTMLMediaElement.prototype.pause = function () { this.dispatchEvent(new Event("pause")); };
  window.__gravacoes = gravacoes;
  window.__atas = {};
  window.__emitir = (ev) => {
    for (const f of window.chrome.webview._ouvintes)
      f({ data: JSON.stringify(Object.assign({ id: 0 }, ev)) });
  };
})();
"""

# Acha uma linha pelo começo do título e a guarda em window.__linha, para
# conferir depois se ela é o MESMO nó — é assim que se prova que a lista não
# foi redesenhada.
LINHA_POR_TITULO = """(inicio) => {
  const l = [...document.querySelectorAll('.reuniao-linha')]
    .find((b) => b.querySelector('.reuniao-linha__titulo').textContent.startsWith(inicio));
  window.__linha = l || null;
  return Boolean(l);
}"""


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
          relogio: str | None = None, extras: bool = False, antes: str | None = None):
    pagina = navegador.new_page(viewport={"width": largura, "height": altura})
    erros: list[str] = []
    pagina.on("pageerror", lambda e: erros.append(str(e)))
    # O relógio falso antes da ponte falsa: ela monta o acervo a partir de
    # "hoje", e instalado depois o acervo nasce da data de verdade.
    if relogio:
        pagina.clock.install(time=relogio)
    if extras:
        pagina.add_init_script("window.__extras = true;")
    # O que a página tem de achar já na subida — o briefing, a versão nova:
    # os dois são pedidos ao montar, e uma prova que os pusesse depois chegaria tarde.
    if antes:
        pagina.add_init_script(antes)
    pagina.add_init_script(PONTE_FALSA)
    # Antes da primeira pintura, como o núcleo faz ao servir a página. Trocar
    # depois fotografa os botões no meio da transição de cor do design system.
    if tema:
        pagina.add_init_script(
            "document.addEventListener('DOMContentLoaded', () => "
            f"document.documentElement.dataset.tema = '{tema}')")
    pagina.goto(f"http://127.0.0.1:{porta}/index.html", wait_until="load")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    return pagina, erros


def titulos(pagina) -> list[str]:
    return pagina.eval_on_selector_all(
        ".reuniao-linha__titulo", "els => els.map((e) => e.textContent)")


def linha_por_titulo(pagina, inicio: str) -> bool:
    return pagina.evaluate(LINHA_POR_TITULO, inicio)


def buscar(pagina, texto: str) -> None:
    """Digita letra por letra, como gente — é o que pega o cursor saindo do campo."""
    pagina.fill("#busca-reunioes", "")
    pagina.locator("#busca-reunioes").press_sequentially(texto)
    pagina.wait_for_timeout(50)


# ─────────────────────────────────────────────────────────────── as provas

SEM_ROLAGEM_LATERAL = """() => {
  const c = document.querySelector('.conteudo');
  return c.scrollWidth <= c.clientWidth && document.documentElement.scrollWidth <= innerWidth;
}"""


def prova_grupos(pagina) -> None:
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "a lista cabe na largura da janela, sem rolagem lateral")
    dias = pagina.eval_on_selector_all(".reunioes__dia", "els => els.map((e) => e.textContent)")
    conferir(dias[0].startswith("Hoje · "), f"o primeiro grupo é o de hoje ({dias[0]!r})")
    conferir(dias[-1] == "Sem data", f"o último grupo é 'Sem data' ({dias[-1]!r})")
    conferir(titulos(pagina)[-1] == "Reunião importada",
             "a gravação sem data vem no fim, embora o núcleo a mande primeiro")
    conferir(len(titulos(pagina)) == 9, "as nove gravações estão na lista")


def prova_busca(pagina) -> None:
    buscar(pagina, "credito")
    conferir(titulos(pagina) == ["Agente de Crédito — kickoff"], "'credito' acha 'Crédito'")
    ativo = pagina.evaluate("() => document.activeElement && document.activeElement.id")
    conferir(ativo == "busca-reunioes", f"o cursor ficou no campo enquanto se digitava ({ativo!r})")
    valor = pagina.input_value("#busca-reunioes")
    conferir(valor == "credito", f"as letras todas chegaram ao campo ({valor!r})")
    buscar(pagina, "algar rafael")
    conferir(titulos(pagina) == ["Comunicação Beegol + App"],
             "'algar rafael' casa cliente e convidado ao mesmo tempo")
    sub = pagina.text_content("#subtitulo")
    conferir(sub == "1 de 9 gravações", f"o subtítulo diz quantas sobraram ({sub!r})")


def prova_filtros(pagina) -> None:
    pagina.select_option("#filtro-cliente", "Algar")
    metas = pagina.eval_on_selector_all(".reuniao-linha__meta", "els => els.map((e) => e.textContent)")
    conferir(len(metas) == 2 and all(m.startswith("Algar") for m in metas),
             f"o filtro de cliente deixa só a Algar ({metas})")
    pagina.select_option("#filtro-cliente", "")
    pagina.select_option("#filtro-estado", "com-pendencias")
    conferir(titulos(pagina) == ["Comunicação Beegol + App"], "'Com itens na ata' deixa só a que tem item aberto")
    rotulo = pagina.eval_on_selector("#filtro-estado", "s => s.selectedOptions[0].textContent")
    conferir(rotulo == "Com itens na ata", f"e o filtro diz o que a linha diz ({rotulo!r})")
    pagina.select_option("#filtro-estado", "nao-transcrita")
    conferir(titulos(pagina) == ["Semanal — Beegol · Uberlândia"], "'Não transcritas' deixa só a não transcrita")
    pagina.select_option("#filtro-estado", "")


def abrir_data(pagina) -> None:
    pagina.click("#filtro-data")
    pagina.wait_for_selector(".popover .calendario", timeout=2000)


def dia_no_calendario(pagina, dia: date) -> None:
    """Leva o calendário aberto até o mês do dia, e clica nele."""
    alvo = f".popover .calendario__dia[data-dia='{dia.isoformat()}']"
    for _ in range(3):
        if pagina.locator(alvo).count():
            break
        pagina.click(".popover .calendario__anterior")
    pagina.click(alvo)
    pagina.wait_for_timeout(50)


# O acervo da ponte falsa, em dias antes de hoje — para contar o que cada
# período deve deixar, sem copiar a regra que se está provando.
DIAS_DO_ACERVO = [0, 0, 0, 6, 6, 7, 7, 45]


def prova_filtro_de_data(pagina) -> None:
    rotulo = lambda: pagina.text_content("#filtro-data").strip()  # noqa: E731
    conferir(rotulo() == "Qualquer data", f"sem filtro, o botão diz 'Qualquer data' ({rotulo()!r})")
    conferir(not pagina.is_visible("#filtro-data-limpar"), "e não oferece tirar o filtro")

    abrir_data(pagina)
    conferir(pagina.get_attribute("#filtro-data", "aria-expanded") == "true", "o botão diz que abriu")
    ha_seis_dias = date.today() - timedelta(days=6)
    dia_no_calendario(pagina, ha_seis_dias)
    conferir(titulos(pagina) == ["Comunicação Beegol + App", "Pedido Sugerido — alinhamento"],
             f"um dia escolhido no calendário deixa só as reuniões dele ({titulos(pagina)})")
    conferir(not pagina.is_visible(".popover"), "e o calendário fecha ao escolher")
    ativo = pagina.evaluate("() => document.activeElement.id")
    conferir(ativo == "filtro-data", f"com o foco de volta no botão ({ativo!r})")
    conferir(rotulo().startswith(f"{ha_seis_dias.day} de "), f"que diz o dia escolhido ({rotulo()!r})")
    conferir(pagina.is_visible("#filtro-data-limpar"), "e oferece tirar o filtro")
    pagina.click("#filtro-data-limpar")
    pagina.wait_for_timeout(50)
    conferir(len(titulos(pagina)) == 9 and rotulo() == "Qualquer data", "o ✕ tira o filtro de data")

    abrir_data(pagina)
    pagina.click(".popover .atalho >> text=Hoje")
    pagina.wait_for_timeout(50)
    conferir(len(titulos(pagina)) == DIAS_DO_ACERVO.count(0) and rotulo() == "Hoje",
             f"o atalho 'Hoje' deixa só as de hoje ({titulos(pagina)})")

    abrir_data(pagina)
    pagina.click(".popover >> text=uma semana")
    dia_no_calendario(pagina, ha_seis_dias)
    segunda = ha_seis_dias - timedelta(days=ha_seis_dias.weekday())
    na_semana = sum(1 for d in DIAS_DO_ACERVO
                    if segunda <= date.today() - timedelta(days=d) <= segunda + timedelta(days=6))
    conferir(len(titulos(pagina)) == na_semana,
             f"com 'uma semana', o dia escolhido filtra a semana dele, de segunda a domingo "
             f"({len(titulos(pagina))} de {na_semana})")
    conferir(rotulo().startswith("Semana de "), f"e o botão diz a semana ({rotulo()!r})")


def prova_calendario(pagina) -> None:
    hoje = date.today()
    abrir_data(pagina)
    dia = lambda d: f".popover .calendario__dia[data-dia='{d.isoformat()}']"  # noqa: E731
    conferir(pagina.get_attribute(dia(hoje), "aria-current") == "date", "hoje vem marcado")
    conferir("com gravação" in (pagina.get_attribute(dia(hoje), "aria-label") or ""),
             "e o dia com gravação diz isso, além do ponto")
    ontem = hoje - timedelta(days=1)
    if pagina.locator(dia(ontem)).count():
        conferir("com gravação" not in (pagina.get_attribute(dia(ontem), "aria-label") or ""),
                 "o dia sem gravação não diz que tem")
    focado = lambda: pagina.evaluate("() => document.activeElement.dataset.dia || document.activeElement.className")  # noqa: E731
    conferir(focado() == hoje.isoformat(), f"abrir leva o foco ao dia de hoje ({focado()!r})")
    pagina.keyboard.press("ArrowLeft")
    pagina.keyboard.press("ArrowUp")
    esperado = hoje - timedelta(days=8)
    conferir(focado() == esperado.isoformat(), f"as setas andam um dia e uma semana ({focado()!r})")
    pagina.keyboard.press("PageUp")
    ano, mes = (esperado.year, esperado.month - 1) if esperado.month > 1 else (esperado.year - 1, 12)
    import calendar
    esperado = date(ano, mes, min(esperado.day, calendar.monthrange(ano, mes)[1]))
    conferir(focado() == esperado.isoformat(), f"PageUp volta um mês, no mesmo dia ({focado()!r})")
    pagina.keyboard.press("Enter")
    pagina.wait_for_timeout(50)
    conferir(not pagina.is_visible(".popover") and pagina.text_content("#filtro-data").strip()
             .startswith(f"{esperado.day} de "), "Enter escolhe o dia")

    abrir_data(pagina)
    pagina.keyboard.press("Escape")
    conferir(not pagina.is_visible(".popover"), "Esc fecha o calendário")
    conferir(pagina.evaluate("() => document.activeElement.id") == "filtro-data", "e devolve o foco ao botão")
    abrir_data(pagina)
    pagina.mouse.click(5, 790)
    conferir(not pagina.is_visible(".popover"), "clicar fora fecha")
    abrir_data(pagina)
    pagina.keyboard.press("Tab")
    conferir(not pagina.is_visible(".popover"), "e sair dele com Tab também")



def prova_sem_resultado(pagina) -> None:
    buscar(pagina, "zzzz")
    conferir(pagina.is_visible(".reunioes__vazio"), "sem resultado, a tela diz isso")
    pagina.click(".reunioes__vazio button")
    pagina.wait_for_timeout(50)
    conferir(len(titulos(pagina)) == 9, "'Limpar filtros' devolve as nove")
    conferir(pagina.input_value("#busca-reunioes") == "", "e esvazia o campo de busca")


def prova_criterios_sobrevivem(pagina) -> None:
    pagina.select_option("#filtro-cliente", "Vivo")
    pagina.click(".reuniao-linha")
    pagina.click('.reunioes__painel >> text="Abrir"')
    pagina.wait_for_selector(".revisao", timeout=5000)
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    conferir(pagina.input_value("#filtro-cliente") == "Vivo", "o filtro voltou como estava")
    conferir(titulos(pagina) == ["Sherlock Diário — Status e Ações"], "e a lista voltou filtrada")
    conferir(pagina.get_attribute(".reuniao-linha", "aria-pressed") == "true",
             "e a mesma reunião continua escolhida")



def prova_painel(pagina) -> None:
    # A primeira da TELA: o núcleo manda a "Reunião importada" na frente, e ela
    # é desenhada no fim, em "Sem data".
    conferir(pagina.get_attribute(".reuniao-linha", "aria-pressed") == "true",
             "sem escolha anterior, a escolhida é a primeira linha da tela")
    conferir(pagina.text_content(".reunioes__painel-titulo") == "Reunião de lideranças",
             "e o painel fala dela")
    linha_por_titulo(pagina, "Sherlock")
    pagina.evaluate("() => window.__linha.click()")
    pagina.wait_for_timeout(50)
    conferir(pagina.evaluate("() => window.__linha.getAttribute('aria-pressed')") == "true",
             "o clique escolhe a linha, e não abre a reunião")
    conferir(pagina.text_content(".reunioes__painel-titulo") == "Sherlock Diário — Status e Ações",
             "o painel mostra a escolhida")
    for inicio, acao in [("Sherlock", "gerar-ata"), ("Semanal", "transcrever"),
                         ("Pedido Sugerido", "refazer-ata"), ("Comunicação", "abrir-ata")]:
        linha_por_titulo(pagina, inicio)
        pagina.evaluate("() => window.__linha.click()")
        pagina.wait_for_timeout(30)
        achada = pagina.get_attribute(".reunioes__painel [data-acao]", "data-acao")
        conferir(achada == acao, f"'{inicio}' oferece {acao} ({achada})")
    pendencias = pagina.eval_on_selector_all(".reunioes__pendencias li", "els => els.length")
    conferir(pendencias == 3, f"o painel mostra as três primeiras pendências ({pendencias})")
    linha_por_titulo(pagina, "Reunião de lideranças")
    pagina.evaluate("() => window.__linha.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }))")
    pagina.wait_for_selector(".revisao", timeout=5000)
    conferir(True, "o duplo clique abre a reunião")


def prova_transcricao_em_curso(pagina) -> None:
    linha_por_titulo(pagina, "Semanal")
    pagina.evaluate("() => window.__linha.click()")
    pagina.wait_for_timeout(30)
    pagina.evaluate("() => { window.__botao = document.querySelector('.reunioes__painel [data-acao]'); "
                    "window.__botao.focus(); }")
    caminho = pagina.evaluate("() => window.__linha.dataset.gravacao")
    em_curso = ("(c, f) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: "
                "{ gravacao: c, nome: 'x', tarefa: 'transcricao', etapa: 'asr', fracao: f, texto: '', "
                "comecou_em: '', terminou: false, erro: null, cancelada: false }, ultimo: null } })")
    pagina.evaluate(f"([c, f]) => ({em_curso})(c, f)", [caminho, 0.2])
    pagina.wait_for_timeout(30)
    conferir(pagina.evaluate("() => window.__linha.isConnected"), "a lista não foi redesenhada")
    conferir(pagina.evaluate("() => window.__linha.lastElementChild.textContent") == "Transcrevendo…",
             "a etiqueta passou a 'Transcrevendo…'")
    conferir(pagina.get_attribute(".reunioes__painel [data-acao]", "data-acao") == "acompanhar-transcricao",
             "o painel passou a oferecer acompanhar")
    pagina.evaluate("() => { window.__botao = document.querySelector('.reunioes__painel [data-acao]'); "
                    "window.__botao.focus(); }")
    pagina.evaluate(f"([c, f]) => ({em_curso})(c, f)", [caminho, 0.6])
    pagina.wait_for_timeout(30)
    conferir(pagina.evaluate("() => window.__botao.isConnected && document.activeElement === window.__botao"),
             "andamento sem mudança de estado não recria o botão, e o foco fica nele")
    # O núcleo escreveu o transcricao.json: a ponte falsa passa a dizer isso,
    # como o Listar diria.
    pagina.evaluate("(c) => { window.__gravacoes.find((g) => g.caminho === c).transcrita = true; }", caminho)
    pagina.evaluate("(c) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: null, ultimo: "
                    "{ gravacao: c, nome: 'x', tarefa: 'transcricao', etapa: 'montagem', fracao: 1, "
                    "texto: '', comecou_em: '', terminou: true, erro: null, cancelada: false } } })", caminho)
    pagina.wait_for_timeout(30)
    conferir(pagina.evaluate("() => window.__linha.lastElementChild.textContent") == "Sem ata",
             "terminada, a etiqueta diz 'Sem ata' sozinha")
    conferir(pagina.get_attribute(".reunioes__painel [data-acao]", "data-acao") == "gerar-ata",
             "e o painel passa a oferecer gerar a ata")


def prova_janela_estreita(pagina) -> None:
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "a 860 px a lista cabe, sem rolagem lateral")
    conferir(not pagina.is_visible(".reunioes__painel"), "em janela estreita o painel some")
    linha_por_titulo(pagina, "Reunião de lideranças")
    pagina.evaluate("() => window.__linha.click()")
    pagina.wait_for_selector(".revisao", timeout=5000)
    conferir(True, "e o clique abre a reunião direto")


prova_janela_estreita.janela = (860, 700)



def abrir_reuniao(pagina, inicio: str) -> None:
    """Abre a reunião cuja linha começa por `inicio`, pelo duplo clique da lista."""
    linha_por_titulo(pagina, inicio)
    pagina.evaluate("() => window.__linha.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }))")
    pagina.wait_for_selector(".barra [role='tab']", timeout=5000)


ABA_ESCOLHIDA = """() => {
  const a = document.querySelector(".barra [role='tab'][aria-selected='true']");
  return a ? a.dataset.aba : null;
}"""

# Um evento de fim de tarefa, como o núcleo empurra.
FIM_DE_TAREFA = ("([c, t]) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: null, ultimo: "
                 "{ gravacao: c, nome: 'x', tarefa: t, etapa: 'montagem', fracao: 1, texto: '', "
                 "comecou_em: '', terminou: true, erro: null, cancelada: false } } })")
TAREFA_EM_CURSO = ("([c, t, e]) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: "
                   "{ gravacao: c, nome: 'x', tarefa: t, etapa: e, fracao: 0.5, texto: 'lendo', "
                   "comecou_em: '', terminou: false, erro: null, cancelada: false }, ultimo: null } })")


def prova_ata_na_reuniao_pedida(pagina) -> None:
    linha_por_titulo(pagina, "Comunicação")
    pagina.evaluate("() => window.__linha.click()")
    pagina.click(".reunioes__painel [data-acao='abrir-ata']")
    pagina.wait_for_selector(".barra [role='tab']", timeout=5000)
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "ata", "'Abrir a ata' abre a reunião na aba Ata")
    foco = pagina.evaluate("() => document.activeElement && document.activeElement.dataset.aba")
    conferir(foco == "ata", f"com o foco na aba, e não num botão que um Enter dispararia ({foco!r})")
    conferir(pagina.evaluate(FOCO_A_VISTA), "e a aba com o foco está à vista, e não debaixo da barra do topo")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    conferir("tom passa a ser separado" in pagina.text_content("#painel-ata .ata__texto"),
             "e a ata daquela reunião está ali, aberta")


def prova_gerar_ata_na_reuniao_pedida(pagina) -> None:
    linha_por_titulo(pagina, "Sherlock")
    pagina.evaluate("() => window.__linha.click()")
    pagina.click(".reunioes__painel [data-acao='gerar-ata']")
    pagina.wait_for_selector("#painel-ata [data-acao='ata']", timeout=5000)
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "ata", "'Gerar a ata' abre a reunião na aba Ata")
    conferir(pagina.text_content("#painel-ata [data-acao='ata']") == "Gerar ata",
             "que oferece gerar, porque ainda não há ata")


def prova_reuniao_abas(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    abas = pagina.eval_on_selector_all(".barra [role='tab']", "els => els.map((e) => e.dataset.aba)")
    conferir(abas == ["transcricao", "ata", "notas"], f"a reunião tem as três abas ({abas})")
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "transcricao", "e abre na Transcrição")
    conferir(pagina.is_visible(".revisao"), "que é a revisão de sempre")
    em_cima = pagina.evaluate("""() => {
        const abas = document.querySelector("[role='tablist']").getBoundingClientRect();
        const painel = document.querySelector("#painel-transcricao").getBoundingClientRect();
        const barra = document.querySelector(".barra").getBoundingClientRect();
        return abas.bottom <= painel.top + 1 && abas.top >= barra.top && abas.bottom <= barra.bottom + 1;
    }""")
    conferir(em_cima, "as abas ficam na barra, em cima do conteúdo")
    conferir(pagina.text_content("#titulo") == "Comunicação Beegol + App", "a barra do topo diz a reunião")
    # A revisão não se remonta ao trocar de aba: ela guarda na memória nomes de
    # falante e edições que gravam com atraso.
    pagina.fill(".revisao input[type='search']", "começar")
    pagina.evaluate("() => { window.__revisao = document.querySelector('.revisao'); }")
    pagina.click(".barra [data-aba='notas']")
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "notas", "clicar em Notas troca de aba")
    conferir(pagina.is_visible("#painel-notas .notas"), "e mostra o bloco de notas")
    conferir(not pagina.is_visible(".revisao"), "a revisão fica escondida")
    pagina.click(".barra [data-aba='transcricao']")
    conferir(pagina.evaluate("() => window.__revisao === document.querySelector('.revisao') "
                             "&& window.__revisao.isConnected"),
             "voltar à Transcrição traz a MESMA revisão, sem remontar")
    conferir(pagina.input_value(".revisao input[type='search']") == "começar", "com a busca como estava")
    notas_na_revisao = pagina.eval_on_selector_all(
        ".revisao .ferramentas button", "els => els.filter((e) => e.textContent.trim() === 'Notas').length")
    conferir(notas_na_revisao == 0, "a revisão não tem mais o botão Notas: as notas são uma aba")


def prova_reuniao_teclado(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    pagina.focus(".barra [data-aba='transcricao']")
    pagina.keyboard.press("ArrowRight")
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "ata", "a seta para a direita vai à próxima aba")
    conferir(pagina.evaluate("() => document.activeElement.dataset.aba") == "ata", "e leva o foco junto")
    pagina.keyboard.press("End")
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "notas", "End vai à última")
    pagina.keyboard.press("ArrowRight")
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "transcricao", "e a seta dá a volta")
    paradas = pagina.eval_on_selector_all(".barra [role='tab']",
                                          "els => els.filter((e) => e.tabIndex === 0).length")
    conferir(paradas == 1, f"as abas são uma parada de Tab só ({paradas})")


MENU_DA_REUNIAO = '[aria-label="Mais ações da reunião"]'
ITENS_DO_MENU = """() => [...document.querySelectorAll('.popover .menu-acoes > *')]
  .map((e) => e.tagName === 'HR' ? '-' : e.textContent.trim())"""


def pedidos(pagina, op: str) -> list:
    return pagina.evaluate("(op) => window.__pedidos.filter((q) => q.op === op)", op)


def prova_reuniao_cabe_em_945(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    pagina.evaluate("() => { document.getElementById('titulo').textContent = 'A' + ' reunião de título muito longo'.repeat(3); }")
    t = pagina.evaluate("""() => {
        const el = document.getElementById('titulo');
        const cs = getComputedStyle(el);
        return { alto: el.offsetHeight, linha: parseFloat(cs.lineHeight) || parseFloat(cs.fontSize) * 1.2,
                 largo: el.scrollWidth, visivel: el.clientWidth };
    }""")
    conferir(t["alto"] <= 1.6 * t["linha"] and t["largo"] > t["visivel"],
             f"o título tem uma linha só, com reticência ({t})")
    conferir(pagina.evaluate("() => !!document.querySelector('.barra [role=\"tablist\"]')"),
             "o tablist mora dentro da barra")
    livre = pagina.evaluate("""() => {
        const b = (s) => document.querySelector(s).getBoundingClientRect();
        return innerHeight - Math.max(b('.barra').bottom, b('.reuniao-aberta .controles').bottom) - b('.tocador').height;
    }""")
    print(f"      área livre medida em 945x610: {livre:.0f} px")
    print("      barra:", pagina.evaluate("""() => { const b=(s)=>Math.round(document.querySelector(s).getBoundingClientRect().height);
      return {barra:b('.barra'), titulo:b('#titulo'), sub:b('#subtitulo'), chip:b('#subtitulo button'), abas:b('.barra__abas'), controles:b('.reuniao-aberta .controles'), tocador:b('.tocador')}}"""))
    conferir(livre >= 380, f"a área livre da transcrição é de ao menos 380 px ({livre:.0f} px)")
    botoes = pagina.eval_on_selector_all("#acoes-da-barra > *", "els => els.map((e) => e.getBoundingClientRect().right)")
    conferir(len(botoes) == 3 and all(r <= 945 for r in botoes), f"os botões da barra estão inteiros na tela ({botoes})")


prova_reuniao_cabe_em_945.janela = (945, 610)


def prova_reuniao_cabecalho(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    na_barra = pagina.eval_on_selector_all("#acoes-da-barra > *", "els => els.map((e) => e.textContent.trim() || e.querySelector('button')?.getAttribute('aria-label'))")
    conferir(na_barra == ["Falantes", "Copiar a ata", "⋯"],
             f"na barra há Falantes, o próximo passo e o ⋯ ({na_barra})")
    conferir(pagina.is_visible(f"#acoes-da-barra {MENU_DA_REUNIAO}"), "o ⋯ se chama 'Mais ações da reunião'")
    nas_ferramentas = pagina.eval_on_selector_all(
        ".revisao .ferramentas button",
        "els => els.filter((e) => ['Falantes', 'Exportar', '⏸'].includes(e.textContent.trim())).length")
    conferir(nas_ferramentas == 0, "Falantes e Exportar saíram das ferramentas da revisão")
    pagina.click(MENU_DA_REUNIAO)
    itens = pagina.evaluate(ITENS_DO_MENU)
    conferir(itens == ["Exportar a transcrição…", "Abrir o projeto", "Mudar cliente e projeto…", "-",
                       "Apagar gravação…"], f"o ⋯ traz as ações, com o filete antes de apagar ({itens})")
    pagina.click(".menu-acoes >> text=Exportar a transcrição…")
    pagina.wait_for_selector("#gaveta-exportar:not([hidden])", timeout=5000)
    conferir(pagina.is_visible("#gaveta-exportar"), "Exportar a transcrição… abre a gaveta de exportar")
    conferir(pagina.query_selector(".popover .menu-acoes") is None, "e o menu fecha")


def prova_exportar_sem_cliente_e_projeto(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    pagina.click(MENU_DA_REUNIAO)
    pagina.click(".menu-acoes >> text=Exportar a transcrição…")
    pagina.wait_for_selector("#gaveta-exportar:not([hidden])", timeout=5000)
    conferir(pagina.query_selector("#exp-cliente") is None and pagina.query_selector("#exp-projeto") is None,
             "a gaveta de exportar não tem os campos Cliente e Projeto")
    pagina.click("#gaveta-exportar >> text=Texto (.txt)")
    pagina.wait_for_timeout(100)
    q = pedidos(pagina, "exportar")
    conferir(len(q) == 1 and q[0]["cliente"] == "Algar" and q[0]["projeto"] == "Agentes",
             f"o pedido leva o vínculo da reunião ({[(x['cliente'], x['projeto']) for x in q]})")


def prova_chip_do_vinculo(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    chip = "#subtitulo button"
    conferir(pagina.inner_text(chip).strip() == "Algar › Agentes", f"o subtítulo tem o chip ({pagina.inner_text(chip)!r})")
    # O popover mora dentro do subtítulo: se o subtítulo o cortar (overflow), o
    # `click` do Playwright rola o nó para a vista e esconde o defeito. Por isso
    # aqui se pergunta ao navegador quem está no ponto, sem rolar nada.
    pagina.click(chip)
    pagina.wait_for_selector("#grav-reuniao-projeto", timeout=2000)
    achado = pagina.evaluate("""() => {
      const quem = (sel) => {
        const e = [...document.querySelectorAll(sel)].find((x) => x.offsetParent);
        const r = e.getBoundingClientRect();
        const no = document.elementFromPoint(r.x + r.width / 2, r.y + r.height / 2);
        return !!no && (no === e || e.contains(no));
      };
      return { usar: quem(".popover button.aa-btn-primario, .popover button[data-acao='usar']"),
               projeto: quem("#grav-reuniao-projeto") };
    }""")
    conferir(achado["usar"], "com o popover aberto, o ponto do 'Usar' é o próprio botão")
    conferir(achado["projeto"], "e o do campo Projeto é o próprio campo")
    pagina.fill("#grav-reuniao-projeto", "Agentes 2")
    pagina.click(".popover >> text=Usar")
    pagina.wait_for_timeout(100)
    q = pedidos(pagina, "salvar-reuniao")
    conferir(len(q) == 1 and q[0]["cliente"] == "Algar" and q[0]["projeto"] == "Agentes 2",
             f"Usar grava pelo salvar-reuniao ({[(x.get('cliente'), x.get('projeto')) for x in q]})")
    conferir(pagina.inner_text(chip).strip() == "Algar › Agentes 2", "e o chip se repinta sem recarregar")
    # Os separadores têm respiro (inner_text não vê): entre uma parte e a
    # seguinte há folga, e o ponto não fica colado no texto.
    folgas = pagina.evaluate("""() => {
      const f = [...subtitulo.children];
      return f.slice(1).map((n, i) => n.getBoundingClientRect().left - f[i].getBoundingClientRect().right);
    }""")
    conferir(len(folgas) >= 4 and all(x >= 3 for x in folgas), f"o subtítulo tem folga entre as partes ({folgas})")
    # Um chip comprido encolhe com reticência e não passa por cima dos botões.
    pagina.set_viewport_size({"width": 945, "height": 610})
    pagina.click(chip)
    pagina.fill("#grav-reuniao-cliente", "Cliente Muito Comprido e Cheio de Palavras Ltda")
    pagina.fill("#grav-reuniao-projeto", "Projeto com um nome igualmente longo demais para caber")
    pagina.click(".popover >> text=Usar")
    pagina.wait_for_timeout(100)
    lados = pagina.evaluate("""() => ({
      chip: subtitulo.querySelector('button').getBoundingClientRect().right,
      falantes: document.querySelector("[data-acao='falantes']").getBoundingClientRect().left })""")
    conferir(lados["chip"] <= lados["falantes"], f"o chip comprido não passa dos botões da barra, a 945 ({lados})")
    pagina.set_viewport_size({"width": 1280, "height": 800})
    pagina.click(chip)
    pagina.fill("#grav-reuniao-cliente", "Algar")
    pagina.fill("#grav-reuniao-projeto", "Agentes 2")
    pagina.click(".popover >> text=Usar")
    pagina.wait_for_timeout(100)
    conferir(pagina.inner_text("#titulo") == "Comunicação Beegol + App", "o título segue o mesmo")
    # Mudar cliente e projeto… pelo ⋯ abre o mesmo popover.
    pagina.click(MENU_DA_REUNIAO)
    pagina.click(".menu-acoes >> text=Mudar cliente e projeto…")
    pagina.wait_for_selector("#grav-reuniao-cliente", timeout=2000)
    conferir(pagina.is_visible("#grav-reuniao-cliente"), "o ⋯ abre o popover do chip")
    pagina.keyboard.press("Escape")
    rolou = pagina.evaluate("[subtitulo.scrollLeft, subtitulo.scrollTop]")
    conferir(rolou == [0, 0], f"depois do Esc o subtítulo não ficou rolado ({rolou})")
    # Reunião sem vínculo.
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Reunião importada")
    conferir("reuniao-importada" not in pagina.inner_text("#subtitulo"),
             f"a importada não põe o nome da pasta como data ({pagina.inner_text('#subtitulo')!r})")
    conferir(pagina.inner_text(chip).strip() == "Sem cliente", f"sem vínculo o chip diz 'Sem cliente' ({pagina.inner_text(chip)!r})")
    pagina.click(MENU_DA_REUNIAO)
    itens = pagina.evaluate(ITENS_DO_MENU)
    conferir("Abrir o projeto" not in itens, f"e o ⋯ não oferece 'Abrir o projeto' ({itens})")


def prova_apagar_pelo_menu(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    pagina.click(MENU_DA_REUNIAO)
    pagina.click(".menu-acoes >> text=Apagar gravação…")
    pagina.wait_for_selector("dialog[open]", timeout=2000)
    titulo = pagina.inner_text("dialog[open] h2") if pagina.query_selector("dialog[open] h2") else pagina.inner_text("dialog[open]")
    conferir('Apagar "Comunicação Beegol + App"' in titulo, f"a confirmação nomeia a reunião ({titulo[:60]!r})")
    pagina.click("dialog[open] button.aa-btn-primario")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    q = pedidos(pagina, "apagar-gravacao")
    conferir(len(q) == 1 and q[0]["gravacao"].endswith("13-59-00"), f"confirmar pede apagar-gravacao ({[x['gravacao'] for x in q]})")
    conferir(pagina.inner_text("#titulo") == "Reuniões", "e volta para a lista")


def prova_apagar_fora_da_busca(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    n = pagina.eval_on_selector_all(".revisao .ferramentas button",
                                    "els => els.filter((e) => e.textContent.includes('Apagar gravação')).length")
    conferir(n == 0, "a aba Transcrição não tem 'Apagar gravação' nas ferramentas")
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_preparo(pagina)
    ao_lado = pagina.eval_on_selector_all(".preparo .acoes button, #vocabulario ~ .acoes button, form .acoes button",
                                          "els => els.filter((e) => e.textContent.includes('Apagar gravação')).length")
    conferir(ao_lado == 0, "o preparo não tem 'Apagar gravação' ao lado de Transcrever")
    pagina.click('#acoes-da-barra [aria-label="Mais ações da gravação"]')
    itens = pagina.evaluate(ITENS_DO_MENU)
    conferir(itens == ["Apagar gravação…"], f"o ⋯ da barra do preparo traz o apagar ({itens})")


def prova_reuniao_falantes_da_ata(pagina) -> None:
    # Abre outra reunião antes, para o estado da revisão ser o de outra reunião.
    pagina.evaluate("() => { window.__transcricao = JSON.stringify({ language: 'pt', segments: ["
                    "{ start: 0, end: 3, text: ' Outra.', speaker: 'Zé da Outra' }] }); }")
    abrir_reuniao(pagina, "Sherlock")
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    pagina.evaluate("() => { window.__transcricao = null; }")
    linha_por_titulo(pagina, "Comunicação")
    pagina.evaluate("() => window.__linha.click()")
    pagina.click(".reunioes__painel [data-acao='abrir-ata']")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    pagina.click("#acoes-da-barra [data-acao='falantes']")
    pagina.wait_for_selector("#gaveta-falantes .tabela-falantes", timeout=5000)
    quem = pagina.eval_on_selector_all("#gaveta-falantes .tabela-falantes tr td:first-child",
                                       "els => els.map((e) => e.textContent)")
    conferir(quem == ["André", "Carol"], f"aberta na Ata, Falantes mostra os falantes DESTA reunião ({quem})")


def prova_renomear_e_trocar_de_reuniao(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    caminho = pagina.evaluate("() => window.__gravacoes.find((g) => g.titulo?.startsWith('Comunicação')).caminho")
    pagina.click("#acoes-da-barra [data-acao='falantes']")
    pagina.wait_for_selector("#gaveta-falantes .tabela-falantes input", timeout=5000)
    entrada = pagina.locator("#gaveta-falantes .tabela-falantes tr:nth-child(3) input")
    entrada.fill("Carolina")
    entrada.dispatch_event("change")
    # Menos de 800 ms depois, outra reunião. A gaveta é modal de verdade (o
    # fundo fica inert enquanto ela está aberta, pecas.js abrirGaveta), então
    # sair para a lista primeiro fecha a gaveta — Escape, como quem desiste do
    # painel — e só então clica em Voltar.
    pagina.keyboard.press("Escape")
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Sherlock")
    pagina.wait_for_timeout(1200)
    salvos = pagina.evaluate("() => window.__pedidos.filter((q) => q.op === 'salvar-transcricao')"
                             ".map((q) => ({ g: q.gravacao, carolina: q.conteudo.includes('Carolina') }))")
    conferir(salvos == [{"g": caminho, "carolina": True}],
             f"o nome vai para a reunião em que foi dado, e só para ela ({salvos})")


def prova_barra_esvazia_no_preparo(pagina) -> None:
    # Transcrever de novo leva ao preparo com o MESMO título: a troca de título
    # não esvazia a barra, e Falantes ficaria lá, abrindo a gaveta de nada.
    pagina.evaluate("() => { window.__config = { permitir_retranscrever: true }; }")
    abrir_reuniao(pagina, "Comunicação")
    pagina.click(MENU_DA_REUNIAO)
    pagina.click(".menu-acoes >> text=Transcrever de novo")
    pagina.click(".aa-btn-primario:has-text('Transcrever de novo')")
    pagina.wait_for_selector("#vocabulario", state="attached", timeout=5000)
    sobra = pagina.eval_on_selector_all("#acoes-da-barra > *", "els => els.map((e) => e.textContent.trim() || e.querySelector('button')?.getAttribute('aria-label'))")
    conferir(sobra == ["⋯"] and pagina.query_selector("#acoes-da-barra [data-acao='falantes']") is None,
             f"no preparo, a barra do topo só tem o ⋯ dele, sem o que era da reunião ({sobra})")


def prova_projeto_volta_pela_barra(pagina) -> None:
    # O voltar da página do projeto mora na barra, como o da reunião: um jeito
    # só, e o rótulo dele diz para onde leva.
    pagina.evaluate("() => { location.hash = 'projeto=Algar/Agentes'; location.reload(); }")
    pagina.wait_for_selector(".projeto", timeout=5000)
    conferir(pagina.is_visible("#voltar") and pagina.inner_text("#voltar") == "← Projetos",
             f"na página do projeto o #voltar diz '← Projetos' ({pagina.inner_text('#voltar')!r})")
    conferir(pagina.query_selector(".projeto__volta") is None, "a página não desenha um voltar próprio")
    pagina.click("#voltar")
    pagina.wait_for_selector(".projetos", timeout=5000)
    conferir(pagina.inner_text("#titulo") == "Projetos", "o #voltar leva à lista de Projetos")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Comunicação")
    conferir(pagina.inner_text("#voltar") == "← Reuniões", "na reunião o #voltar volta a dizer '← Reuniões'")
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    conferir(pagina.inner_text("#titulo") == "Reuniões", "o #voltar da reunião leva a Reuniões")


def abrir_preparo(pagina) -> None:
    linha_por_titulo(pagina, "Semanal")
    pagina.evaluate("() => window.__linha.dispatchEvent(new MouseEvent('dblclick', { bubbles: true }))")
    # O vocabulário nasce dobrado (pedido do dono, 10/12/2026): o que se vê é a
    # linha do bloco, e o campo existe sem estar à vista.
    pagina.wait_for_selector(".preparo__ajustes summary", timeout=5000)
    pagina.wait_for_selector("#vocabulario", state="attached", timeout=5000)


def abrir_ajustes(pagina) -> None:
    """Abre o bloco de vocabulário e parâmetros, se ainda estiver fechado."""
    if not pagina.evaluate("() => document.querySelector('.preparo__ajustes').open"):
        pagina.click(".preparo__ajustes summary")
    pagina.wait_for_selector("#vocabulario-novo", timeout=2000)


TERMOS = "() => [...document.querySelectorAll('#vocabulario .etiquetas__termo')].map((e) => e.firstChild.textContent)"


def prova_preparo_vocabulario(pagina) -> None:
    pagina.evaluate("""() => {
        window.__vinculo = { cliente: 'Vivo', projeto: 'Sherlock' };
        window.__prefs = { language: 'pt', model_size: 'large-v3', initial_prompt: 'Beegol, NOC\\nnoc; CCIL' };
    }""")
    abrir_preparo(pagina)
    pagina.wait_for_timeout(100)
    abrir_ajustes(pagina)
    conferir(pagina.evaluate(TERMOS) == ["Beegol", "NOC", "CCIL"],
             f"o vocabulário do projeto vira etiquetas, sem repetir ({pagina.evaluate(TERMOS)})")
    pagina.click("#vocabulario-novo")
    pagina.keyboard.type("Sherlock")
    pagina.keyboard.press("Enter")
    conferir(pagina.evaluate(TERMOS)[-1] == "Sherlock", "Enter põe o termo")
    conferir(pagina.evaluate("() => document.activeElement.id") == "vocabulario-novo", "e o cursor fica no campo")
    pagina.evaluate("""() => { const c = document.getElementById('vocabulario-novo');
        const d = new DataTransfer(); d.setData('text/plain', 'Algar, Mobi, NOC');
        c.dispatchEvent(new ClipboardEvent('paste', { clipboardData: d, bubbles: true, cancelable: true })); }""")
    conferir(pagina.evaluate(TERMOS) == ["Beegol", "NOC", "CCIL", "Sherlock", "Algar", "Mobi"],
             f"colar uma lista põe cada termo, e o repetido não entra ({pagina.evaluate(TERMOS)})")
    pagina.click("#vocabulario .etiquetas__tirar[aria-label='Tirar CCIL']")
    conferir("CCIL" not in pagina.evaluate(TERMOS), "o × tira a etiqueta")
    pagina.focus("#vocabulario-novo")
    pagina.keyboard.press("Backspace")
    conferir(pagina.evaluate(TERMOS)[-1] == "Algar", "Backspace no campo vazio tira a última")
    pagina.keyboard.type("Pendente")
    pagina.focus("#cliente")
    conferir(pagina.evaluate(TERMOS)[-1] == "Pendente", "sair do campo com texto digitado não perde o termo")
    pagina.wait_for_timeout(50)
    salvo = pagina.evaluate("() => window.__pedidos.filter((q) => q.op === 'salvar-projeto').pop()")
    conferir(salvo and salvo["prefs"]["initial_prompt"] == "Beegol, NOC, Sherlock, Algar, Pendente",
             f"e o projeto guarda a lista no formato de sempre ({salvo and salvo['prefs']['initial_prompt']!r})")


def prova_preparo_vocabulario_nao_atravessa_projeto(pagina) -> None:
    pagina.evaluate("""() => {
        window.__vinculo = { cliente: 'Vivo', projeto: 'Sherlock' };
        window.__prefsPorProjeto = {
          'Vivo::Sherlock': { language: 'pt', model_size: 'large-v3', initial_prompt: 'Beegol, NOC' },
          'Vivo::Semanal': null,
        };
        // A resposta de "prefs" demora: é a janela em que a troca de projeto
        // ainda não chegou e a etiqueta é posta.
        window.__atrasoPorOp = { prefs: 300 };
    }""")
    abrir_preparo(pagina)
    pagina.wait_for_timeout(350)
    abrir_ajustes(pagina)
    conferir(pagina.evaluate(TERMOS) == ["Beegol", "NOC"],
             f"carga inicial do projeto de sempre ({pagina.evaluate(TERMOS)})")

    pagina.fill("#projeto", "Semanal")
    pagina.dispatch_event("#projeto", "change")
    # Antes da resposta do projeto novo chegar (300 ms), põe uma etiqueta.
    pagina.click("#vocabulario-novo")
    pagina.keyboard.type("Intruso")
    pagina.keyboard.press("Enter")
    pagina.wait_for_timeout(450)

    termos = pagina.evaluate(TERMOS)
    conferir(termos == [],
             f"o projeto sem prefs esvazia o vocabulário — nem o antigo nem 'Intruso' sobrevivem ({termos})")
    salvos = pagina.evaluate("() => window.__pedidos.filter((q) => q.op === 'salvar-projeto')")
    conferir(not any("Beegol" in (s['prefs']['initial_prompt'] or "") for s in salvos),
             f"nenhum salvar-projeto grava o vocabulário do projeto antigo no novo ({salvos})")


RESUMO_DOS_AJUSTES = "() => document.querySelector('.preparo__ajustes summary').textContent"


def prova_preparo_curto(pagina) -> None:
    abrir_preparo(pagina)
    conferir(not pagina.evaluate("() => document.querySelector('.preparo__ajustes').open"),
             "as opções do motor vêm dobradas")
    resumo = pagina.evaluate(RESUMO_DOS_AJUSTES)
    conferir(resumo == "Vocabulário e parâmetros · sem vocabulário · large-v3 · pt · separa os falantes",
             f"numa linha que diz o que escolhem ({resumo!r})")
    pagina.click(".preparo__ajustes summary")
    pagina.select_option("#diarizacao", "não")
    conferir(pagina.evaluate(RESUMO_DOS_AJUSTES).endswith("sem separar falantes"),
             "e a linha acompanha a escolha")
    conferir(pagina.evaluate("""() => {
        const y = (s) => document.querySelector(s).getBoundingClientRect().top;
        return y('#vocabulario') < y('#modelo') && y('#cliente') < y('.preparo__ajustes');
    }"""), "reunião, depois o bloco: vocabulário em cima, o motor embaixo")


def prova_preparo_ajustes_fechados(pagina) -> None:
    # Pedido do dono (10/12/2026): vocabulário e parâmetros nascem dobrados, e a
    # linha fechada diz o que o projeto carregou — termos e motor.
    pagina.evaluate("""() => {
        window.__vinculo = { cliente: 'Vivo', projeto: 'Sherlock' };
        window.__prefs = { language: 'en', model_size: 'large-v3', diarization: false,
                           initial_prompt: 'Beegol, NOC, CCIL' };
    }""")
    abrir_preparo(pagina)
    pagina.wait_for_function("() => document.querySelector('.preparo__ajustes summary').textContent.includes('3 termos')",
                             timeout=2000)
    conferir(not pagina.evaluate("() => document.querySelector('.preparo__ajustes').open"),
             "o bloco de vocabulário e parâmetros nasce fechado")
    conferir(not pagina.is_visible("#vocabulario") and not pagina.is_visible("#modelo"),
             "e fechado esconde o vocabulário e o motor")
    conferir(pagina.evaluate("() => document.querySelector('.preparo__formulario .aa-btn-primario')"
                             ".getBoundingClientRect().bottom <= innerHeight"),
             "a 945x610, o Transcrever fica à vista sem rolar")
    resumo = pagina.evaluate(RESUMO_DOS_AJUSTES)
    conferir(resumo == "Vocabulário e parâmetros · 3 termos · large-v3 · en · sem separar falantes",
             f"o resumo diz os termos e o motor do projeto carregado ({resumo!r})")
    pagina.click(".preparo__ajustes summary")
    conferir(pagina.is_visible("#vocabulario") and pagina.is_visible("#modelo")
             and pagina.is_visible("#idioma") and pagina.is_visible("#diarizacao"),
             "abrir mostra o vocabulário e os três campos do motor")
    antes = len(pedidos(pagina, "salvar-projeto"))
    pagina.click("#vocabulario .etiquetas__tirar[aria-label='Tirar CCIL']")
    pagina.wait_for_timeout(50)
    salvos = pedidos(pagina, "salvar-projeto")
    conferir(len(salvos) == antes + 1 and salvos[-1]["prefs"]["initial_prompt"] == "Beegol, NOC",
             f"mudar um termo ainda pede salvar-projeto ({salvos[antes:]})")
    conferir("· 2 termos ·" in pagina.evaluate(RESUMO_DOS_AJUSTES), "e o resumo acompanha")


prova_preparo_ajustes_fechados.janela = (945, 610)


def prova_preparo_sugestoes_a_vista(pagina) -> None:
    # As sugestões das notas moram dentro do bloco: fechado, ele não pode
    # escondê-las em silêncio. A linha diz quantas.
    pagina.evaluate("""() => {
        window.__vinculo = { cliente: 'Vivo', projeto: 'Sherlock' };
        window.__prefs = { language: 'pt', model_size: 'large-v3', initial_prompt: 'Beegol' };
        window.__termosDasNotas = ['Vanessa', 'CCIL', 'beegol'];
    }""")
    abrir_preparo(pagina)
    pagina.wait_for_selector(".preparo__ajustes-sugestoes", timeout=2000)
    conferir(pagina.text_content(".preparo__ajustes-sugestoes") == "2 sugestões das notas",
             f"fechado, a linha diz quantas sugestões há, sem contar o termo que já está ({pagina.text_content('.preparo__ajustes-sugestoes')!r})")
    conferir(pagina.is_visible(".preparo__ajustes-sugestoes"), "e a etiqueta está à vista")
    abrir_ajustes(pagina)
    pagina.click(".sugestao >> nth=0")
    conferir(pagina.text_content(".preparo__ajustes-sugestoes") == "1 sugestão das notas",
             "acrescentar uma sugestão desconta da linha")
    pagina.click(".sugestao >> nth=0")
    conferir(pagina.query_selector(".preparo__ajustes-sugestoes") is None,
             "e sem sugestão nenhuma a etiqueta sai")


ETAPAS_DA_TELA = """() => [...document.querySelectorAll('.preparo__etapas li')]
  .map((l) => [l.dataset.estado, l.getAttribute('aria-current')])"""


def prova_preparo_andamento(pagina) -> None:
    pagina.evaluate("() => { window.__vinculo = { cliente: 'Vivo', projeto: 'Sherlock' }; "
                    "window.__prefs = { language: 'pt', model_size: 'large-v3', initial_prompt: 'NOC, CCIL' }; }")
    abrir_preparo(pagina)
    caminho = pagina.evaluate("() => window.__gravacoes.find((g) => g.titulo?.startsWith('Semanal')).caminho")
    pagina.click("text=Transcrever")
    pagina.wait_for_selector(".preparo__andamento", timeout=5000)
    pagina.evaluate(TAREFA_EM_CURSO, [caminho, "transcricao", "asr"])
    pagina.wait_for_timeout(30)
    conferir(pagina.evaluate(ETAPAS_DA_TELA) == [["feita", None], ["atual", "step"], ["pendente", None], ["pendente", None]],
             f"o andamento mostra as quatro etapas, e onde está ({pagina.evaluate(ETAPAS_DA_TELA)})")
    conferir(pagina.evaluate("() => document.querySelector('#tela').firstElementChild.classList.contains('preparo__andamento')"),
             "no topo da tela")
    conferir(pagina.evaluate("() => document.querySelector('.preparo__andamento').getBoundingClientRect().bottom <= innerHeight"),
             "e à vista sem rolar")
    conferir(not pagina.is_visible(".preparo__formulario"), "o formulário sai")
    resumo = pagina.text_content(".preparo__resumo")
    conferir(resumo == "Vivo › Sherlock · large-v3 · pt · separa os falantes · 2 termos",
             f"e vira uma linha de resumo ({resumo!r})")
    conferir(pagina.is_visible("#painel-preparo-notas .notas__texto") and
             not pagina.is_disabled("#painel-preparo-notas .notas__texto"),
             "as notas continuam à mão, e editáveis")
    # Cancelada: tudo volta a ser editável.
    pagina.evaluate("""(c) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: null, ultimo:
        { gravacao: c, nome: 'x', tarefa: 'transcricao', etapa: 'asr', fracao: 0.5, texto: '',
          comecou_em: '', terminou: true, erro: null, cancelada: true } } })""", caminho)
    pagina.wait_for_timeout(30)
    conferir(pagina.is_visible(".preparo__formulario") and not pagina.is_visible(".preparo__resumo"),
             "parada, o formulário volta e o resumo some")
    conferir("interrompida" in (pagina.text_content(".preparo__andamento") or ""), "dizendo que parou")


def prova_preparo_erro_devolve_o_formulario(pagina) -> None:
    abrir_preparo(pagina)
    caminho = pagina.evaluate("() => window.__gravacoes.find((g) => g.titulo?.startsWith('Semanal')).caminho")
    pagina.click("text=Transcrever")
    pagina.wait_for_selector(".preparo__andamento", timeout=5000)
    pagina.evaluate("""(c) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: null, ultimo:
        { gravacao: c, nome: 'x', tarefa: 'transcricao', etapa: 'asr', fracao: 0.5, texto: '',
          comecou_em: '', terminou: true, erro: 'a placa sumiu', cancelada: false } } })""", caminho)
    pagina.wait_for_timeout(30)
    conferir(pagina.is_visible(".preparo__formulario"), "com erro, o formulário volta")
    conferir("a placa sumiu" in (pagina.text_content(".preparo__andamento") or ""), "e o erro fica no topo, onde se olhava")
    conferir(pagina.text_content(".preparo__formulario .aa-btn-primario") == "Tentar de novo", "oferecendo tentar de novo")


def prova_ata_usa_o_tipo_do_projeto(pagina) -> None:
    # Plano 4a: o projeto guarda o tipo de ata padrão, e a aba Ata abre nele.
    # "Comunicação" é de Algar/Agentes; a Vivo/Sherlock não escolheu nenhum.
    pagina.evaluate("""() => {
      window.__prefsPorProjeto = { "Algar::Agentes": { tipo_de_ata: "cliente" } };
      window.__responder = (q) => q.op === "modelos-de-ata"
        ? { tipos: [{ id: "geral", nome: "Reunião geral" }, { id: "cliente", nome: "Reunião com cliente" }] }
        : null;
    }""")
    abrir_reuniao(pagina, "Comunicação")
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    pagina.wait_for_timeout(100)
    tipo = pagina.eval_on_selector("#painel-ata .ata__tipo select", "s => s.value")
    conferir(tipo == "Reunião com cliente", f"a aba Ata abre no tipo do projeto ({tipo!r})")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Sherlock")
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata .ata__tipo select", timeout=5000)
    pagina.wait_for_timeout(100)
    tipo = pagina.eval_on_selector("#painel-ata .ata__tipo select", "s => s.value")
    conferir(tipo == "Reunião geral", f"e o projeto sem tipo fica no primeiro, como antes ({tipo!r})")


def prova_rotulo_do_tipo_de_ata(pagina) -> None:
    # O ata.json não guarda o tipo da ata escrita: com ata o campo diz que o
    # tipo é o da próxima geração; sem ata, é o tipo da que vai ser escrita.
    rotulo = "() => document.querySelector('#painel-ata .ata__tipo > span').textContent"
    abrir_reuniao(pagina, "Sherlock")
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata [data-acao='ata']", timeout=5000)
    pagina.wait_for_timeout(100)
    conferir(pagina.text_content("#painel-ata [data-acao='ata']") == "Gerar ata", "a reunião de prova está sem ata")
    conferir(pagina.evaluate(rotulo) == "Tipo de ata", f"sem ata o campo é 'Tipo de ata' ({pagina.evaluate(rotulo)!r})")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Comunicação")
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    conferir(pagina.evaluate(rotulo) == "Para a próxima geração",
             f"com ata o campo é 'Para a próxima geração' ({pagina.evaluate(rotulo)!r})")


def prova_dica_do_tocador_so_na_transcricao(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    conferir(pagina.is_visible(".tocador__dica"), "na Transcrição a dica do tocador aparece")
    for aba in ("ata", "notas"):
        pagina.click(f".barra [data-aba='{aba}']")
        conferir(not pagina.is_visible(".tocador__dica"), f"na aba {aba} ela some")
    pagina.click(".barra [data-aba='transcricao']")
    conferir(pagina.is_visible(".tocador__dica"), "e volta com a Transcrição")


def prova_momentos_a_vista(pagina) -> None:
    pagina.evaluate("() => { window.__notas = 'abertura\\n[00:12:40] primeiro ponto\\n[00:20:05] segundo ponto'; }")
    abrir_reuniao(pagina, "Comunicação")
    pagina.click(".barra [data-aba='notas']")
    pagina.wait_for_selector("#painel-notas .notas__momento", timeout=5000)
    topo = pagina.eval_on_selector("#painel-notas .notas__momento", "e => e.getBoundingClientRect().top")
    conferir(topo < 610, f"na janela padrão o primeiro momento está à vista, sem rolar (top {topo:.0f} px)")
    x_texto = pagina.eval_on_selector("#painel-notas .notas__texto", "e => e.getBoundingClientRect().right")
    x_momento = pagina.eval_on_selector("#painel-notas .notas__momento", "e => e.getBoundingClientRect().left")
    conferir(x_momento >= x_texto, "e fica ao lado do campo, numa segunda coluna")


prova_momentos_a_vista.janela = (945, 610)


def prova_reuniao_ata(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    largura = "() => Math.round(document.querySelector('.reuniao-aberta').getBoundingClientRect().width)"
    na_transcricao = pagina.evaluate(largura)
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    na_ata = pagina.evaluate(largura)
    conferir(na_ata == na_transcricao,
             f"a página não muda de largura ao trocar de aba ({na_transcricao} → {na_ata} px)")
    conferir("tom passa a ser separado" in pagina.text_content("#painel-ata .ata__texto"),
             "a aba Ata mostra a ata da reunião")
    conferir(pagina.locator("#painel-ata details").count() == 0, "aberta, sem dobra: a aba é a ata")
    conferir(pagina.locator("#painel-ata .ata__tipo select").count() == 1, "com o tipo, para refazer")
    botao = pagina.text_content("#painel-ata [data-acao='ata']")
    conferir(botao == "Refazer ata", f"e o botão diz refazer, porque a ata existe ({botao!r})")
    conferir(pagina.locator("#painel-ata >> text=Copiar").count() == 1, "dá para copiar")
    conferir(pagina.locator("#painel-ata >> text=Exportar").count() == 1, "e para exportar")


def prova_reuniao_gerar_ata(pagina) -> None:
    # Gerar na aba, sair dela no meio, e a ata chegar mesmo assim.
    abrir_reuniao(pagina, "Sherlock")
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata [data-acao='ata']", timeout=5000)
    caminho = pagina.evaluate("() => document.querySelector('#painel-ata .ata').dataset.gravacao")
    pagina.click("#painel-ata [data-acao='ata']")
    pagina.evaluate(TAREFA_EM_CURSO, [caminho, "ata", "lendo"])
    pagina.wait_for_timeout(50)
    conferir(pagina.is_visible("#painel-ata .aa-progresso"), "gerar mostra o andamento na aba")
    pagina.click(".barra [data-aba='notas']")
    pagina.evaluate("(c) => { window.__atas[c] = '# Ata\\n\\n## Resumo\\n\\nO NOC assume o sábado.\\n\\n"
                    "## Pendências\\n\\n- [ ] Escalar o sábado — **Dimi** — sexta\\n'; }", caminho)
    pagina.evaluate(FIM_DE_TAREFA, [caminho, "ata"])
    pagina.wait_for_timeout(80)
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    conferir("NOC assume" in pagina.text_content("#painel-ata .ata__texto"),
             "a ata que terminou com a aba escondida está lá quando se volta")
    conferir(pagina.text_content("#painel-ata [data-acao='ata']") == "Refazer ata", "e o botão vira refazer")
    # O selo da aba vem do resumo da lista, lido antes de a ata existir: ele
    # tem de acompanhar a ata escrita aqui, e não o disco de quando se abriu.
    selo = lambda: pagina.locator("#aba-ata .reuniao-aberta__conta")  # noqa: E731
    conferir(selo().count() == 1 and selo().text_content() == "1 item na ata",
             f"a aba Ata passa a contar o item da ata nova ({selo().all_text_contents()})")
    pagina.click("#painel-ata [data-acao='ata']")
    # O clique é assíncrono: o fim só é ouvido depois que o pedido volta e o
    # andamento aparece.
    pagina.wait_for_selector("#painel-ata .aa-progresso", timeout=5000)
    pagina.evaluate("(c) => { window.__atas[c] = '# Ata\\n\\n## Resumo\\n\\nNada ficou pendente.\\n'; }",
                    caminho)
    pagina.evaluate(FIM_DE_TAREFA, [caminho, "ata"])
    pagina.wait_for_function("() => document.querySelector('#painel-ata .ata__texto')"
                             "?.textContent.includes('Nada ficou')", timeout=5000)
    conferir(selo().count() == 0, "e refeita sem pendência, o selo some")


def prova_proximo_passo_na_reuniao(pagina) -> None:
    principal = "#acoes-da-barra .aa-btn-primario"
    abrir_reuniao(pagina, "Sherlock")
    conferir(pagina.text_content(principal) == "Gerar a ata", "sem ata, o principal é 'Gerar a ata'")
    pagina.click(principal)
    pagina.wait_for_selector("#painel-ata [data-acao='ata']", timeout=5000)
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "ata", "clicar mostra a aba Ata")
    n = pagina.evaluate("() => window.__pedidos.filter((p) => p.op === 'gerar-ata').length")
    conferir(n == 1, f"e pede para gerar a ata ({n} pedido)")

    # Com ata e sem conferência, copiar.
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Comunicação")
    conferir(pagina.text_content(principal) == "Copiar a ata", "com ata e sem conferência, o principal é 'Copiar a ata'")

    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Revisão do orçamento")
    pagina.wait_for_function("() => document.querySelector('#aba-ata .reuniao-aberta__conta')"
                             "?.textContent === 'rascunho · 4 pedem atenção'", timeout=5000)
    conferir(pagina.evaluate("() => document.querySelector('#aba-ata').firstChild.textContent") == "Ata",
             "a aba diz 'Ata'")
    conferir(pagina.text_content("#acoes-da-barra [data-acao='conferir-ata']") == "Conferir a ata",
             "e o principal é 'Conferir a ata'")
    pagina.click("#acoes-da-barra [data-acao='conferir-ata']")
    pagina.wait_for_selector("#painel-ata .conferencia-seq", timeout=5000)
    conferir(pagina.is_visible("#painel-ata .conferencia-seq"), "que entra na conferência, na aba Ata")


CARTAO_ATUAL = "() => document.querySelector('.conferencia-seq__palco [data-id]')?.dataset.id ?? null"


def esperar_cartao(pagina, id_: str) -> None:
    pagina.wait_for_function(f"() => ({CARTAO_ATUAL})() === {id_!r}", timeout=5000)


def mudancas(pagina) -> list:
    return pagina.evaluate("() => window.__pedidos.filter((q) => q.op === 'conferencia')"
                           ".map((q) => [q.mudanca.acao, q.mudanca.item ?? null])")


def prova_conferencia_em_sequencia(pagina) -> None:
    abrir_reuniao(pagina, "Revisão do orçamento")
    principal = "#acoes-da-barra [data-acao='conferir-ata']"
    pagina.wait_for_selector(principal, timeout=5000)
    abas = pagina.locator(".barra [role='tab']").count()
    pagina.click(principal)
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)

    titulo = pagina.text_content("#titulo")
    conferir(titulo == "Conferindo a ata · Revisão do orçamento", f"o botão principal entra direto na sequência ({titulo!r})")
    sub = pagina.text_content("#subtitulo")
    conferir(sub == "item 1 de 7 · 1 visto", f"o subtítulo diz onde se está ({sub!r})")
    barra = pagina.eval_on_selector_all("#acoes-da-barra button", "els => els.map((e) => e.textContent)")
    conferir(barra == ["Sair da sequência"], f"e a barra só tem 'Sair da sequência' ({barra})")
    conferir(pagina.locator(".barra [role='tab']").count() == 0, "as abas somem enquanto a sequência dura")
    conferir(pagina.locator("#painel-ata .ata__topo").is_hidden(), "e o Refazer da aba também")
    lados = pagina.evaluate("""() => {
      const c = document.querySelector('.conferencia-seq__palco').getBoundingClientRect();
      const m = document.querySelector('.conferencia-seq__mapa').getBoundingClientRect();
      return { cartao: [Math.round(c.left), Math.round(c.right)], mapa: [Math.round(m.left), Math.round(m.right)] };
    }""")
    conferir(lados["mapa"][0] >= lados["cartao"][1] and lados["mapa"][1] <= 945,
             f"a 945 o cartão e o mapa ficam lado a lado ({lados})")
    vaza = pagina.evaluate("""() => {
      const m = document.querySelector('.conferencia-seq__mapa').getBoundingClientRect();
      return [...document.querySelectorAll('.conferencia-seq__mapa button')]
        .filter((b) => b.getBoundingClientRect().right > m.right).map((b) => b.textContent);
    }""")
    conferir(vaza == [], f"e nada do mapa passa da borda dele: o texto longo corta com reticência ({vaza})")
    conferir(pagina.evaluate(CARTAO_ATUAL) == "abertura", "começa pela abertura, que ninguém viu")
    atual = pagina.eval_on_selector_all(".conferencia-seq__mapa [aria-current='step']", "els => els.map((e) => e.textContent)")
    conferir(len(atual) == 1 and "Abertura do e-mail" in atual[0], f"e o mapa marca onde se está ({atual})")

    # Daqui em diante, só o teclado.
    pagina.keyboard.press("Enter")
    esperar_cartao(pagina, "r1")
    tocou = pagina.evaluate("() => window.__tocou")
    conferir(bool(tocou) and tocou["t"] == 12 and "mix.wav" in (tocou["src"] or ""),
             f"ao chegar no item, a fala dele toca sozinha ({tocou})")
    pagina.keyboard.press("Enter")
    esperar_cartao(pagina, "r2")
    conferir(pagina.evaluate("() => window.__tocou.t") == 40, "e no seguinte, a dele")
    pagina.keyboard.press("Enter")
    esperar_cartao(pagina, "p1")
    grupos = pagina.eval_on_selector_all(".conferencia-seq__grupo",
                                         "els => els.map((e) => [e.querySelector('h3').textContent, e.querySelector('span').textContent])")
    conferir(["Resolvidos", "2 de 2"] in grupos, f"o mapa mostra 'Resolvidos 2 de 2' ({grupos})")
    pagina.keyboard.press("t")
    esperar_cartao(pagina, "p3")
    conferir(True, "T tira e pula o retirado que estava no caminho")
    riscado = pagina.eval_on_selector_all(".conferencia-seq__passo--fora", "els => els.map((e) => e.textContent)")
    conferir(any("Revisar o teto" in t for t in riscado), f"o tirado aparece riscado no mapa ({riscado})")
    pagina.keyboard.press("ArrowRight")
    esperar_cartao(pagina, "a1")
    # O foco acompanha a navegação (senão cai no body a cada →), e o leitor de
    # tela ouve onde se está: a região aria-live diz o item novo.
    dentro = pagina.evaluate("() => !!document.activeElement.closest('.conferencia-seq__cartao[data-id=\"a1\"]')")
    conferir(dentro, "depois de →, o foco está dentro do cartão do item novo")
    anuncio = pagina.evaluate("""() => {
      const r = document.querySelector('[role=status][aria-live=polite].so-leitor');
      return r && r.textContent;
    }""")
    conferir(anuncio == "Item 7 de 7", f"e a região aria-live diz o item novo ({anuncio!r})")
    conferir(pagina.evaluate("() => document.activeElement.closest('.conteudo').scrollTop") == 0,
             "sem rolar a página por causa do foco")
    conferir(pagina.locator(".conferencia-seq__palco >> text=Aprovar").count() == 0,
             "o a confirmar não tem Aprovar: tem 'Dar destino'")

    pagina.keyboard.press("c")
    pagina.wait_for_selector(".conferencia-seq__palco .conferencia__editor textarea", timeout=5000)
    foco = pagina.evaluate("() => document.activeElement.tagName")
    conferir(foco == "TEXTAREA", f"C abre o editor no lugar do cartão, com o foco no texto ({foco})")
    pagina.keyboard.type("t")
    pagina.keyboard.press("Enter")
    pagina.keyboard.press("ArrowRight")
    valor = pagina.eval_on_selector(".conferencia-seq__palco .conferencia__editor textarea", "e => e.value")
    conferir(valor.startswith("Cortar 10% do marketing.t"), f"com o foco no campo, 't' escreve ({valor!r})")
    conferir(mudancas(pagina).count(["tirar", "a1"]) == 0, "e não tira o item")
    pagina.click(".conferencia-seq__palco .conferencia__editor >> text=Cancelar")
    esperar_cartao(pagina, "a1")

    pagina.keyboard.press("ArrowRight")
    pagina.wait_for_selector(".conferencia-seq__fim", timeout=5000)
    conferir(pagina.locator(".conferencia-seq__fim .conferencia__nao-faladas").count() == 1,
             "no fim, os itens do projeto que a ata não citou")
    conferir(mudancas(pagina) == [["aprovar-abertura", None], ["aprovar", "r1"], ["aprovar", "r2"], ["tirar", "p1"]],
             f"o núcleo recebeu as mudanças certas, na ordem ({mudancas(pagina)})")
    pagina.click(".conferencia-seq__fim >> text=Concluir e abrir no e-mail")
    esperar_cartao(pagina, "p3")
    alerta_ = pagina.text_content(".conferencia-seq__palco .aa-alerta")
    conferir("«Marcar a validação.» tem aviso" in alerta_, f"o bloqueio leva ao item que bloqueia, com a frase ({alerta_!r})")
    conferir(not any(m[0] == "concluir" for m in mudancas(pagina)), "e não conclui")

    pagina.click("#acoes-da-barra [data-acao='sair-da-sequencia']")
    pagina.wait_for_selector("#painel-ata [data-acao='conferir']", timeout=5000)
    conferir(pagina.is_visible("#painel-ata [data-acao='conferir']")
             and pagina.text_content("#painel-ata [data-acao='conferir']") == "Conferir a ata",
             "'Sair da sequência' volta à aba Ata, com 'Conferir a ata'")
    conferir(pagina.text_content("#titulo") == "Revisão do orçamento", "o título volta a ser o da reunião")
    conferir(pagina.locator(".barra [role='tab']").count() == abas > 0, f"as abas voltam ({abas})")
    conferir(pagina.locator("#acoes-da-barra [data-acao='conferir-ata']").count() == 1, "e o botão principal também")
    estado = pagina.text_content("#painel-ata .conferencia__estado")
    conferir(estado == "5 de 7 itens vistos", f"a aba diz quanto já se viu ({estado!r})")
    conferir("tom passa a ser separado" in pagina.text_content("#painel-ata .ata__texto"), "e mostra a ata, para ler")
    # A sequência acabou: as teclas não agem mais.
    antes = len(mudancas(pagina))
    pagina.keyboard.press("t")
    pagina.wait_for_timeout(100)
    conferir(len(mudancas(pagina)) == antes, "fora da sequência, T não faz nada")


def prova_conferencia_geracao_no_meio(pagina) -> None:
    # Achado da revisão: Refazer um rascunho não pergunta nada, e a conferência
    # velha continua com "Conferir a ata". Entrar na sequência durante a geração
    # e a geração terminar não pode deixar a barra presa no modo sequência.
    abrir_reuniao(pagina, "Revisão do orçamento")
    abas = pagina.locator(".barra [role='tab']").count()
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata [data-acao='conferir']", timeout=5000)
    caminho = pagina.evaluate("() => document.querySelector('#painel-ata .ata').dataset.gravacao")
    pagina.click("#painel-ata [data-acao='ata']")
    pagina.wait_for_selector("#painel-ata .aa-progresso", timeout=5000)
    pagina.click("#painel-ata [data-acao='conferir']")
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    conferir(pagina.is_visible("#painel-ata .aa-progresso"),
             "na sequência, a geração em curso continua à vista (o andamento e o Parar)")
    pagina.evaluate(FIM_DE_TAREFA, [caminho, "ata"])
    pagina.wait_for_function("() => !document.querySelector('.conferencia-seq')", timeout=5000)
    pagina.wait_for_selector("#painel-ata [data-acao='conferir']", timeout=5000)
    titulo = pagina.text_content("#titulo")
    conferir(titulo == "Revisão do orçamento", f"a ata nova volta à aba com o título da reunião ({titulo!r})")
    conferir("item" not in pagina.text_content("#subtitulo"), "e o subtítulo dela")
    conferir(pagina.locator(".barra [role='tab']").count() == abas, "as abas voltam")
    barra = pagina.eval_on_selector_all("#acoes-da-barra button", "els => els.map((e) => e.textContent)")
    conferir("Sair da sequência" not in barra and "Falantes" in barra, f"e a barra também ({barra})")


def prova_conferencia_tudo_visto_abre_no_fim(pagina) -> None:
    abrir_reuniao(pagina, "Revisão do orçamento")
    pagina.click("#acoes-da-barra [data-acao='conferir-ata']")
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    # Ver tudo: Enter na abertura, r1, r2, p1 e p3 (o p2 já saiu), e T no a confirmar.
    for id_ in ["abertura", "r1", "r2", "p1", "p3"]:
        esperar_cartao(pagina, id_)
        pagina.keyboard.press("Enter")
    esperar_cartao(pagina, "a1")
    pagina.keyboard.press("t")
    esperar_cartao(pagina, "fim")
    pagina.click("#acoes-da-barra [data-acao='sair-da-sequencia']")
    pagina.wait_for_selector("#painel-ata [data-acao='conferir']", timeout=5000)
    pagina.click("#painel-ata [data-acao='conferir']")
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    conferir(pagina.evaluate(CARTAO_ATUAL) == "fim", "com tudo visto, 'Conferir a ata' abre no fim, a um clique de concluir")
    pagina.click(".conferencia-seq__mapa >> text=O fornecedor novo")
    esperar_cartao(pagina, "r2")
    caixa = pagina.locator(".conferencia-seq__mapa >> text=Ir para o fim ›").bounding_box()
    conferir(caixa["y"] + caixa["height"] <= 550, f"a entrada de concluir está à vista em 945x610, sem rolar ({caixa})")
    pagina.click(".conferencia-seq__mapa >> text=Ir para o fim ›")
    esperar_cartao(pagina, "fim")
    conferir(True, "de um item do meio, o pé do mapa leva ao fim num clique")
    atual = pagina.eval_on_selector_all(".conferencia-seq__mapa [aria-current='step']", "els => els.map((e) => e.textContent)")
    conferir(atual == ["Ir para o fim ›"], f"e o mapa marca o fim como o passo atual ({atual})")


def prova_conferencia_conferida_abre_o_email(pagina) -> None:
    pagina.evaluate("() => { navigator.clipboard.write = async () => {}; navigator.clipboard.writeText = async () => {}; }")
    abrir_reuniao(pagina, "Ata conferida")
    principal = "#acoes-da-barra [data-acao='abrir-no-email']"
    pagina.wait_for_selector(principal, timeout=5000)
    conferir(pagina.text_content(principal) == "Abrir no e-mail", "a ata conferida tem 'Abrir no e-mail' como próximo passo")
    pagina.click(principal)
    pagina.wait_for_function("() => window.__pedidos.some((q) => q.op === 'abrir-no-email')", timeout=5000)
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "ata", "o principal mostra a aba Ata e aciona o e-mail")
    conferir(pagina.is_visible("#painel-ata [data-acao='abrir-no-email']"), "que tem o seu 'Abrir no e-mail'")
    conferir(pagina.locator(".conferencia-seq").count() == 0, "sem sequência: o principal da conferida abre o e-mail, e não a conferência")
    conferir(pagina.is_visible("#painel-ata .ata__texto"), "e com a ata para ler")
    pagina.wait_for_selector("#painel-ata .conferencia__email", timeout=5000)
    conferir(True, "e o aviso de colar o texto no e-mail")


def prova_conferir_pela_lista(pagina) -> None:
    # Achado da revisão do ramo: "Conferir a ata" no painel da lista levava à
    # leitura da ata, e não à conferência que o botão promete.
    linha_por_titulo(pagina, "Revisão do orçamento")
    pagina.evaluate("() => window.__linha.click()")
    pagina.click(".reunioes__painel [data-acao='conferir-ata']")
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    conferir(pagina.evaluate(CARTAO_ATUAL) == "abertura",
             "'Conferir a ata' na lista abre a reunião já na sequência, no primeiro a ver")
    titulo = pagina.text_content("#titulo")
    conferir(titulo == "Conferindo a ata · Revisão do orçamento", f"com o cabeçalho da sequência ({titulo!r})")


def prova_conferida_reve_os_itens(pagina) -> None:
    # Achado da revisão do ramo: conferida, a aba perdia o caminho para corrigir
    # um item antes de enviar — e o núcleo aceita corrigir numa conferida.
    abrir_reuniao(pagina, "Ata conferida")
    pagina.click(".barra [data-aba='ata']")
    rever = "#painel-ata [data-acao='rever-itens']"
    pagina.wait_for_selector(rever, timeout=5000)
    conferir(pagina.text_content(rever) == "Rever os itens", "a ata conferida tem 'Rever os itens' na linha da ata")
    pagina.click(rever)
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    conferir(pagina.evaluate(CARTAO_ATUAL) == "fim", "que entra na sequência, no fim: tudo já foi visto")
    pagina.click(".conferencia-seq__mapa >> text=O piloto segue em Campinas.")
    esperar_cartao(pagina, "c1")
    pagina.click(".conferencia-seq__palco >> text=Corrigir")
    campo = ".conferencia-seq__palco .conferencia__editor textarea"
    pagina.wait_for_selector(campo, timeout=5000)
    pagina.fill(campo, "O piloto segue em Campinas e Sorocaba.")
    pagina.click(".conferencia-seq__palco .conferencia__editor >> text=Salvar")
    pagina.wait_for_function("() => window.__pedidos.some((q) => q.op === 'conferencia')", timeout=5000)
    conferir(mudancas(pagina) == [["corrigir", "c1"]], f"e salvar pede 'conferencia' com 'corrigir' ({mudancas(pagina)})")


def prova_principal_nao_refaz_ata_de_fora(pagina) -> None:
    # A lista diz que não há ata, mas ela já existe (gerada pelo painel, ou
    # proposta do Claude): o principal não pode virar um refazer sem pergunta.
    pagina.evaluate("() => { const g = window.__gravacoes.find((x) => x.titulo === 'Ata de fora');"
                    " window.__atas[g.caminho] = '# Ata\\n\\n## Resumo\\n\\nJá existia.\\n'; }")
    abrir_reuniao(pagina, "Ata de fora")
    principal = "#acoes-da-barra .aa-btn-primario"
    conferir(pagina.text_content(principal) == "Gerar a ata", "a lista velha ainda manda 'Gerar a ata'")
    pagina.click(principal)
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    pagina.wait_for_timeout(100)
    n = pagina.evaluate("() => window.__pedidos.filter((p) => p.op === 'gerar-ata').length")
    conferir(n == 0, f"clicar não gera por cima da ata que existe ({n} pedidos)")
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "ata", "e deixa a pessoa na aba Ata")
    conferir(pagina.text_content(principal) == "Copiar a ata", "com o principal já no passo certo")


def prova_selo_das_notas(pagina) -> None:
    abrir_reuniao(pagina, "Notas marcadas")
    pagina.wait_for_function("() => document.querySelector('#aba-notas .reuniao-aberta__conta')"
                             "?.textContent === '2 momentos'", timeout=5000)
    conferir(pagina.text_content("#aba-notas .reuniao-aberta__conta") == "2 momentos",
             "a aba Notas mostra '2 momentos'")


prova_proximo_passo_na_reuniao.extras = True
prova_selo_das_notas.extras = True
prova_principal_nao_refaz_ata_de_fora.extras = True
prova_conferencia_em_sequencia.extras = True
prova_conferencia_em_sequencia.janela = (945, 610)
prova_conferencia_conferida_abre_o_email.extras = True
prova_conferencia_geracao_no_meio.extras = True
prova_conferencia_geracao_no_meio.janela = (945, 610)
prova_conferencia_tudo_visto_abre_no_fim.extras = True
prova_conferencia_tudo_visto_abre_no_fim.janela = (945, 610)
prova_conferencia_conferida_abre_o_email.janela = (945, 610)
prova_conferida_reve_os_itens.extras = True
prova_conferir_pela_lista.extras = True
prova_conferida_reve_os_itens.janela = (945, 610)


# Uma reunião de verdade tem centenas de trechos: é nela que se perde o lugar.
TRANSCRICAO_LONGA = """() => {
  window.__transcricao = JSON.stringify({ language: "pt", segments: Array.from({ length: 400 }, (_, i) => ({
    start: i * 4, end: i * 4 + 3, text: ` Trecho ${i} da reunião longa.`, speaker: i % 2 ? "Carol" : "André" })) });
}"""

A_VISTA = """(sel) => {
  const e = document.querySelector(sel);
  if (!e) return false;
  const r = e.getBoundingClientRect();
  if (r.bottom <= 0 || r.top >= innerHeight) return false;
  const alvo = document.elementFromPoint(r.left + r.width / 2, r.top + Math.min(r.height / 2, 10));
  return alvo === e || e.contains(alvo);
}"""


def prova_reuniao_rolagem(pagina) -> None:
    # A gaveta de notas existia para "mexer nelas sem perder o lugar no texto";
    # a aba tem de manter a promessa: as abas ficam à vista rolando, e voltar à
    # Transcrição devolve o trecho em que se estava.
    pagina.evaluate(TRANSCRICAO_LONGA)
    abrir_reuniao(pagina, "Comunicação")
    pagina.wait_for_function("() => document.querySelectorAll('.revisao .trecho, .revisao [data-indice]').length > 60",
                             timeout=5000)
    rolagem = "() => Math.round(document.querySelector('.conteudo').scrollTop)"
    pagina.evaluate("() => { document.querySelector('.conteudo').scrollTop = 3000; }")
    pagina.wait_for_timeout(150)
    antes = pagina.evaluate(rolagem)
    conferir(antes > 2000, f"a transcrição longa rola ({antes} px)")
    conferir(pagina.evaluate(A_VISTA, "#aba-notas"), "rolada a transcrição, as abas continuam à vista")
    conferir(pagina.evaluate(A_VISTA, ".revisao input[type='search']"),
             "e a busca da revisão também, sem ficar debaixo delas")
    # Encostados, e não um atrás do outro: a barra do topo muda de altura com o
    # que mostra, e um sticky que gruda na altura errada desliza para trás dela.
    encaixe = pagina.evaluate("""() => {
        const b = (s) => document.querySelector(s).getBoundingClientRect();
        return [b('.barra').bottom, b('.revisao .controles').top];
    }""")
    # Meio pixel: uma fresta de 1 px já deixa o texto rolado aparecer entre os dois.
    conferir(abs(encaixe[0] - encaixe[1]) < 0.5,
             f"a barra da revisão encosta na barra do topo, que leva as abas ({encaixe})")
    pagina.click("#aba-notas")
    pagina.click("#aba-transcricao")
    pagina.wait_for_timeout(50)
    depois = pagina.evaluate(rolagem)
    conferir(abs(depois - antes) <= 1, f"voltar à Transcrição devolve o lugar no texto ({antes} → {depois} px)")
    pagina.click("#aba-ata")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    pagina.click("#aba-transcricao")
    pagina.wait_for_timeout(50)
    conferir(abs(pagina.evaluate(rolagem) - antes) <= 1, "e passar pela Ata também")


TOCADOR = """() => ({
  rotulo: document.querySelector('.tocador [data-acao="tocar"]').getAttribute('aria-label'),
  tempo: document.querySelector('.tocador__tempo').textContent,
  posicao: document.querySelector('.tocador__posicao').value,
})"""


def prova_tocador(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    conferir(pagina.is_visible(".reuniao-aberta .tocador"), "a reunião tem o tocador")
    conferir(pagina.evaluate(TOCADOR) == {"rotulo": "Tocar", "tempo": "00:00 / 30:00", "posicao": "0"},
             f"parado, no zero, com a duração da reunião ({pagina.evaluate(TOCADOR)})")
    # A reunião "Comunicação" tem poucos trechos e não enche a janela por si só
    # — mesmo assim o tocador tem que encostar no pé, como na prancha
    # (ref/aberta.png): a coluna da reunião tem altura mínima até lá
    # (.reuniao-aberta) e o painel da aba cresce para empurrá-lo (conserto
    # rodada 1, revertendo a folga do Step 7 do brief).
    no_pe = pagina.evaluate("""() => {
        const t = document.querySelector('.tocador').getBoundingClientRect();
        return Math.abs(t.bottom - innerHeight) <= 1;
    }""")
    conferir(no_pe, "e ele fica no pé da janela")
    pagina.click("#corpo-transcricao .trecho >> nth=1")
    tocou = pagina.evaluate("() => window.__tocou")
    conferir(tocou and tocou["t"] == 4 and tocou["src"].endswith("/mix.wav"),
             f"clicar no trecho toca o mix de onde ele começa ({tocou})")
    conferir(pagina.evaluate(TOCADOR)["rotulo"] == "Pausar", "e o tocador passa a oferecer pausar")
    conferir(pagina.evaluate(TOCADOR)["tempo"] == "00:04 / 30:00", "mostrando onde está")
    pagina.click(".tocador [data-acao='tocar']")
    conferir(pagina.evaluate(TOCADOR)["rotulo"] == "Tocar", "pausar pelo tocador")
    pagina.evaluate("""() => { const r = document.querySelector('.tocador__posicao');
        r.value = '900'; r.dispatchEvent(new Event('input', { bubbles: true })); }""")
    conferir(pagina.evaluate("() => document.getElementById('audio').currentTime") == 900,
             "arrastar a posição leva o áudio para lá")
    conferir(pagina.evaluate(TOCADOR)["tempo"] == "15:00 / 30:00", "e o tempo acompanha")
    pagina.click(".barra [data-aba='notas']")
    conferir(pagina.is_visible(".reuniao-aberta .tocador"), "o tocador continua na aba Notas")

    # Numa reunião comprida a coluna passa da altura mínima e quem rola é o
    # .conteudo — o tocador precisa continuar grudado no pé, e não só na
    # primeira pintura: é o sticky que segura, não a altura mínima.
    pagina.evaluate(TRANSCRICAO_LONGA)
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    abrir_reuniao(pagina, "Comunicação")
    pagina.wait_for_function(
        "() => document.querySelectorAll('.revisao .trecho, .revisao [data-indice]').length > 60",
        timeout=5000)
    pagina.evaluate("() => { document.querySelector('.conteudo').scrollTop = 3000; }")
    pagina.wait_for_timeout(150)
    preso = pagina.evaluate("""() => {
        const t = document.querySelector('.tocador').getBoundingClientRect();
        return Math.abs(t.bottom - innerHeight) <= 1;
    }""")
    conferir(preso, "e continua grudado no pé com a transcrição comprida rolada")


def prova_tocador_troca_de_reuniao(pagina) -> None:
    abrir_reuniao(pagina, "Comunicação")
    pagina.click("#corpo-transcricao .trecho >> nth=1")
    pagina.click("#voltar")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    conferir(pagina.evaluate("() => !document.getElementById('audio').hasAttribute('src')"),
             "sair da reunião solta o áudio")
    abrir_reuniao(pagina, "Sherlock")
    conferir(pagina.evaluate(TOCADOR)["tempo"] == "00:00 / 30:00", "a reunião seguinte começa com o tocador zerado")
    # Um evento do <audio> depois da troca não pode repintar o tocador que saiu.
    pagina.evaluate("() => document.getElementById('audio').dispatchEvent(new Event('play'))")
    conferir(pagina.locator(".tocador").count() == 1, "há um tocador só na página")


def prova_ata_so_acompanha_a_ata(pagina) -> None:
    # A separação de falantes roda sobre a legenda de uma reunião que já abre em
    # abas. A aba Ata não pode tomá-la por uma ata sendo escrita: diria
    # "Escrevendo…", e o Parar dela cancelaria a separação.
    abrir_reuniao(pagina, "Comunicação")
    caminho = pagina.evaluate("() => window.__gravacoes.find((g) => g.caminho.includes('13-59')).caminho")
    pagina.evaluate(TAREFA_EM_CURSO, [caminho, "falantes", "diarizacao"])
    pagina.wait_for_timeout(30)
    pagina.click("#aba-ata")
    pagina.wait_for_selector("#painel-ata .ata__texto", timeout=5000)
    conferir(pagina.locator("#painel-ata .aa-progresso").count() == 0,
             "com a separação de falantes rodando, a aba Ata não mostra andamento")
    botao = pagina.text_content("#painel-ata [data-acao='ata']")
    conferir(botao == "Refazer ata", f"e o botão continua sendo o da ata ({botao!r})")


def prova_notas_tocam(pagina) -> None:
    pagina.evaluate("() => { window.__notas = 'abertura\\n[00:00:04] Carol começa\\nsem tempo'; }")
    abrir_reuniao(pagina, "Comunicação")
    pagina.click(".barra [data-aba='notas']")
    pagina.wait_for_selector("#painel-notas .notas__momento", timeout=5000)
    momentos = pagina.eval_on_selector_all("#painel-notas .notas__momento", "els => els.map((e) => e.textContent)")
    conferir(momentos == ["00:00:04 Carol começa"], f"cada linha com tempo vira um botão ({momentos})")
    pagina.click("#painel-notas .notas__momento")
    tocou = pagina.evaluate("() => window.__tocou")
    conferir(tocou and tocou["t"] == 4, f"e o botão toca dali ({tocou})")
    pagina.focus("#painel-notas .notas__texto")
    pagina.keyboard.press("Control+End")
    pagina.keyboard.type("\n[00:01:00] novo")
    conferir(pagina.eval_on_selector_all("#painel-notas .notas__momento", "els => els.length") == 2,
             "escrever uma marca nova acrescenta o botão")
    conferir(pagina.evaluate("() => document.activeElement.classList.contains('notas__texto')"),
             "sem tirar o cursor de quem escreve")


def prova_trilho_sem_atas(pagina) -> None:
    conferir(pagina.locator("#ir-atas").count() == 0, "Atas saiu do trilho: a ata mora na reunião")
    ordem = pagina.eval_on_selector_all(".trilho__item", "els => els.map((e) => e.id)")
    conferir(ordem == ["ir-gravador", "ir-reunioes", "ir-projetos", "ir-config"],
             f"o trilho é Gravador, Reuniões, Projetos, Ajustes ({ordem})")
    caminho = pagina.evaluate("() => window.__gravacoes[4].caminho")
    pagina.evaluate(TAREFA_EM_CURSO, [caminho, "ata", "lendo"])
    pagina.wait_for_timeout(30)
    conferir(pagina.get_attribute("#ir-reunioes", "data-ocupado") == "true",
             "escrever a ata acende a bolinha de Reuniões")
    rotulo = pagina.get_attribute("#ir-reunioes", "aria-label") or ""
    conferir("escrevendo a ata" in rotulo, f"e a bolinha diz que é a ata, e não a transcrição ({rotulo!r})")


def prova_endereco_de_atas(pagina) -> None:
    # O --tela atas das fotos antigas não pode cair numa tela em branco.
    pagina.evaluate("() => { location.hash = 'atas'; location.reload(); }")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    conferir(True, "o endereço antigo de Atas cai na lista de Reuniões")


def prova_reuniao_pelo_endereco(pagina) -> None:
    # O --tela do app (e as fotos de documentação) abrem uma reunião numa aba.
    pagina.evaluate("() => { location.hash = 'revisao=4&notas'; location.reload(); }")
    pagina.wait_for_selector(".barra [role='tab']", timeout=5000)
    conferir(pagina.evaluate(ABA_ESCOLHIDA) == "notas", "'#revisao=4&notas' abre a reunião na aba Notas")


def prova_troca_de_etapa(pagina) -> None:
    linha_por_titulo(pagina, "Semanal")
    pagina.evaluate("() => window.__linha.click()")
    caminho = pagina.evaluate("() => window.__linha.dataset.gravacao")
    etapa = ("([c, e]) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: "
             "{ gravacao: c, nome: 'x', tarefa: 'transcricao', etapa: e, fracao: 0.5, texto: '', "
             "comecou_em: '', terminou: false, erro: null, cancelada: false }, ultimo: null } })")
    pagina.evaluate(etapa, [caminho, "asr"])
    pagina.wait_for_timeout(30)
    pagina.evaluate("() => { window.__botao = document.querySelector('.reunioes__painel [data-acao]'); "
                    "window.__botao.focus(); }")
    pagina.evaluate(etapa, [caminho, "diarizacao"])
    pagina.wait_for_timeout(30)
    conferir(pagina.evaluate("() => window.__linha.lastElementChild.textContent") == "Separando falantes…",
             "a etiqueta acompanha a etapa")
    conferir(pagina.evaluate("() => window.__botao.isConnected && document.activeElement === window.__botao"),
             "trocar de etapa não recria o botão do painel, e o foco fica nele")


def prova_fim_rele_o_nucleo(pagina) -> None:
    # Retranscrever uma reunião que tem ata deixa a ata velha no disco: o
    # núcleo diz ata_velha, e a lista tem de acreditar nele e não num palpite.
    linha_por_titulo(pagina, "Comunicação")
    pagina.evaluate("() => window.__linha.click()")
    caminho = pagina.evaluate("() => window.__linha.dataset.gravacao")
    fim = ("([c, t]) => window.__emitir({ tipo: 'transcricoes', transcricoes: { atual: null, ultimo: "
           "{ gravacao: c, nome: 'x', tarefa: t, etapa: 'montagem', fracao: 1, texto: '', "
           "comecou_em: '', terminou: true, erro: null, cancelada: false } } })")
    pagina.evaluate("(c) => { window.__gravacoes.find((g) => g.caminho === c).ata_velha = true; }", caminho)
    pagina.evaluate(fim, [caminho, "transcricao"])
    pagina.wait_for_timeout(50)
    conferir(pagina.evaluate("() => window.__linha.lastElementChild.textContent") == "Ata desatualizada",
             "retranscrita com ata, a linha diz 'Ata desatualizada'")
    conferir(pagina.get_attribute(".reunioes__painel [data-acao]", "data-acao") == "refazer-ata",
             "e o painel oferece refazer a ata")
    # A ata terminou com a pessoa parada na lista: resumo e pendências chegam.
    linha_por_titulo(pagina, "Sherlock")
    pagina.evaluate("() => window.__linha.click()")
    caminho = pagina.evaluate("() => window.__linha.dataset.gravacao")
    pagina.evaluate("""(c) => Object.assign(window.__gravacoes.find((g) => g.caminho === c), {
        tem_ata: true, pendencias: 2, resumo: 'O NOC assume o plantão de sábado.',
        pendencias_inicio: ['Escala do sábado — Marcos — sexta', 'Contato do NOC — André — [prazo a definir]'] })""",
                    caminho)
    pagina.evaluate(fim, [caminho, "ata"])
    pagina.wait_for_timeout(50)
    conferir(pagina.evaluate("() => window.__linha.lastElementChild.textContent") == "Ata pronta",
             "a ata terminou, e a linha diz 'Ata pronta'")
    meta = pagina.evaluate("() => window.__linha.querySelector('.reuniao-linha__meta').textContent")
    conferir("2 itens na ata" in meta, f"e a linha conta os itens da ata nova ({meta!r})")
    conferir("plantão de sábado" in (pagina.text_content(".reunioes__painel") or ""),
             "e o painel mostra o resumo da ata nova")


def prova_teclado(pagina) -> None:
    paradas = pagina.eval_on_selector_all(".reuniao-linha", "els => els.filter((e) => e.tabIndex === 0).length")
    conferir(paradas == 1, f"a lista é uma parada de Tab só ({paradas} linhas com tabIndex 0)")
    pagina.focus(".reuniao-linha[tabindex='0']")
    pagina.keyboard.press("ArrowDown")
    segunda = pagina.evaluate("() => document.activeElement.querySelector('.reuniao-linha__titulo').textContent")
    conferir(segunda == "Semanal — Beegol · Uberlândia", f"a seta para baixo vai à próxima linha ({segunda!r})")
    conferir(pagina.evaluate("() => document.activeElement.getAttribute('aria-pressed')") == "true",
             "e a escolhe")
    pagina.keyboard.press("Tab")
    conferir(pagina.evaluate("() => Boolean(document.activeElement.closest('.reunioes__painel'))"),
             "um Tab depois da lista cai no painel")
    pagina.keyboard.press("Shift+Tab")
    pagina.keyboard.press("ArrowUp")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".revisao", timeout=5000)
    conferir(True, "Enter numa linha abre a reunião, como o duplo clique")


def prova_janela_intermediaria(pagina) -> None:
    conferir(pagina.is_visible(".reunioes__painel"), "a 1000 px o painel aparece")
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "e a lista cabe, sem rolagem lateral")
    aviso = pagina.evaluate("""() => {
        const e = document.querySelector('.reuniao-linha__aviso');
        return e && e.offsetParent !== null ? e.textContent : null;
    }""")
    conferir(aviso == "O microfone não teve áudio nenhum.",
             f"o aviso da gravação aparece escrito na linha, e não só ao passar o mouse ({aviso!r})")


prova_janela_intermediaria.janela = (1000, 700)


def prova_calendario_cabe_na_janela(pagina) -> None:
    # Na janela estreita o botão de data fica perto da borda direita, e o
    # painel preso à esquerda dele saía da tela.
    abrir_data(pagina)
    cabe = pagina.evaluate("""() => {
        const r = document.querySelector('.popover').getBoundingClientRect();
        return [Math.round(r.left), Math.round(r.right), innerWidth];
    }""")
    conferir(cabe[0] >= 0 and cabe[1] <= cabe[2], f"o calendário aberto cabe inteiro na janela ({cabe})")
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "e não cria rolagem lateral")


prova_calendario_cabe_na_janela.janela = (860, 700)


def ir_para_semana(pagina) -> None:
    pagina.click(".barra [data-vista='semana']")
    pagina.wait_for_selector(".semana .semana__dia", timeout=3000)


def segunda_de(d: date) -> date:
    return d - timedelta(days=d.weekday())


def no_acervo(de: date, ate: date, hoje: date | None = None) -> int:
    hoje = hoje or date.today()
    return sum(1 for d in DIAS_DO_ACERVO if de <= hoje - timedelta(days=d) <= ate)


# O dia desta semana em que uma prova com `relogio` roda: a suíte não pode
# depender do dia em que é rodada, e o que quebra num domingo tem de quebrar hoje.
DOMINGO = lambda: segunda_de(date.today()) + timedelta(days=6)  # noqa: E731


def cartoes(pagina) -> list[str]:
    return pagina.eval_on_selector_all(".semana__cartao .semana__titulo", "els => els.map((e) => e.textContent)")


def prova_semana(pagina) -> None:
    vista = lambda: pagina.eval_on_selector_all(  # noqa: E731
        ".barra [data-vista]", "els => els.filter((e) => e.getAttribute('aria-pressed') === 'true').map((e) => e.dataset.vista)")
    conferir(vista() == ["lista"], f"Reuniões abre na lista, com Lista e Semana na barra ({vista()})")
    ir_para_semana(pagina)
    conferir(vista() == ["semana"] and not pagina.is_visible(".reunioes__lista"), "Semana troca a lista pela semana")
    conferir(not pagina.is_visible("#filtro-data"), "e o filtro de data sai, porque quem escolhe a data é a semana")

    hoje = date.today()
    seg = segunda_de(hoje)
    fim_de_semana = no_acervo(seg + timedelta(days=5), seg + timedelta(days=6)) > 0
    colunas = pagina.eval_on_selector_all(".semana__dia", "els => els.map((e) => e.dataset.dia)")
    conferir(len(colunas) == (7 if fim_de_semana else 5) and colunas[0] == seg.isoformat(),
             f"de segunda a sexta, e o fim de semana só com gravação ({len(colunas)} colunas)")
    de_hoje = pagina.eval_on_selector_all(".semana__dia--hoje .semana__titulo", "els => els.map((e) => e.textContent)")
    conferir(de_hoje == ["Sherlock Diário — Status e Ações", "Semanal — Beegol · Uberlândia", "Reunião de lideranças"],
             f"hoje vem marcado, com as reuniões dele em ordem de hora ({de_hoje})")
    conferir(len(cartoes(pagina)) == no_acervo(seg, seg + timedelta(days=6)),
             f"a semana tem as reuniões dela ({len(cartoes(pagina))})")
    sub = pagina.text_content("#subtitulo")
    conferir("semana de" in sub, f"o subtítulo diz a semana ({sub!r})")
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "a semana cabe na largura da janela")

    buscar(pagina, "sherlock")
    conferir(cartoes(pagina) == ["Sherlock Diário — Status e Ações"], "a busca continua filtrando na semana")
    ativo = pagina.evaluate("() => document.activeElement && document.activeElement.id")
    conferir(ativo == "busca-reunioes", f"sem tirar o cursor do campo ({ativo!r})")
    buscar(pagina, "")

    rotulo = lambda: pagina.text_content(".semana-nav__escolher").strip()  # noqa: E731
    agora = rotulo()
    pagina.click(".semana-nav [aria-label='Semana anterior']")
    pagina.wait_for_timeout(50)
    conferir(rotulo() != agora and len(cartoes(pagina)) == no_acervo(seg - timedelta(days=7), seg - timedelta(days=1)),
             f"‹ vai à semana anterior ({rotulo()!r}, {len(cartoes(pagina))} reuniões)")
    rotulo_do_foco = pagina.evaluate("() => document.activeElement.getAttribute('aria-label')")
    conferir(rotulo_do_foco == "Semana anterior", f"e o foco fica no ‹, para clicar de novo ({rotulo_do_foco!r})")
    pagina.click(".semana-nav >> text=Hoje")
    pagina.wait_for_timeout(50)
    conferir(rotulo() == agora, "Hoje volta à semana de hoje")

    pagina.click(".semana-nav__escolher")
    pagina.wait_for_selector(".popover .calendario", timeout=2000)
    dia_no_calendario(pagina, hoje - timedelta(days=45))
    conferir(cartoes(pagina) == ["Planejamento trimestral"],
             f"escolher um dia no calendário mostra a semana dele ({cartoes(pagina)})")
    conferir(not pagina.is_visible(".popover"), "e fecha o calendário")


def prova_semana_abre_e_volta(pagina) -> None:
    ir_para_semana(pagina)
    pagina.click(".semana-nav [aria-label='Semana anterior']")
    pagina.wait_for_timeout(50)
    antes = pagina.text_content(".semana-nav__escolher").strip()
    # Sete dias atrás é sempre a semana anterior; seis, no domingo, ainda é esta.
    pagina.dblclick(".semana__cartao >> text=Agente de Crédito — kickoff")
    pagina.wait_for_selector(".barra [role='tab']", timeout=5000)
    conferir(True, "o duplo clique no cartão abre a reunião, como na lista")
    pagina.click("#voltar")
    pagina.wait_for_selector(".semana .semana__dia", timeout=5000)
    conferir(pagina.text_content(".semana-nav__escolher").strip() == antes,
             "← Reuniões volta à semana, na mesma semana")
    pagina.click(".barra [data-vista='lista']")
    pagina.wait_for_selector(".reuniao-linha", timeout=3000)
    conferir(pagina.is_visible("#filtro-data") and not pagina.is_visible(".semana-nav"),
             "Lista devolve a lista, com o filtro de data, e tira a navegação da semana")


def prova_semana_abre_e_volta_no_domingo(pagina) -> None:
    # A mesma prova, com o relógio num domingo: ela falhava um dia em sete.
    prova_semana_abre_e_volta(pagina)


prova_semana_abre_e_volta_no_domingo.relogio = lambda: f"{DOMINGO().isoformat()}T12:00:00"


def prova_semana_hoje_vira_a_semana(pagina) -> None:
    # A bandeja fica aberta dias a fio — fechar a janela só esconde —, e a tela
    # não se remonta. Na segunda de manhã, Hoje tem de ir à semana nova.
    domingo = DOMINGO()
    segunda = domingo + timedelta(days=1)
    ir_para_semana(pagina)
    primeira = lambda: pagina.evaluate("() => document.querySelector('.semana__dia').dataset.dia")  # noqa: E731
    conferir(primeira() == (domingo - timedelta(days=6)).isoformat(), "no domingo à noite, a semana é a que acaba nele")
    pagina.clock.set_system_time(f"{segunda.isoformat()}T08:00:00")
    pagina.click(".semana-nav >> text=Hoje")
    pagina.wait_for_timeout(50)
    conferir(primeira() == segunda.isoformat(), f"na segunda de manhã, Hoje vai à semana nova ({primeira()!r})")
    hoje_marcado = pagina.evaluate("() => document.querySelector('.semana__dia--hoje')?.dataset.dia")
    conferir(hoje_marcado == segunda.isoformat(), f"e marca a segunda como hoje ({hoje_marcado!r})")
    conferir("semana-nav__hoje--agora" in (pagina.get_attribute(".semana-nav__hoje", "class") or ""),
             "e o Hoje diz que está na semana de hoje")
    # Quem estava na semana de hoje continua nela ao voltar pelo trilho.
    pagina.clock.set_system_time(f"{(segunda + timedelta(days=7)).isoformat()}T08:00:00")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".semana .semana__dia", timeout=5000)
    conferir(primeira() == (segunda + timedelta(days=7)).isoformat(),
             f"e remontar a tela na outra segunda abre a semana dela ({primeira()!r})")


prova_semana_hoje_vira_a_semana.relogio = lambda: f"{DOMINGO().isoformat()}T23:58:00"


def prova_semana_fim_de_semana_numa_linha(pagina) -> None:
    # 1200 px é a largura da janela a 100%. Sábado e domingo entram juntos, e
    # juntos ficam: lado a lado com a semana, ou os dois na linha de baixo.
    ir_para_semana(pagina)
    topos = lambda: pagina.eval_on_selector_all(".semana__dia", "els => els.map((e) => Math.round(e.getBoundingClientRect().top))")  # noqa: E731
    t = topos()
    conferir(len(t) == 7 and len(set(t)) == 1, f"a 1200 px, as sete colunas numa linha só ({t})")
    pagina.set_viewport_size({"width": 1000, "height": 800})
    pagina.wait_for_timeout(100)
    t = topos()
    conferir(t[5] == t[6] and t[5] > t[4], f"a 1000 px, sábado e domingo descem juntos ({t})")


prova_semana_fim_de_semana_numa_linha.janela = (1200, 800)
# Num sábado, as reuniões de "hoje" do acervo caem no fim de semana.
prova_semana_fim_de_semana_numa_linha.relogio = lambda: f"{(DOMINGO() - timedelta(days=1)).isoformat()}T12:00:00"


def prova_semana_filtro_esconde(pagina) -> None:
    # Os critérios ficam na memória do módulo: um filtro deixado ontem na lista
    # continua valendo na semana de hoje, e ela não pode dizer que não houve nada.
    ir_para_semana(pagina)
    seg = segunda_de(date.today())
    total = no_acervo(seg, seg + timedelta(days=6))
    buscar(pagina, "zzzz")
    sub = pagina.text_content("#subtitulo")
    conferir(f"0 de {total}" in sub, f"o subtítulo diz quantas a semana tem, e quantas sobraram ({sub!r})")
    de_hoje = pagina.text_content(".semana__dia--hoje")
    conferir("Nenhuma com esses filtros" in de_hoje, f"o dia que tinha reuniões diz que o filtro as escondeu ({de_hoje!r})")
    conferir(pagina.is_visible(".semana .reunioes__vazio button"), "e a semana oferece limpar os filtros")
    pagina.click(".semana .reunioes__vazio button")
    pagina.wait_for_timeout(50)
    conferir(len(cartoes(pagina)) == total, "Limpar filtros devolve a semana inteira")


def prova_popover_fecha_com_shift_tab(pagina) -> None:
    # Voltar com Shift+Tab passa pelo botão que abriu; o painel tem de fechar
    # quando o foco sai dos dois, como fecha com Tab para a frente.
    for abrir_painel, gatilho in [(lambda: abrir_data(pagina), "#filtro-data"),
                                  (None, ".semana-nav__escolher")]:
        if abrir_painel is None:
            ir_para_semana(pagina)
            pagina.click(gatilho)
            pagina.wait_for_selector(".popover .calendario", timeout=2000)
        else:
            abrir_painel()
        for _ in range(20):
            if pagina.evaluate(f"() => document.activeElement === document.querySelector('{gatilho}')"):
                break
            pagina.keyboard.press("Shift+Tab")
        pagina.keyboard.press("Shift+Tab")
        conferir(not pagina.is_visible(".popover"), f"Shift+Tab para fora fecha o painel de {gatilho}")
        conferir(pagina.get_attribute(gatilho, "aria-expanded") == "false", "e o botão diz que fechou")


def prova_semana_clique_mostra_o_resumo(pagina) -> None:
    # Achado no percurso do dono em 24/09/2026: na semana, o clique ia direto à
    # reunião, e o que o painel da lista mostra — o próximo passo, o que a ata
    # diz, as pendências — não se via.
    ir_para_semana(pagina)
    cartao = ".semana__cartao >> text=Reunião de lideranças"
    pagina.click(cartao)
    pagina.wait_for_timeout(50)
    conferir(pagina.locator(".reuniao-aberta").count() == 0, "um clique no cartão não sai da semana")
    conferir(pagina.is_visible(".semana__detalhe .reunioes__painel"), "e abre o painel da reunião por cima")
    conferir("Reunião de lideranças" in (pagina.text_content(".semana__detalhe") or ""), "com a reunião clicada")
    marcado = pagina.eval_on_selector_all(".semana__cartao[aria-pressed='true'] .semana__titulo",
                                          "els => els.map((e) => e.textContent)")
    conferir(marcado == ["Reunião de lideranças"], f"e o cartão fica marcado ({marcado})")
    conferir(pagina.evaluate(A_VISTA, ".semana__detalhe [data-acao]"), "com o próximo passo à vista")
    pagina.keyboard.press("Escape")
    conferir(not pagina.is_visible(".semana__detalhe"), "Esc fecha o painel")
    ativo = pagina.evaluate("() => document.activeElement.closest('.semana__cartao') !== null")
    conferir(ativo, "e devolve o foco ao cartão")
    pagina.click(cartao)
    pagina.click(".semana__detalhe [aria-label='Fechar o painel']")
    conferir(not pagina.is_visible(".semana__detalhe"), "o ✕ também fecha")
    pagina.focus(".semana__cartao >> nth=0")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".barra [role='tab']", timeout=5000)
    conferir(True, "Enter no cartão abre a reunião, como na lista")


def prova_semana_resumo_na_janela_estreita(pagina) -> None:
    # Na lista estreita o painel some; na semana ele é por cima, e cabe.
    ir_para_semana(pagina)
    pagina.click(".semana__cartao >> text=Reunião de lideranças")
    pagina.wait_for_timeout(50)
    caixa = pagina.evaluate("""() => { const r = document.querySelector('.semana__detalhe').getBoundingClientRect();
                                        return [Math.round(r.left), Math.round(r.right), innerWidth]; }""")
    conferir(pagina.is_visible(".semana__detalhe .reunioes__painel") and caixa[0] >= 0 and caixa[1] <= caixa[2],
             f"na janela estreita, o painel da semana aparece e cabe ({caixa})")


prova_semana_resumo_na_janela_estreita.janela = (860, 700)


def prova_painel_rola_sozinho(pagina) -> None:
    # Achado no percurso do dono em 24/09/2026: o painel mais alto que a janela
    # só mostrava o fim quando a lista inteira rolava até o fim.
    linha_por_titulo(pagina, "Comunicação")
    pagina.evaluate("() => window.__linha.click()")
    pagina.wait_for_timeout(50)
    m = pagina.evaluate("""() => { const p = document.querySelector('.reunioes__painel'), r = p.getBoundingClientRect();
                                    return { baixo: Math.round(r.bottom), janela: innerHeight,
                                             rola: p.scrollHeight > p.clientHeight }; }""")
    conferir(m["baixo"] <= m["janela"], f"o painel cabe na janela ({m})")
    conferir(m["rola"], "e rola sozinho quando o que ele mostra é mais alto")
    pagina.evaluate("() => { const p = document.querySelector('.reunioes__painel'); p.scrollTop = p.scrollHeight; }")
    pagina.wait_for_timeout(50)
    fim = pagina.evaluate("""() => { const p = document.querySelector('.reunioes__painel');
                                      return Math.round(p.lastElementChild.getBoundingClientRect().bottom) <= innerHeight
                                             && document.querySelector('.conteudo').scrollTop === 0; }""")
    conferir(fim, "o fim do painel se alcança rolando o painel, sem rolar a lista")


prova_painel_rola_sozinho.janela = (1280, 520)


def prova_semana_etiqueta(pagina) -> None:
    ir_para_semana(pagina)
    caminho = pagina.evaluate("() => window.__gravacoes[3].caminho")   # Sherlock, hoje
    pagina.evaluate("(c) => { window.__cartao = document.querySelector(`.semana__cartao[data-gravacao='${CSS.escape(c)}']`); }",
                    caminho)
    pagina.evaluate(TAREFA_EM_CURSO, [caminho, "ata", "lendo"])
    pagina.wait_for_timeout(50)
    etiqueta = pagina.evaluate("() => window.__cartao.lastElementChild.textContent")
    conferir(etiqueta == "Escrevendo a ata…", f"a etiqueta do cartão acompanha a tarefa ({etiqueta!r})")
    conferir(pagina.evaluate("(c) => window.__cartao === document.querySelector(`.semana__cartao[data-gravacao='${CSS.escape(c)}']`)",
                             caminho), "sem recriar o cartão")


def prova_semana_estreita(pagina) -> None:
    ir_para_semana(pagina)
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "a semana cabe numa janela estreita, sem rolagem lateral")
    conferir(pagina.evaluate(A_VISTA, ".semana-nav [aria-label='Próxima semana']"),
             "e a navegação da semana continua à vista na barra")


prova_semana_estreita.janela = (860, 700)


def prova_calendario_atravessa_o_mes(pagina) -> None:
    # As setas passam da borda do mês, e a grade tem de ir junto: o dia focado
    # sumir da tela deixaria o foco em lugar nenhum.
    hoje = date.today()
    abrir_data(pagina)
    pagina.keyboard.press("Home")
    for _ in range(hoje.day // 7 + 2):
        pagina.keyboard.press("ArrowUp")
    esperado = hoje - timedelta(days=hoje.weekday()) - timedelta(days=7 * (hoje.day // 7 + 2))
    focado = pagina.evaluate("() => document.activeElement.dataset.dia")
    conferir(focado == esperado.isoformat(), f"a seta atravessa o mês e leva o foco junto ({focado!r})")
    mes = pagina.text_content(".popover .calendario__mes")
    conferir(str(esperado.year) in mes and pagina.locator(f".popover [data-dia='{esperado.isoformat()}']").count() == 1,
             f"e a grade mostra o mês do dia focado ({mes!r})")


def prova_calendario_sobrevive_a_tarefa(pagina) -> None:
    # Os eventos de andamento chegam várias vezes por etapa. A barra da lista não
    # se redesenha com eles, e o calendário aberto nela também não pode fechar.
    abrir_data(pagina)
    pagina.keyboard.press("ArrowLeft")
    antes = pagina.evaluate("() => document.activeElement.dataset.dia")
    caminho = pagina.evaluate("() => window.__gravacoes[1].caminho")
    pagina.evaluate(TAREFA_EM_CURSO, [caminho, "asr", "asr"])
    pagina.evaluate(FIM_DE_TAREFA, [caminho, "asr"])
    pagina.wait_for_timeout(100)
    conferir(pagina.is_visible(".popover"), "uma tarefa andando não fecha o calendário aberto")
    depois = pagina.evaluate("() => document.activeElement.dataset.dia")
    conferir(depois == antes, f"nem tira o foco do dia ({antes!r} → {depois!r})")


def prova_semana_a_125(pagina) -> None:
    # A janela abre com 1200 px físicos, e a 125% de escala — a de notebook —
    # isso dá ~945 px: a barra está no limite de caber título e navegação.
    ir_para_semana(pagina)
    conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), "a 125%, a semana cabe sem rolagem lateral")
    for rotulo in ["Semana anterior", "Próxima semana"]:
        conferir(pagina.evaluate(A_VISTA, f".semana-nav [aria-label='{rotulo}']"), f"e o botão '{rotulo}' está à vista")
    conferir(pagina.evaluate(A_VISTA, ".barra [data-vista='lista']"), "e o Lista também")


prova_semana_a_125.janela = (945, 700)


def prova_semana_barra_troca_de_tela(pagina) -> None:
    # A navegação da semana mora na barra do topo, que é de todas as telas. A
    # reunião aberta tem outro título, e é pela troca de título que a barra
    # se esvazia (cabecalho, em app.js).
    ir_para_semana(pagina)
    cartao = ".semana__cartao >> text=Sherlock Diário"
    # "Sherlock Diário" é 9h de hoje — cedo o bastante para cair na coluna de
    # hoje, sob onde o painel abriria por padrão. Um clique nele não pode
    # esconder o próprio cartão atrás do painel que acabou de abrir: foi assim
    # que o duplo clique seguinte deixou de achar o cartão (conserto rodada 1,
    # mostrarDetalhe muda o painel para a esquerda quando cobriria o cartão).
    pagina.click(cartao)
    centro = pagina.eval_on_selector(
        cartao, "e => { const r = e.getBoundingClientRect(); return [r.left + r.width / 2, r.top + Math.min(r.height / 2, 10)]; }")
    no_ponto = pagina.evaluate(
        "([x, y]) => document.elementFromPoint(x, y)?.closest('.semana__cartao') != null", centro)
    conferir(no_ponto, "um clique no cartão não o esconde atrás do painel que acabou de abrir")
    pagina.dblclick(cartao)
    pagina.wait_for_selector(".barra [role='tab']", timeout=5000)
    conferir(pagina.locator(".barra .semana-nav, .barra [data-vista]").count() == 0,
             "na reunião aberta, a barra não mostra a navegação da semana")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".semana .semana__dia", timeout=5000)
    conferir(pagina.locator(".barra .semana-nav").count() == 1 and pagina.is_visible(".semana-nav"),
             "de volta a Reuniões, a semana e a navegação voltam, uma vez só")


def prova_semana_fechar_nao_abre_a_reuniao(pagina) -> None:
    # Conserto rodada 1: o painel muda de lado quando cobriria o cartão
    # clicado, mas o próprio ✕ dele continua por cima da grade. Clicar nele
    # logo depois de clicar o cartão não pode ser lido como o duplo clique
    # que abre a reunião — o painel tem de fechar, e só isso.
    ir_para_semana(pagina)
    cartao = ".semana__cartao >> text=Sherlock Diário"
    pagina.click(cartao)
    pagina.click(".semana__detalhe [aria-label='Fechar o painel']")
    conferir(not pagina.is_visible(".semana__detalhe"), "o ✕ fecha o painel")
    conferir(pagina.locator(".reuniao-aberta").count() == 0, "e não abre a reunião")


def prova_data_nao_rouba_o_foco(pagina) -> None:
    # Era o campo de data que aparecia e levava o foco; o botão só abre quando
    # se pede, e passar por ele com Tab não abre nada.
    pagina.focus("#filtro-cliente")
    pagina.keyboard.press("Tab")
    ativo = pagina.evaluate("() => document.activeElement.id")
    conferir(ativo == "filtro-data" and not pagina.is_visible(".popover"),
             f"passar pelo filtro de data com Tab não abre o calendário ({ativo!r})")



# Com a janela baixa, que é onde a barra fixa do topo cobriria o que recebe o
# foco. Era o cartão rolado da tela de Atas; é a aba Ata desde que ela existe.
prova_ata_na_reuniao_pedida.janela = (1280, 520)
prova_gerar_ata_na_reuniao_pedida.janela = (1280, 520)

FOCO_A_VISTA = """() => {
  const e = document.activeElement;
  if (!e || e === document.body) return false;
  const r = e.getBoundingClientRect();
  const alvo = document.elementFromPoint(r.left + r.width / 2, r.top + Math.min(r.height / 2, 10));
  return alvo === e || e.contains(alvo);
}"""


def prova_painel_sem_abrir_repetido(pagina) -> None:
    # Achado na revisão de 03/12/2026: "Transcrever" e "Abrir" abrem a mesma
    # gravação, e o painel mostrava os dois lado a lado.
    ACOES = ".reunioes__painel .reunioes__painel-acoes button"
    linha_por_titulo(pagina, "Semanal — Beegol")
    pagina.evaluate("() => window.__linha.click()")
    pagina.wait_for_timeout(50)
    rotulos = pagina.eval_on_selector_all(ACOES, "els => els.map((e) => e.textContent.trim())")
    conferir(rotulos == ["Transcrever"], f"a não transcrita tem um botão só ({rotulos})")
    linha_por_titulo(pagina, "Comunicação")
    pagina.evaluate("() => window.__linha.click()")
    pagina.wait_for_timeout(50)
    rotulos = pagina.eval_on_selector_all(ACOES, "els => els.map((e) => e.textContent.trim())")
    conferir(len(rotulos) == 2 and rotulos[-1] == "Abrir", f"a que já tem transcrição guarda o Abrir ({rotulos})")


def prova_semana_nao_cobre_os_filtros(pagina, com_briefing: bool = False) -> None:
    # Achado na revisão de 03/12/2026: a 945x610 o painel da semana, fixo no topo,
    # cobria a barra de filtros, e o cartão clicado deixava os filtros inalcançáveis.
    # Com o cartão do briefing (revisão da Tarefa 6, 09/12/2026), o painel caía
    # em cima de "Abrir o briefing" e do ✕: ele começa abaixo do cartão.
    if com_briefing:
        pagina.wait_for_selector(".reunioes__briefing", timeout=3000)
    ir_para_semana(pagina)
    alturas = pagina.evaluate("""() => ['.semana-nav [aria-label="Semana anterior"]',
        '.semana-nav [aria-label="Próxima semana"]', '.semana-nav__hoje',
        '.barra [data-vista="lista"]', '.barra [data-vista="semana"]']
      .map((s) => document.querySelector(s).offsetHeight)""")
    conferir(len(set(alturas)) == 1, f"‹ › Hoje, Lista e Semana têm a mesma altura ({alturas})")
    pagina.click(".semana__cartao >> text=Reunião de lideranças")
    pagina.wait_for_timeout(100)
    m = pagina.evaluate("""() => ({ painel: document.querySelector('.semana__detalhe').getBoundingClientRect().top,
        filtros: document.querySelector('.reunioes__ferramentas').getBoundingClientRect().bottom,
        baixo: document.querySelector('.semana__detalhe').getBoundingClientRect().bottom,
        janela: innerHeight })""")
    conferir(m["painel"] >= m["filtros"], f"o painel começa abaixo da barra de filtros ({m})")
    conferir(m["baixo"] <= m["janela"], f"e cabe na janela ({m})")
    # Com o cartão, a grade desce, e o clique no cartão da semana rola a tela
    # para alcançá-lo: a busca sai de vista por rolagem, não pelo painel.
    pagina.evaluate("() => { document.querySelector('.conteudo').scrollTop = 0; }")
    pagina.wait_for_timeout(100)
    conferir(pagina.evaluate(A_VISTA, "#busca-reunioes"), "a busca segue clicável com o painel aberto")
    pagina.evaluate("() => { document.querySelector('.conteudo').scrollTop = 40; }")
    pagina.wait_for_timeout(100)
    m = pagina.evaluate("""() => ({ painel: document.querySelector('.semana__detalhe').getBoundingClientRect().top,
        filtros: document.querySelector('.reunioes__ferramentas').getBoundingClientRect().bottom,
        rolou: document.querySelector('.conteudo').scrollTop })""")
    conferir(m["painel"] >= m["filtros"], f"e continua abaixo dela depois de rolar ({m})")
    if com_briefing:
        pagina.evaluate("() => { document.querySelector('.conteudo').scrollTop = 0; }")
        pagina.wait_for_timeout(100)
        m = pagina.evaluate("""() => ({ painel: document.querySelector('.semana__detalhe').getBoundingClientRect().top,
            cartao: document.querySelector('.reunioes__briefing').getBoundingClientRect().bottom })""")
        conferir(m["painel"] >= m["cartao"], f"com o cartão do briefing, o painel começa abaixo dele ({m})")
        conferir(pagina.evaluate(A_VISTA, ".reunioes__briefing .aa-btn-primario")
                 and pagina.evaluate(A_VISTA, "[aria-label='Dispensar o briefing']"),
                 "e 'Abrir o briefing' e o ✕ seguem clicáveis")
        pagina.click("[aria-label='Dispensar o briefing']")
        pagina.wait_for_timeout(100)
        m = pagina.evaluate("""() => ({ painel: document.querySelector('.semana__detalhe').getBoundingClientRect().top,
            filtros: document.querySelector('.reunioes__ferramentas').getBoundingClientRect().bottom })""")
        conferir(m["painel"] - m["filtros"] < 40, f"dispensado o cartão, o painel volta a subir até os filtros ({m})")


prova_semana_nao_cobre_os_filtros.janela = (945, 610)


def prova_semana_nao_cobre_o_briefing(pagina) -> None:
    prova_semana_nao_cobre_os_filtros(pagina, com_briefing=True)


prova_semana_nao_cobre_o_briefing.janela = (945, 610)


# ─────────────────────────────────────── a lista acertada (prancha 4A, §5.5)

# Um briefing para amanhã às 10:00, nascido do relógio da página: com data fixa
# o "amanhã" do rótulo quebraria no dia seguinte.
BRIEFING = """(() => {
  const a = new Date(); const d = new Date(a.getFullYear(), a.getMonth(), a.getDate() + 1, 10, 0);
  const p = (n) => String(n).padStart(2, "0");
  window.__briefing = { cliente: "Ponte Logística", projeto: "Roteirização", cliente_nome: "Ponte",
    titulo: "Roteirização — semanal", serie: "s1", texto: "Amanhã: Roteirização — semanal.",
    inicio: `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T10:00:00`,
    contagens: { vencidas_cliente: 1, abertas_cliente: 2, abertas_nossas: 2, ultima_conferida: "30/11" } };
})();"""

VERSAO_NOVA = """window.__atualizacao = { versao_instalada: "0.15.2",
  nova: { versao: "0.16.0", notas: "A lista acertada.", publicada: "2026-12-08", onde: null } };"""


def prova_cartao_do_briefing(pagina) -> None:
    pagina.wait_for_selector(".reunioes__briefing", timeout=3000)
    c = pagina.evaluate("""() => {
      const b = document.querySelector('.reunioes__briefing');
      const t = (s) => b.querySelector(s)?.textContent.trim() ?? null;
      return { rotulo: t('.reunioes__briefing-rotulo'), titulo: t('.reunioes__briefing-titulo'),
        chips: [...b.querySelectorAll('.reunioes__briefing-chips > *')].map((e) => e.textContent.trim()),
        botao: t('.aa-btn-primario'),
        dispensar: Boolean(b.querySelector('[aria-label="Dispensar o briefing"]')),
        baixo: b.getBoundingClientRect().bottom,
        lista: document.querySelector('.reunioes__lista').getBoundingClientRect().top,
        filtros: document.querySelector('.reunioes__ferramentas').getBoundingClientRect().bottom,
        topo: b.getBoundingClientRect().top };
    }""")
    conferir(c["rotulo"] == "Briefing pronto · amanhã, 10:00", f"o rótulo diz quando ({c['rotulo']!r})")
    conferir(c["titulo"] == "Roteirização — semanal", f"o cartão diz o título da reunião ({c['titulo']!r})")
    conferir(c["chips"] == ["1 vencida da Ponte", "2 pendências da Ponte", "2 nossas", "última conferida em 30/11"],
             f"os quatro chips do projeto ({c['chips']})")
    conferir(c["botao"] == "Abrir o briefing", f"o botão principal é 'Abrir o briefing' ({c['botao']!r})")
    conferir(c["dispensar"], "e há um ✕ para dispensar")
    conferir(c["topo"] >= c["filtros"] and c["baixo"] <= c["lista"],
             f"o cartão fica entre os filtros e a lista ({c})")
    conferir(not pagina.evaluate("() => [...document.querySelectorAll('#tela .aa-alerta')]"
                                 ".some((e) => e.textContent.includes('versão'))"),
             "nenhum aviso de versão na lista")
    # Empurrado de novo (o evento "briefing"), o cartão é trocado, e não somado.
    pagina.evaluate("() => window.__emitir({ tipo: 'briefing', briefing_pendente: window.__briefing })")
    pagina.wait_for_timeout(50)
    conferir(pagina.locator(".reunioes__briefing").count() == 1, "o evento empurrado troca o cartão, sem duplicar")
    pagina.click("[aria-label='Dispensar o briefing']")
    pagina.wait_for_timeout(50)
    vistos = pedidos(pagina, "briefing-visto")
    conferir(len(vistos) == 1 and vistos[0].get("cliente") == "Ponte Logística"
             and vistos[0].get("projeto") == "Roteirização", f"o ✕ pede briefing-visto do projeto ({vistos})")
    conferir(pagina.locator(".reunioes__briefing").count() == 0, "e tira o cartão")


prova_cartao_do_briefing.janela = (945, 610)
prova_cartao_do_briefing.antes = BRIEFING
prova_semana_nao_cobre_o_briefing.antes = BRIEFING


def prova_cartao_abre_o_briefing(pagina) -> None:
    pagina.wait_for_selector(".reunioes__briefing", timeout=3000)
    pagina.click(".reunioes__briefing >> text=Abrir o briefing")
    pagina.wait_for_timeout(100)
    vistos = pedidos(pagina, "briefing-visto")
    conferir(len(vistos) == 1, f"abrir também dá o briefing por visto ({vistos})")
    projeto = pedidos(pagina, "projeto")
    conferir(any(q.get("projeto") == "Roteirização" for q in projeto), f"e abre o projeto dele ({projeto})")


prova_cartao_abre_o_briefing.antes = BRIEFING


def prova_cartao_sem_contagens(pagina) -> None:
    # Um núcleo antigo, ou um projeto que não se leu: sem contagens, sem chips —
    # e o cartão continua de pé, com o título e o botão.
    pagina.wait_for_selector(".reunioes__briefing", timeout=3000)
    chips = pagina.locator(".reunioes__briefing-chips > *").count()
    conferir(chips == 0, f"sem contagens, nenhum chip ({chips})")
    conferir(pagina.text_content(".reunioes__briefing-titulo") == "Roteirização — semanal",
             "e o título continua")


prova_cartao_sem_contagens.antes = BRIEFING + "delete window.__briefing.contagens;"


def prova_versao_nova_vira_ponto(pagina) -> None:
    pagina.wait_for_selector("#ir-config[data-novidade='true']", timeout=3000)
    conferir(True, "saiu versão nova: o item Ajustes do trilho fica com o ponto aceso")
    conferir(pagina.get_attribute("#ir-config", "aria-label") == "Ajustes — saiu versão nova",
             f"e o leitor de tela ouve por quê ({pagina.get_attribute('#ir-config', 'aria-label')!r})")
    pagina.wait_for_timeout(400)   # a transição de entrada do ponto
    ponto = pagina.eval_on_selector("#ir-config .trilho__ponto", """e => {
      const s = getComputedStyle(e); return { opacidade: s.opacity, pulso: s.animationName }; }""")
    conferir(ponto["opacidade"] == "1", f"o ponto se vê ({ponto})")
    conferir(ponto["pulso"] == "none", f"e fica parado: pulsar é das bolinhas de trabalho ({ponto})")
    conferir(not pagina.evaluate("() => [...document.querySelectorAll('#tela .aa-alerta')]"
                                 ".some((e) => e.textContent.includes('versão'))"),
             "e a lista de Reuniões não tem mais o aviso de versão")
    # Abrir Ajustes › Geral mostra o aviso e apaga o ponto: tools/provar_ajustes.py,
    # prova_geral_versao_nova — esta ponte falsa não responde o que Ajustes lê.


prova_versao_nova_vira_ponto.janela = (945, 610)
prova_versao_nova_vira_ponto.antes = VERSAO_NOVA


def prova_versao_nova_na_segunda_visita(pagina) -> None:
    # Revisão da Tarefa 6: a janela vive semanas sem recarregar (o app sobe
    # com o Windows e só se esconde), e conferir só na subida deixava de fora a
    # versão que saísse depois. A conferência acompanha a visita à lista.
    pagina.wait_for_timeout(200)
    conferir(pagina.get_attribute("#ir-config", "data-novidade") != "true", "sem versão nova, o ponto fica apagado")
    pagina.evaluate("() => { window.__atualizacao = { versao_instalada: '0.15.2', "
                    "nova: { versao: '0.16.0', notas: '', publicada: '2026-12-08', onde: null } }; }")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector("#ir-config[data-novidade='true']", timeout=3000)
    conferir(True, "saiu a 0.16.0 com o app aberto: a próxima visita à lista acende o ponto")


prova_versao_nova_na_segunda_visita.janela = (945, 610)


def prova_versao_nova_com_aviso_desligado(pagina) -> None:
    pagina.wait_for_timeout(200)
    conferir(len(pedidos(pagina, "atualizacao")) >= 1, "o trilho pergunta pela versão")
    conferir(pagina.get_attribute("#ir-config", "data-novidade") != "true",
             "com o aviso desligado em Ajustes, o ponto não acende")


prova_versao_nova_com_aviso_desligado.antes = VERSAO_NOVA + "window.__config = { avisar_de_atualizacao: false };"


def prova_filtros_numa_linha(pagina) -> None:
    for largura, altura in [(945, 610), (1280, 800)]:
        pagina.set_viewport_size({"width": largura, "height": altura})
        pagina.wait_for_timeout(100)
        topos = pagina.evaluate("""() => ['#busca-reunioes', '#filtro-cliente', '#filtro-data', '#filtro-estado']
          .map((s) => Math.round(document.querySelector(s).getBoundingClientRect().top))""")
        conferir(max(topos) - min(topos) <= 4, f"a {largura} a busca e os três filtros ficam numa linha ({topos})")
        conferir(pagina.evaluate(SEM_ROLAGEM_LATERAL), f"e cabem a {largura}, sem rolagem lateral")
    pagina.set_viewport_size({"width": 945, "height": 610})
    pagina.select_option("#filtro-cliente", "Coca-Cola — CCIL")
    pagina.wait_for_timeout(50)
    topos = pagina.evaluate("""() => ['#busca-reunioes', '#filtro-estado']
      .map((s) => Math.round(document.querySelector(s).getBoundingClientRect().top))""")
    conferir(max(topos) - min(topos) <= 4, f"com um cliente de nome comprido escolhido, continua numa linha ({topos})")


prova_filtros_numa_linha.janela = (945, 610)


def prova_meta_conta_itens_na_ata(pagina) -> None:
    linha_por_titulo(pagina, "Comunicação")
    meta = pagina.evaluate("() => window.__linha.querySelector('.reuniao-linha__meta').textContent")
    conferir("3 itens na ata" in meta, f"a linha conta os itens da ata ({meta!r})")
    metas = pagina.eval_on_selector_all(".reuniao-linha__meta", "els => els.map((e) => e.textContent)")
    conferir(not any("pendência" in m for m in metas), f"e nenhuma linha fala em pendência ({metas})")
    pagina.evaluate("() => window.__linha.click()")
    pagina.wait_for_timeout(50)
    rotulos = pagina.eval_on_selector_all(".reunioes__painel .reunioes__rotulo", "els => els.map((e) => e.textContent)")
    conferir("3 itens na ata" in rotulos and not any("pendência" in r for r in rotulos),
             f"o painel também diz 'itens na ata' ({rotulos})")


PROVAS = [prova_reuniao_cabe_em_945, prova_proximo_passo_na_reuniao, prova_conferencia_em_sequencia,
          prova_conferencia_conferida_abre_o_email, prova_conferida_reve_os_itens,
          prova_conferir_pela_lista, prova_conferencia_geracao_no_meio,
          prova_conferencia_tudo_visto_abre_no_fim, prova_principal_nao_refaz_ata_de_fora, prova_selo_das_notas, prova_projeto_volta_pela_barra, prova_grupos, prova_busca, prova_filtros, prova_filtro_de_data, prova_calendario, prova_calendario_cabe_na_janela,
          prova_calendario_atravessa_o_mes, prova_calendario_sobrevive_a_tarefa,
          prova_sem_resultado, prova_criterios_sobrevivem,
          prova_painel, prova_transcricao_em_curso, prova_janela_estreita, prova_ata_na_reuniao_pedida,
          prova_gerar_ata_na_reuniao_pedida, prova_troca_de_etapa, prova_fim_rele_o_nucleo,
          prova_teclado, prova_janela_intermediaria, prova_data_nao_rouba_o_foco,
          prova_reuniao_abas, prova_reuniao_teclado, prova_reuniao_cabecalho,
          prova_exportar_sem_cliente_e_projeto, prova_chip_do_vinculo, prova_apagar_pelo_menu,
          prova_apagar_fora_da_busca,
          prova_reuniao_falantes_da_ata, prova_renomear_e_trocar_de_reuniao, prova_barra_esvazia_no_preparo,
          prova_reuniao_ata, prova_ata_usa_o_tipo_do_projeto, prova_rotulo_do_tipo_de_ata,
          prova_dica_do_tocador_so_na_transcricao, prova_momentos_a_vista, prova_reuniao_gerar_ata, prova_preparo_vocabulario,
          prova_preparo_vocabulario_nao_atravessa_projeto,
          prova_preparo_curto, prova_preparo_ajustes_fechados, prova_preparo_sugestoes_a_vista,
          prova_preparo_andamento, prova_preparo_erro_devolve_o_formulario,
          prova_reuniao_pelo_endereco, prova_trilho_sem_atas, prova_endereco_de_atas,
          prova_reuniao_rolagem, prova_tocador, prova_tocador_troca_de_reuniao, prova_ata_so_acompanha_a_ata,
          prova_notas_tocam,
          prova_semana, prova_semana_abre_e_volta, prova_semana_etiqueta, prova_semana_estreita,
          prova_semana_a_125, prova_semana_barra_troca_de_tela, prova_semana_fechar_nao_abre_a_reuniao,
          prova_semana_abre_e_volta_no_domingo, prova_semana_hoje_vira_a_semana,
          prova_semana_fim_de_semana_numa_linha, prova_semana_filtro_esconde,
          prova_popover_fecha_com_shift_tab, prova_semana_clique_mostra_o_resumo,
          prova_semana_resumo_na_janela_estreita, prova_painel_rola_sozinho,
          prova_painel_sem_abrir_repetido, prova_semana_nao_cobre_os_filtros,
          prova_cartao_do_briefing, prova_cartao_abre_o_briefing, prova_cartao_sem_contagens,
          prova_versao_nova_vira_ponto, prova_versao_nova_na_segunda_visita,
          prova_versao_nova_com_aviso_desligado, prova_semana_nao_cobre_o_briefing,
          prova_filtros_numa_linha, prova_meta_conta_itens_na_ata]



def fotografar_conferencia(navegador, porta: int, pasta: Path) -> None:
    """A conferência a 945x610: a aba a conferir, a sequência num item, o fim, e a aba conferida."""
    pagina, _ = abrir(navegador, porta, 945, 610, extras=True)
    abrir_reuniao(pagina, "Revisão do orçamento")
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata [data-acao='conferir']", timeout=5000)
    pagina.screenshot(path=str(pasta / "conferencia-aba-a-conferir-945.png"))
    pagina.click("#painel-ata [data-acao='conferir']")
    pagina.wait_for_selector(".conferencia-seq", timeout=5000)
    pagina.screenshot(path=str(pasta / "conferencia-sequencia-abertura-945.png"))
    for _ in range(3):
        pagina.keyboard.press("Enter")
        pagina.wait_for_timeout(100)
    pagina.screenshot(path=str(pasta / "conferencia-sequencia-945.png"))
    for _ in range(3):
        pagina.keyboard.press("ArrowRight")
        pagina.wait_for_timeout(100)
    pagina.screenshot(path=str(pasta / "conferencia-sequencia-fim-945.png"))
    pagina.close()
    pagina, _ = abrir(navegador, porta, 945, 610, extras=True)
    abrir_reuniao(pagina, "Ata conferida")
    pagina.click(".barra [data-aba='ata']")
    pagina.wait_for_selector("#painel-ata [data-acao='abrir-no-email']", timeout=5000)
    pagina.screenshot(path=str(pasta / "conferencia-aba-conferida-945.png"))
    pagina.close()


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--fotos", type=Path, help="pasta onde deixar as fotos das telas")
    ap.add_argument("--so", help="só estas provas, separadas por vírgula (prova_filtros,prova_calendario)")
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
        print("falta o playwright: uv run --with playwright python tools/provar_reunioes.py",
              file=sys.stderr)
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
                relogio = getattr(prova, "relogio", lambda: None)()
                pagina, erros = abrir(navegador, porta, largura, altura, relogio=relogio,
                                      extras=getattr(prova, "extras", False),
                                      antes=getattr(prova, "antes", None))
                # Uma prova que estoura (um seletor que nunca aparece) conta como
                # falha, e as outras continuam: parar na primeira esconderia o
                # resto do que quebrou.
                try:
                    prova(pagina)
                except Exception as e:  # noqa: BLE001 — qualquer estouro é falha da prova
                    conferir(False, f"{prova.__name__} estourou: {str(e).splitlines()[0]}")
                conferir(not erros, f"sem erro de JavaScript {erros[:2] if erros else ''}")
                pagina.close()

            if args.fotos:
                args.fotos.mkdir(parents=True, exist_ok=True)
                for tema in ["escuro", "claro"]:
                    for largura, altura in [(1280, 800), (1000, 700)]:
                        pagina, _ = abrir(navegador, porta, largura, altura, tema)
                        pagina.screenshot(path=str(args.fotos / f"reunioes-{tema}-{largura}.png"))
                        pagina.close()
                # A lista da prancha 4A: o cartão do briefing, e o ponto da versão
                # nova no Ajustes do trilho.
                for tema in ["escuro", "claro"]:
                    pagina, _ = abrir(navegador, porta, 945, 610, tema, antes=BRIEFING + VERSAO_NOVA)
                    pagina.wait_for_selector(".reunioes__briefing", timeout=3000)
                    pagina.wait_for_selector("#ir-config[data-novidade='true']", timeout=3000)
                    pagina.screenshot(path=str(args.fotos / f"reunioes-briefing-{tema}-945.png"))
                    pagina.close()
                fotografar_conferencia(navegador, porta, args.fotos)
            navegador.close()
        srv.shutdown()

    if falhas:
        print(f"\n{len(falhas)} falha(s).", file=sys.stderr)
        return 1
    print("\ntudo certo.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
