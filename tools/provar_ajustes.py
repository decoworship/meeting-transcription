#!/usr/bin/env python3
"""Prova Ajustes › Clientes e projetos num Chromium de verdade.

**Por que existe.** A seção é mestre-detalhe (plano 4a do redesenho de UI,
spec 2026-09-23-ui-ux.md §3.4): um cliente escolhido que some depois de salvar,
uma contagem que não bate ou uma busca que tira o cursor de quem digita não dão
erro nenhum — só aparecem rodando.

Usa a ponte falsa e o servidor de tools/provar_reunioes.py, e responde antes
dela, por ``window.__responder``, o que esta tela lê e escreve: clientes,
preferências por projeto e os tipos de ata, com estado que muda ao salvar.

Uso::

    uv run --with playwright python tools/provar_ajustes.py [--so prova_x] [--fotos PASTA]
"""

from __future__ import annotations

import argparse
import json
import os
import socketserver
import sys
import threading
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent))
import provar_reunioes as R  # noqa: E402 — a ponte falsa e o servidor são os de lá

conferir = R.conferir

ESTADO = r"""
(() => {
  const clientes = {
    "Algar": ["Agentes", "Agente de Crédito"],
    "Beegol (interno)": ["App", "Gestão", "Marca"],
    "Coca-Cola — CCIL": ["Pedido Sugerido"],
    "Vivo": ["Sherlock", "Portabilidade", "URA", "Ofertas"],
  };
  const prefs = {
    "Algar::Agentes": { language: "pt", model_size: "large-v3", diarization: true,
      initial_prompt: "Agentes, Algar, Beegol, cobrança, Rafael, URA, Carol", tipo_de_ata: "cliente" },
    "Algar::Agente de Crédito": { tipo_de_ata: "cliente" },
  };
  const tipos = [{ id: "geral", nome: "Reunião geral" }, { id: "cliente", nome: "Reunião com cliente" }];
  window.__estado = { clientes, prefs };

  // A biblioteca de vozes do gabarito (aj-vozes.png): sete pessoas, três
  // amostras em quarentena, "Elio" e "Élio", e 48 amostras fora de uso.
  const A = (dia, extra = {}) => ({
    criada_em: `2026-09-${String(dia).padStart(2, "0")}T14:00:00`, duracao_s: 4.2,
    gravacao: `2026-09-${String(dia).padStart(2, "0")}_14-00-00`, faixa: "system", t0: 10, t1: 14,
    dispositivo: "Headset", quarentena: false, outro_modelo: false, regras_antigas: false,
    trecho: "Carol/a.wav", semelhanca: 0.82, ...extra,
  });
  const varias = (n, dia, extra = {}, aparelhos = ["Headset"]) =>
    Array.from({ length: n }, (_, i) => A(dia - (i % 9), { dispositivo: aparelhos[i % aparelhos.length], ...extra }));
  const pessoas = [
    ["Você (André)", [...varias(22, 17, { faixa: "mic" }, ["Microfone (USB)", "Headset"]), ...varias(20, 10, { regras_antigas: true })]],
    ["Carol Souza", [...varias(13, 16, {}, ["Headset", "Sala Conf B", "Notebook"]),
                     A(17, { quarentena: true, duracao_s: 3.1, dispositivo: "Sala Conf B", semelhanca: 0.41 })]],
    ["Marcos", [...varias(8, 15), A(16, { quarentena: true, duracao_s: 2.4, dispositivo: "Alto-falantes (Realtek)", semelhanca: 0.38 })]],
    ["Élio", varias(4, 12)],
    ["Heitor Lima", varias(5, 11)],
    ["Rafael Prado", [...varias(2, 14), A(17, { quarentena: true, duracao_s: 4.0, dispositivo: "Sala Conf B", semelhanca: 0.45, trecho: null })]],
    ["Elio", varias(2, 9)],
    ["Dimi Randel", [...varias(27, 9, { regras_antigas: true }), A(3, { outro_modelo: true, regras_antigas: true })]],
  ];
  let vozes = pessoas.map(([nome, amostras]) => ({ nome, amostras }));
  let parecidos = [{ a: "Elio", b: "Élio", semelhanca: 0.93 }];
  const numerar = () => { for (const p of vozes) p.amostras.forEach((a, i) => { a.indice = i; }); };
  numerar();
  const achar = (q) => {
    const p = vozes.find((x) => x.nome === q.pessoa);
    const a = p?.amostras[q.indice];
    return a && (!q.criada_em || a.criada_em === q.criada_em) ? [p, a] : [];
  };
  const tirar = (p, a) => { p.amostras.splice(p.amostras.indexOf(a), 1); if (!p.amostras.length) vozes.splice(vozes.indexOf(p), 1); };
  const pessoa = (nome) => vozes.find((x) => x.nome === nome) ?? (vozes.push({ nome, amostras: [] }), vozes.at(-1));
  window.__vozes = {
    responder(q) {
      let fez = true;
      if (q.op !== "vozes") {
        const [p, a] = achar(q);
        switch (q.op) {
          case "aprovar-voz": if (a) a.quarentena = false; else fez = false; break;
          case "esquecer-voz": if (a) tirar(p, a); else fez = false; break;
          case "mover-voz": if (a) { tirar(p, a); a.quarentena = false; pessoa(q.nome).amostras.push(a); } else fez = false; break;
          case "apagar-voz": vozes = vozes.filter((x) => x.nome !== q.pessoa); break;
          case "juntar-vozes": {
            const de = vozes.find((x) => x.nome === q.pessoa);
            vozes = vozes.filter((x) => x !== de);
            pessoa(q.nome).amostras.push(...de.amostras);
            vozes.sort((x, y) => x.nome.localeCompare(y.nome));
            break;
          }
        }
        numerar();
        const nomes = vozes.map((x) => x.nome);
        parecidos = parecidos.filter((x) => nomes.includes(x.a) && nomes.includes(x.b));
      }
      return fez ? { vozes, parecidos } : { erro: "a biblioteca de vozes mudou; a tela foi atualizada" };
    },
  };
  window.__responder = (q) => {
    const k = `${q.cliente}::${q.projeto}`;
    switch (q.op) {
      case "clientes": return { clientes };
      case "prefs": return { prefs: prefs[k] ?? null };
      case "modelos-de-ata": return { tipos };
      case "vozes": return window.__vozes.responder(q);
      case "aprovar-voz": case "esquecer-voz": case "mover-voz":
      case "apagar-voz": case "juntar-vozes": return window.__vozes.responder(q);
      case "gravador": return { gravador: window.__gravador ?? {} };
      // As abas de ajustes simples (plano 4b): o app.json, os dispositivos e o
      // catálogo com os dois modelos de falantes.
      case "config": return { config: window.__config ??= {} };
      case "salvar-config": window.__config = { ...q.config }; return {};
      case "dispositivos": return { dispositivos: {
        entradas: [{ id: "mic-1", nome: "Headset AN01", padrao: true }, { id: "mic-2", nome: "Webcam" }],
        saidas: [{ id: "out-1", nome: "Alto-falantes (Realtek)", padrao: true }],
        mic_id: "mic-2", loopback_id: "" } };
      case "escolher-dispositivo": return { gravador: window.__gravador ?? {} };
      case "catalogo": return { catalogo: [
        { pacote: { id: "large-v3", nome: "Large v3", familia: "asr" }, estado: "instalado", em_uso: true }],
        diarizadores: ["community-1", "nemotron-3"] };
      case "diagnostico": return { diagnostico: { marca: "PulseMeet", versao: "0.7.1", texto: "" } };
      case "salvar-projeto":
        (clientes[q.cliente] ??= []);
        if (!clientes[q.cliente].includes(q.projeto)) clientes[q.cliente].push(q.projeto);
        prefs[k] = { ...(prefs[k] ?? {}), ...q.prefs };
        return { clientes };
      // Como o núcleo: nome em uso é erro, e não um "ok" que não fez nada. Desde
      // o UI-10 as reuniões vão junto, e a resposta diz quantas (RenomeacaoDeProjetos).
      case "renomear-projeto": {
        if (clientes[q.cliente].includes(q.nome)) return { erro: "já existe um projeto com esse nome" };
        const l = clientes[q.cliente]; l[l.indexOf(q.projeto)] = q.nome;
        prefs[`${q.cliente}::${q.nome}`] = prefs[k]; delete prefs[k];
        return { clientes, texto: "2 reuniões foram junto para o nome novo." };
      }
      case "apagar-projeto":
        clientes[q.cliente] = clientes[q.cliente].filter((p) => p !== q.projeto);
        return { clientes };
      // Sem reunião nenhuma do cliente, o núcleo não manda texto.
      case "renomear-cliente":
        if (clientes[q.nome]) return { erro: "já existe um cliente com esse nome" };
        clientes[q.nome] = clientes[q.cliente]; delete clientes[q.cliente]; return { clientes };
      case "apagar-cliente": delete clientes[q.cliente]; return { clientes };
      // Como o núcleo: as reuniões mudam de projeto, e a resposta diz quantas.
      case "juntar-projetos":
        clientes[q.cliente] = clientes[q.cliente].filter((p) => p !== q.projeto);
        return { clientes, texto: "2 reuniões mudaram de projeto." };
      default: return null;
    }
  };
})();
"""


def abrir(navegador, porta: int, largura: int = 1280, altura: int = 800, tema: str | None = None,
          secao: str = "Clientes", antes: str | None = None):
    pagina = navegador.new_page(viewport={"width": largura, "height": altura})
    erros: list[str] = []
    pagina.on("pageerror", lambda e: erros.append(str(e)))
    pagina.add_init_script(R.PONTE_FALSA)
    pagina.add_init_script(ESTADO)
    if antes:
        pagina.add_init_script(antes)
    if tema:
        pagina.add_init_script(
            "document.addEventListener('DOMContentLoaded', () => "
            f"document.documentElement.dataset.tema = '{tema}')")
    pagina.goto(f"http://127.0.0.1:{porta}/index.html", wait_until="load")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    pagina.click("#ir-config")
    pagina.click(f".aba >> text={secao}")
    pagina.wait_for_selector({"Clientes": ".clientes__projeto", "Vozes": ".vozes__item", "Modelos": ".painel > .bloco"}
                             .get(secao, ".ajuste"), timeout=5000)
    pagina.wait_for_timeout(100)
    return pagina, erros


def textos(pagina, seletor: str) -> list[str]:
    return pagina.eval_on_selector_all(seletor, "els => els.map((e) => e.textContent.trim())")


def pedidos(pagina, op: str) -> list[dict]:
    return pagina.evaluate(f"() => window.__pedidos.filter((q) => q.op === {json.dumps(op)})")


def escolher_cliente(pagina, nome: str) -> None:
    pagina.click(f".clientes__cliente >> text={nome}")
    pagina.wait_for_timeout(100)


def linha_do_projeto(pagina, nome: str):
    return pagina.locator(".clientes__projeto", has=pagina.locator(f".clientes__nome:text-is('{nome}')"))


def ir_aos_parametros(pagina, nome: str) -> None:
    """Pelo "Abrir o projeto ›" da linha: é como os parâmetros se alcançam desde Ajustes (D1)."""
    linha_do_projeto(pagina, nome).get_by_text("Abrir o projeto ›").click()
    pagina.wait_for_selector("#projeto-idioma", timeout=5000)


def abrir_menu(pagina, nome: str) -> None:
    linha_do_projeto(pagina, nome).locator(".menu-acoes__gatilho").click()


def item_do_menu(pagina, rotulo: str) -> None:
    pagina.click(f".popover .menu-acoes__item:text-is('{rotulo}')")


# ─────────────────────────────────────────────────────────────── as provas

def prova_mestre(pagina) -> None:
    nomes = textos(pagina, ".clientes__cliente .clientes__nome")
    conferir(nomes == ["Algar", "Beegol (interno)", "Coca-Cola — CCIL", "Vivo"],
             f"os clientes em ordem, à esquerda ({nomes})")
    subs = textos(pagina, ".clientes__cliente .clientes__sub")
    conferir(subs[0] == "2 projetos · 2 reuniões" and subs[3] == "4 projetos · 1 reunião",
             f"cada um com projetos e reuniões ({subs})")
    conferir(pagina.locator(".clientes__cliente[aria-current='true']").inner_text().startswith("Algar"),
             "o primeiro cliente vem escolhido")
    conferir(pagina.is_visible(".clientes__cabeca >> text=+ Cliente"), "o '+ Cliente' está no cabeçalho")
    conferir(pagina.inner_text(".clientes__detalhe-nome") == "Algar", "à direita, o nome do escolhido")
    conferir(pagina.is_visible(".clientes__detalhe >> text=+ Projeto"), "e o '+ Projeto'")
    projetos = textos(pagina, ".clientes__projeto .clientes__nome")
    conferir(projetos == ["Agente de Crédito", "Agentes"], f"os projetos do escolhido ({projetos})")
    escolher_cliente(pagina, "Vivo")
    conferir(len(textos(pagina, ".clientes__projeto")) == 4, "escolher outro cliente mostra os projetos dele")


def prova_projeto_na_lista(pagina) -> None:
    linha = linha_do_projeto(pagina, "Agentes")
    sub = linha.locator(".clientes__sub").inner_text()
    conferir(sub.startswith("1 reunião · última em"), f"o projeto diz reuniões e a última ({sub!r})")
    conferir("Reunião com cliente" in linha.locator(".clientes__tipo").inner_text(),
             "e o tipo de ata embaixo do nome, só para ler")
    for nome in ["Agentes", "Agente de Crédito"]:
        conferir(linha_do_projeto(pagina, nome).get_by_text("Abrir o projeto ›").count() == 1,
                 f"{nome} tem o 'Abrir o projeto ›'")
    conferir(pagina.locator("text=Ver as reuniões").count() == 0,
             "o 'Ver as reuniões' saiu: a página do projeto tem a aba Reuniões")
    abrir_menu(pagina, "Agentes")
    itens = textos(pagina, ".popover .menu-acoes > *")
    conferir(itens == ["Renomear…", "Juntar com outro projeto…", "", "Apagar projeto…"],
             f"o ⋯ do projeto: renomear, juntar, filete, apagar ({itens})")
    conferir(pagina.locator(".popover .menu-acoes__filete").count() == 1
             and pagina.locator(".popover .menu-acoes__perigo").inner_text() == "Apagar projeto…",
             "o filete separa o apagar, que é o perigoso")
    pagina.keyboard.press("Escape")


def prova_menu_do_ultimo_projeto_cabe(pagina) -> None:
    # 11/12, na máquina do dono: o ⋯ do último projeto abria para baixo, e o
    # cartão (.clientes, overflow hidden) cortava tudo menos o "Renomear…". Sem
    # a altura mínima o cartão termina logo depois da última linha, como no print.
    escolher_cliente(pagina, "Vivo")
    pagina.evaluate("document.querySelector('.clientes__corpo').style.minHeight = '0'")
    ultimo = textos(pagina, ".clientes__projeto .clientes__nome")[-1]
    abrir_menu(pagina, ultimo)
    visiveis = pagina.evaluate("""() => [...document.querySelectorAll('.popover .menu-acoes__item')].map(b => {
        const r = b.getBoundingClientRect();
        const alvo = document.elementFromPoint(r.left + r.width / 2, r.top + r.height / 2);
        return [b.textContent, alvo === b || b.contains(alvo)];
    })""")
    conferir(all(v for _, v in visiveis) and len(visiveis) == 3,
             f"todos os itens do ⋯ do último projeto à vista e clicáveis ({visiveis})")
    pagina.keyboard.press("Escape")


def prova_sem_parametros_em_ajustes(pagina) -> None:
    # D1: nenhum parâmetro do projeto se edita em Ajustes. (O que sumir daqui tem
    # de estar na página do projeto: prova_parametros_na_pagina_do_projeto.)
    conferir(pagina.locator("[id^='projeto-']").count() == 0, "nenhum #projeto-* em Ajustes")
    conferir(pagina.locator(".clientes select, .clientes .etiquetas, .clientes .campo").count() == 0,
             "nem seletor, nem vocabulário, nem campo de parâmetro")
    texto = pagina.inner_text(".clientes")
    conferir("guarda o vocabulário" not in texto, "o texto do bloco não diz mais que o projeto guarda isso aqui")


def prova_parametros_na_pagina_do_projeto(pagina) -> None:
    ir_aos_parametros(pagina, "Agentes")
    conferir(pagina.locator("#projeto-painel").count() == 1, "'Abrir o projeto ›' leva à aba Parâmetros do projeto")
    conferir(pagina.evaluate("() => document.querySelector('.barra [data-aba=parametros]').getAttribute('aria-selected')") == "true",
             "com a aba Parâmetros selecionada")
    rotulos = textos(pagina, ".projeto__parametros .campo > span")
    esperados = {"Idioma", "Modelo", "Falantes", "Tipo de ata", "Briefing", "Modelo de diarização", "Painel de pendências"}
    conferir(esperados <= set(rotulos), f"todos os campos que eram de Ajustes estão lá ({rotulos})")
    termos = textos(pagina, ".projeto__parametros .etiquetas__termo")
    conferir(len(termos) == 7 and termos[0].startswith("Agentes"), f"e o vocabulário em etiquetas ({termos})")
    valores = pagina.eval_on_selector_all(
        ".projeto__parametros .clientes__campos select", "els => els.map((s) => s.selectedOptions[0].textContent)")
    conferir(valores == ["Português", "Large v3", "Separar", "Reunião com cliente", "Sem lembrete"],
             f"com os valores do projeto ({valores})")
    conferir(pagina.locator(".projeto__parametros .clientes__tipos-titulo").count() == 1,
             "e o bloco 'Tipos de reunião' também")
    ap = pagina.eval_on_selector("#projeto-idioma", "s => getComputedStyle(s).appearance")
    conferir(ap == "none", f"os seletores têm uma seta só ({ap})")


def prova_busca(pagina) -> None:
    pagina.click("#busca-clientes")
    pagina.locator("#busca-clientes").press_sequentially("coca")
    conferir(textos(pagina, ".clientes__cliente .clientes__nome") == ["Coca-Cola — CCIL"], "a busca filtra os clientes")
    conferir(pagina.evaluate("() => document.activeElement.id") == "busca-clientes", "sem tirar o cursor do campo")
    pagina.fill("#busca-clientes", "zzz")
    conferir(pagina.is_visible(".clientes__nada"), "sem resultado, diz que não achou")


def prova_gravar(pagina) -> None:
    # Era a prova do editor dentro de Ajustes; o editor mora agora na página do projeto.
    ir_aos_parametros(pagina, "Agentes")
    pagina.fill(".projeto__parametros .etiquetas__novo", "NOC")
    pagina.keyboard.press("Enter")
    ultimo = lambda: pedidos(pagina, "salvar-projeto")[-1]  # noqa: E731
    pagina.wait_for_timeout(100)
    conferir(ultimo()["prefs"]["initial_prompt"].endswith(", NOC"), "pôr etiqueta salva o vocabulário")
    conferir(pagina.evaluate("() => document.activeElement.classList.contains('etiquetas__novo')"),
             "e o cursor continua no campo de termo")
    pagina.select_option("#projeto-tipo", "")
    pagina.wait_for_timeout(100)
    conferir(ultimo()["prefs"]["tipo_de_ata"] == "", "voltar o tipo ao padrão grava vazio, e não nulo")
    pagina.select_option("#projeto-falantes", "nao")
    pagina.wait_for_timeout(100)
    conferir(ultimo()["prefs"]["diarization"] is False, "Falantes: Não separar")
    pagina.select_option("#projeto-idioma", "en")
    pagina.wait_for_timeout(100)
    p = ultimo()
    conferir(p["cliente"] == "Algar" and p["projeto"] == "Agentes" and p["prefs"]["language"] == "en",
             "Idioma vai para o projeto certo")


def prova_criar(pagina) -> None:
    pagina.click(".clientes__detalhe >> text=+ Projeto")
    pagina.fill("dialog[open] input", "Cobrança")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".clientes__projeto >> text=Cobrança", timeout=3000)
    p = pedidos(pagina, "salvar-projeto")[-1]
    conferir(p["cliente"] == "Algar" and p["projeto"] == "Cobrança", "'+ Projeto' cria no cliente escolhido, e o põe na lista")
    pagina.click(".clientes__cabeca >> text=+ Cliente")
    pagina.fill("dialog[open] input", "TIM")
    pagina.keyboard.press("Enter")
    pagina.wait_for_timeout(100)
    pagina.fill("dialog[open] input", "Geral")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".clientes__cliente[aria-current='true'] >> text=TIM", timeout=3000)
    p = pedidos(pagina, "salvar-projeto")[-1]
    conferir(p["cliente"] == "TIM" and p["projeto"] == "Geral", "'+ Cliente' cria com o primeiro projeto, e o escolhe")


def prova_renomear_e_apagar(pagina) -> None:
    escolher_cliente(pagina, "Vivo")
    abrir_menu(pagina, "URA")
    item_do_menu(pagina, "Renomear…")
    pagina.fill("dialog[open] input", "URA nova")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".clientes__projeto >> text=URA nova", timeout=3000)
    r = pedidos(pagina, "renomear-projeto")
    conferir(len(r) == 1 and r[0]["cliente"] == "Vivo" and r[0]["projeto"] == "URA" and r[0]["nome"] == "URA nova",
             f"Renomear pelo ⋯ pede renomear-projeto como sempre ({r})")
    conferir(pagina.locator(".clientes__cliente[aria-current='true']").inner_text().startswith("Vivo"),
             "renomear o projeto mantém o cliente escolhido")
    recado = pagina.inner_text(".ajustes__estado")
    conferir(recado == "2 reuniões foram junto para o nome novo.",
             f"e a tela diz quantas reuniões foram junto, com o texto do núcleo ({recado!r})")
    abrir_menu(pagina, "URA nova")
    item_do_menu(pagina, "Apagar projeto…")
    pagina.click("dialog[open] button.aa-btn-primario")
    pagina.wait_for_timeout(200)
    conferir("URA nova" not in textos(pagina, ".clientes__projeto .clientes__nome"), "apagar o projeto o tira da lista")
    conferir(len(pedidos(pagina, "apagar-projeto")) == 1, "e pede apagar-projeto")
    pagina.click(".clientes__mais-cliente")
    conferir(pagina.is_visible(".popover >> text=Renomear cliente") and pagina.is_visible(".popover >> text=Apagar cliente"),
             "o ⋯ do cliente guarda renomear e apagar o cliente")


def prova_renomear_cliente_sem_reuniao(pagina) -> None:
    # O núcleo só manda texto quando alguma reunião foi junto: sem ele, a tela
    # não inventa um recado.
    pagina.click(".clientes__mais-cliente")
    pagina.click(".popover >> text=Renomear cliente")
    pagina.fill("dialog[open] input", "Algar Telecom")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".clientes__cliente[aria-current='true'] >> text=Algar Telecom", timeout=3000)
    r = pedidos(pagina, "renomear-cliente")
    conferir(len(r) == 1 and r[0]["cliente"] == "Algar" and r[0]["nome"] == "Algar Telecom",
             f"Renomear cliente pede renomear-cliente, e a escolha vai para o nome novo ({r})")
    conferir(pagina.inner_text(".ajustes__estado") == "", "sem reunião que tenha ido junto, nenhum recado")


def prova_limpar(pagina) -> None:
    # I-1: limpar manda "" (o núcleo tira a chave), e nunca nulo, que o
    # WhenWritingNull descarta e deixava o valor antigo no disco.
    ir_aos_parametros(pagina, "Agentes")
    for _ in range(7):
        pagina.click(".projeto__parametros .etiquetas__novo")
        pagina.keyboard.press("Backspace")
    pagina.wait_for_timeout(100)
    pagina.select_option("#projeto-idioma", "")
    pagina.select_option("#projeto-modelo", "")
    pagina.wait_for_timeout(150)
    p = pedidos(pagina, "salvar-projeto")[-1]["prefs"]
    conferir(p["initial_prompt"] == "" and p["language"] == "" and p["model_size"] == "",
             f"limpar vocabulário, idioma e modelo manda vazio ({p})")
    conferir(all(v is not None for v in p.values()), "e nenhum nulo")


def prova_renomear_para_nome_existente(pagina) -> None:
    abrir_menu(pagina, "Agentes")
    item_do_menu(pagina, "Renomear…")
    dica = pagina.inner_text("dialog[open]")
    conferir("reuniões já feitas vão junto para o nome novo" in dica and "nome antigo" not in dica,
             f"o pedido de nome avisa que as reuniões vão junto (UI-10) ({dica!r})")
    pagina.fill("dialog[open] input", "Agente de Crédito")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector("dialog[open] >> text=já existe", timeout=3000)
    conferir(True, "renomear para um projeto que existe diz que já existe")
    pagina.click("dialog[open] button")
    pagina.wait_for_timeout(100)
    conferir(pedidos(pagina, "renomear-projeto") == [], "e não pede a renomeação")
    conferir("Agentes" in textos(pagina, ".clientes__projeto .clientes__nome"), "e o projeto segue na lista")
    pagina.click(".clientes__mais-cliente")
    pagina.click(".popover >> text=Renomear cliente")
    pagina.fill("dialog[open] input", "Vivo")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector("dialog[open] >> text=já existe", timeout=3000)
    pagina.click("dialog[open] button")
    conferir(pagina.locator(".clientes__cliente[aria-current='true']").inner_text().startswith("Algar"),
             "renomear o cliente para um que existe avisa e fica no mesmo")


def prova_cliente_existente(pagina) -> None:
    pagina.click(".clientes__cabeca >> text=+ Cliente")
    pagina.fill("dialog[open] input", "vivo")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector("dialog[open] >> text=já existe", timeout=3000)
    conferir(True, "'+ Cliente' com nome que existe (sem olhar caixa) diz que já existe")
    pagina.click("dialog[open] button")
    conferir(pedidos(pagina, "salvar-projeto") == [], "e não cria nada")


def prova_acabamento(pagina) -> None:
    pe = pagina.inner_text(".abas__versao") if pagina.locator(".abas__versao").count() else ""
    conferir(pe == "PulseMeet 0.7.1", f"o pé do menu de Ajustes diz a marca e a versão ({pe!r})")


def prova_juntar_pelo_menu(pagina) -> None:
    escolher_cliente(pagina, "Vivo")
    abrir_menu(pagina, "URA")
    item_do_menu(pagina, "Juntar com outro projeto…")
    pagina.wait_for_selector("dialog[open]", timeout=3000)
    conferir("Juntar" in pagina.inner_text("dialog[open]"), "Juntar pelo ⋯ abre o mesmo diálogo de antes")
    pagina.keyboard.press("Escape")
    pagina.wait_for_timeout(100)
    conferir(pedidos(pagina, "juntar-projetos") == [], "e cancelar não junta nada")


def prova_juntar_diz_quantas_foram(pagina) -> None:
    escolher_cliente(pagina, "Vivo")
    abrir_menu(pagina, "URA")
    item_do_menu(pagina, "Juntar com outro projeto…")
    pagina.wait_for_selector("dialog[open] select", timeout=3000)
    pagina.click("dialog[open] .aa-btn-primario")            # o destino sugerido
    pagina.wait_for_selector("dialog[open] input", timeout=3000)
    pagina.click("dialog[open] .aa-btn-primario")            # o tipo sugerido
    pagina.wait_for_selector("dialog[open] >> text=As atas não mudam", timeout=3000)
    pagina.click("dialog[open] .aa-btn-primario")            # confirmar
    pagina.wait_for_function("() => !document.querySelector('.clientes__projeto .clientes__nome')"
                             "|| ![...document.querySelectorAll('.clientes__projeto .clientes__nome')].some((e) => e.textContent === 'URA')",
                             timeout=3000)
    conferir(len(pedidos(pagina, "juntar-projetos")) == 1, "juntar pede juntar-projetos")
    recado = pagina.inner_text(".ajustes__estado")
    conferir(recado == "2 reuniões mudaram de projeto.",
             f"e a tela diz quantas reuniões mudaram, como o renomear ({recado!r})")


def prova_renomear_com_arquivo_preso(pagina) -> None:
    # O núcleo deixa o cadastro no nome antigo e diz para tentar de novo; a tela
    # mostra a frase e recarrega, porque parte das reuniões já mudou de nome.
    pagina.evaluate("""() => { const c = window.__responder;
      window.__responder = (q) => q.op === 'renomear-projeto'
        ? { erro: 'Algumas reuniões não puderam ser religadas (um arquivo estava em uso). Tente renomear de novo.' }
        : c(q); }""")
    escolher_cliente(pagina, "Vivo")
    lidas = len(pedidos(pagina, "clientes"))
    abrir_menu(pagina, "URA")
    item_do_menu(pagina, "Renomear…")
    pagina.fill("dialog[open] input", "URA nova")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector("dialog[open] >> text=Tente renomear de novo", timeout=3000)
    conferir(True, "um arquivo preso aparece como a frase do núcleo, em português, dizendo o que fazer")
    pagina.click("dialog[open] button")
    pagina.wait_for_function(f"() => window.__pedidos.filter((q) => q.op === 'clientes').length > {lidas}", timeout=3000)
    conferir(True, "e fechar o aviso recarrega a tela, que relê o cadastro")
    conferir("URA" in textos(pagina, ".clientes__projeto .clientes__nome"), "com o projeto ainda no nome antigo")


def prova_lado_a_lado(pagina) -> None:
    # A 1280 a coluna de seções fica à esquerda e a lista ao lado do detalhe.
    lista = pagina.eval_on_selector(".clientes__mestre", "e => e.getBoundingClientRect().right")
    detalhe = pagina.eval_on_selector(".clientes__detalhe", "e => e.getBoundingClientRect().left")
    conferir(detalhe >= lista, f"a 1280 a lista e o detalhe ficam lado a lado ({lista:.0f} <= {detalhe:.0f})")


def prova_sem_rolagem_lateral_em_945(pagina) -> None:
    conferir(pagina.evaluate("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"),
             "a 945 a aba Clientes não rola de lado")
    # As abas do topo devolveram ~230 px: a lista e o detalhe ficam lado a lado.
    lista = pagina.eval_on_selector(".clientes__mestre", "e => e.getBoundingClientRect().right")
    detalhe = pagina.eval_on_selector(".clientes__detalhe", "e => e.getBoundingClientRect().left")
    conferir(detalhe >= lista, f"a 945 a lista e o detalhe de Clientes ficam lado a lado ({lista:.0f} <= {detalhe:.0f})")
    conferir(pagina.locator("[id^='projeto-']").count() == 0, "e a 945 também não tem parâmetro em Ajustes")
    for nome in ["Agentes", "Agente de Crédito"]:
        conferir(linha_do_projeto(pagina, nome).get_by_text("Abrir o projeto ›").is_visible(),
                 f"o 'Abrir o projeto ›' de {nome} aparece a 945")
    # Uma linha por projeto (pedido do dono, 10/12/2026): o resumo do motor vira
    # a dica do nome, e "Abrir o projeto ›" fica no topo, na altura do nome. O
    # topo medido é o do texto do nome (.clientes__nome), e não o do bloco da
    # esquerda: o bloco começa no topo da linha por construção, e a prova que o
    # media passava mesmo com o botão descolado do nome.
    pagina.wait_for_function("() => document.querySelector('.clientes__projeto-nome[title]')", timeout=3000)
    dica = linha_do_projeto(pagina, "Agentes").locator(".clientes__projeto-nome").get_attribute("title")
    conferir(dica == "large-v3 · pt · com falantes", f"o resumo do motor está na dica do nome ({dica!r})")
    leitor = pagina.evaluate("""() => {
      const b = [...document.querySelectorAll('.clientes__projeto')]
        .find((l) => l.querySelector('.clientes__nome').textContent === 'Agentes').querySelector('.clientes__abrir');
      const r = document.getElementById(b.getAttribute('aria-describedby'));
      return [r?.textContent, r?.getBoundingClientRect().height];
    }""")
    conferir(leitor[0] == "large-v3 · pt · com falantes" and leitor[1] <= 1,
             f"e o 'Abrir o projeto ›' o cita para o leitor de tela, sem ele ocupar a vista ({leitor})")
    for cliente, nomes in [("Algar", ["Agentes", "Agente de Crédito"]),
                           ("Vivo", ["Sherlock", "Portabilidade", "URA", "Ofertas"])]:
        escolher_cliente(pagina, cliente)
        for nome in nomes:
            linha = linha_do_projeto(pagina, nome)
            alto = linha.bounding_box()["height"]
            texto = linha.locator(".clientes__nome").bounding_box()["y"]
            abrir = linha.get_by_text("Abrir o projeto ›").bounding_box()["y"]
            mais = linha.locator(".menu-acoes__gatilho").bounding_box()["y"]
            conferir(alto <= 64, f"a 945 a linha de {nome} cabe em 64 px ({alto:.0f})")
            conferir(abs(abrir - texto) <= 6 and abs(mais - texto) <= 6,
                     f"e o 'Abrir o projeto ›' e o ⋯ ficam no topo, na altura do nome "
                     f"(nome {texto:.0f}, botão {abrir:.0f}, ⋯ {mais:.0f})")
    conferir(pagina.evaluate("() => document.documentElement.scrollWidth <= document.documentElement.clientWidth"),
             "e Vivo, com quatro projetos, também não rola de lado")


prova_sem_rolagem_lateral_em_945.janela = (945, 610)


def prova_estreita(pagina) -> None:
    conferir(pagina.evaluate(R.SEM_ROLAGEM_LATERAL), "a 1000 px não rola de lado")


prova_estreita.janela = (1000, 700)


# ───────────────────────────────────────────────────────── Vozes (plano 6)

def vozes(prova):
    """A prova abre em Ajustes › Vozes, e não em Clientes."""
    prova.secao = "Vozes"
    return prova


def escolher_pessoa(pagina, nome: str) -> None:
    pagina.click(f".vozes__pessoas .vozes__item[data-pessoa='{nome}']")
    pagina.wait_for_selector(f".vozes__detalhe-nome >> text='{nome}'", timeout=3000)


@vozes
def prova_vozes_mestre(pagina) -> None:
    rev = pagina.locator(".vozes__revisar")
    conferir(rev.get_attribute("aria-current") == "true", "'Para revisar' vem escolhido, em cima")
    conferir(pagina.inner_text(".vozes__revisar .vozes__contagem") == "3", "com o número de amostras a revisar")
    conferir("soaram diferente" in rev.inner_text(), "e o que ele é")
    rotulo = pagina.inner_text(".vozes__rotulo")
    conferir(rotulo.upper() == "PESSOAS · 7", f"o rótulo das pessoas com a contagem ({rotulo!r})")
    nomes = textos(pagina, ".vozes__pessoas .vozes__nome")
    conferir(nomes == ["Você (André)", "Carol Souza", "Marcos", "Heitor Lima", "Élio", "Rafael Prado", "Elio"],
             f"as pessoas, de quem tem mais voz para quem tem menos ({nomes})")
    subs = textos(pagina, ".vozes__pessoas .vozes__sub")
    conferir(subs[0] == "22 amostras · 2 aparelhos" and subs[1] == "14 amostras · 3 aparelhos",
             f"cada uma com amostras e aparelhos ({subs[:2]})")
    saude = textos(pagina, ".vozes__pessoas .vozes__saude")
    conferir(saude == ["boa", "boa", "boa", "boa", "boa", "pouca voz", "pouca voz"], f"e a saúde ({saude})")
    fora = pagina.locator(".vozes__fora")
    conferir(fora.get_attribute("open") is None, "'Fora de uso' vem dobrado")
    conferir(pagina.inner_text(".vozes__fora > summary").strip() == "Fora de uso · 48 amostras",
             f"e diz quantas ({pagina.inner_text('.vozes__fora > summary')!r})")
    depois = pagina.evaluate("""() => {
      const l = document.querySelector('.vozes__pessoas'), f = document.querySelector('.vozes__fora');
      return Boolean(l.compareDocumentPosition(f) & Node.DOCUMENT_POSITION_FOLLOWING);
    }""")
    conferir(depois, "no fim da lista")


@vozes
def prova_vozes_fila(pagina) -> None:
    conferir(pagina.inner_text(".vozes__detalhe-nome") == "Para revisar", "à direita, a fila")
    casos = textos(pagina, ".vozes__caso .vozes__marcada")
    conferir(casos == ["Marcada como Carol Souza", "Marcada como Rafael Prado", "Marcada como Marcos"],
             f"um caso por amostra em quarentena, a mais nova primeiro ({casos})")
    proc = textos(pagina, ".vozes__caso .vozes__proc")[0]
    conferir(proc == "17 set · áudio da reunião · 3,1 s · Sala Conf B", f"com a procedência ({proc!r})")
    sim = textos(pagina, ".vozes__caso .vozes__semelhanca")[0]
    conferir(sim.replace("\n", " ") == "semelhança 0,41", f"e a semelhança ({sim!r})")
    botoes = textos(pagina, ".vozes__caso:first-child .vozes__respostas > * button, .vozes__caso:first-child .vozes__respostas > button")
    conferir(botoes[0] == "É Carol" and "É outra pessoa" in botoes[1] and botoes[-1] == "Descartar",
             f"e as três respostas ({botoes})")
    conferir(pagina.locator(".vozes__caso").nth(1).locator(".tocar").is_disabled(),
             "sem trecho guardado, o play fica desligado")


@vozes
def prova_vozes_tocar(pagina) -> None:
    pagina.evaluate("() => { HTMLMediaElement.prototype.play = function () { this.dispatchEvent(new Event('play')); return Promise.resolve(); }; }")
    pagina.locator(".vozes__caso .tocar").first.click()
    src = pagina.evaluate("() => document.getElementById('audio').getAttribute('src')")
    conferir(src == "https://vozes.local/Carol/a.wav", f"o play toca o trecho no <audio> único ({src})")
    conferir(pagina.evaluate("() => document.querySelectorAll('audio').length") == 1, "e não cria outro <audio>")
    pagina.click(".aba >> text=Geral")
    parou = pagina.evaluate("() => { const a = document.getElementById('audio'); return a.paused && !a.hasAttribute('src'); }")
    conferir(parou, "sair de Vozes para o trecho que tocava")


@vozes
def prova_vozes_respostas(pagina) -> None:
    caso = lambda n: pagina.locator(".vozes__caso").nth(n)  # noqa: E731
    caso(0).locator("text=É Carol").click()
    pagina.wait_for_timeout(150)
    q = pedidos(pagina, "aprovar-voz")[-1]
    conferir(q["pessoa"] == "Carol Souza" and q["indice"] == 13 and q["criada_em"],
             f"'É Carol' aprova aquela amostra, com o carimbo dela ({q})")
    conferir(pagina.inner_text(".vozes__revisar .vozes__contagem") == "2", "e a fila diminui")

    # Descartar confirma; cancelar não faz nada.
    caso(0).locator("text=Descartar").click()
    pagina.wait_for_selector("dialog[open]", timeout=2000)
    conferir("Rafael Prado" in pagina.inner_text("dialog[open]"), "Descartar pergunta antes, dizendo de quem")
    pagina.click("dialog[open] >> text=Cancelar")
    pagina.wait_for_timeout(100)
    conferir(pedidos(pagina, "esquecer-voz") == [], "cancelar não descarta")
    caso(0).locator("text=Descartar").click()
    pagina.click("dialog[open] button.aa-btn-primario")
    pagina.wait_for_timeout(150)
    q = pedidos(pagina, "esquecer-voz")[-1]
    conferir(q["pessoa"] == "Rafael Prado" and q["indice"] == 2, f"confirmar descarta só aquela ({q})")

    # É outra pessoa: escolhe entre as que existem.
    caso(0).locator(".vozes__outra").click()
    opcoes = textos(pagina, ".popover .vozes__menu button")
    conferir("Marcos" not in opcoes and "Carol Souza" in opcoes and opcoes[-1] == "Pessoa nova…",
             f"'É outra pessoa' lista as outras e uma nova ({opcoes})")
    pagina.click(".popover >> text=Heitor Lima")
    pagina.wait_for_timeout(150)
    q = pedidos(pagina, "mover-voz")[-1]
    conferir(q["pessoa"] == "Marcos" and q["nome"] == "Heitor Lima", f"e move a amostra para ela ({q})")
    conferir(pagina.locator(".vozes__caso").count() == 0 and pagina.is_visible(".vozes__nada"),
             "fila vazia diz que não há nada para revisar")


@vozes
def prova_vozes_sugestao(pagina) -> None:
    sug = pagina.locator(".vozes__sugestao")
    conferir(sug.count() == 1, "a sugestão de juntar aparece abaixo da fila")
    conferir("“Elio” e “Élio” parecem a mesma pessoa" in sug.inner_text(), f"com os dois nomes ({sug.inner_text()!r})")
    conferir("0,93" in sug.inner_text(), "e a semelhança entre eles")
    sug.locator("text=Não são").click()
    pagina.wait_for_timeout(100)
    conferir(pagina.locator(".vozes__sugestao").count() == 0, "'Não são' a esconde")
    conferir(pedidos(pagina, "juntar-vozes") == [], "sem juntar nada")


@vozes
def prova_vozes_juntar_sugerido(pagina) -> None:
    pagina.click(".vozes__sugestao >> text=Juntar")
    pagina.wait_for_selector("dialog[open]", timeout=2000)
    pagina.click("dialog[open] button.aa-btn-primario")
    pagina.wait_for_timeout(150)
    q = pedidos(pagina, "juntar-vozes")[-1]
    conferir(q["pessoa"] == "Elio" and q["nome"] == "Élio",
             f"'Juntar' confirma e leva quem tem menos voz para quem tem mais ({q})")
    conferir(q.get("amostras") == 2, f"levando quantas amostras a tela mostrou ({q})")
    conferir("Elio" not in textos(pagina, ".vozes__pessoas .vozes__nome"), "e a lista perde o que sumiu")


@vozes
def prova_vozes_perfil(pagina) -> None:
    escolher_pessoa(pagina, "Carol Souza")
    conferir(pagina.locator(".vozes__item[data-pessoa='Carol Souza']").get_attribute("aria-current") == "true",
             "a pessoa escolhida fica marcada")
    linhas = pagina.locator(".vozes__detalhe .vozes__amostra")
    conferir(linhas.count() == 14, f"à direita, as amostras dela ({linhas.count()})")
    conferir(linhas.first.locator(".tocar").count() == 1 and linhas.first.locator(".vozes__mais-amostra").count() == 1,
             "cada uma com play e ⋯")
    linhas.first.locator(".vozes__mais-amostra").click()
    conferir(textos(pagina, ".popover .vozes__menu > button") == ["Mover para…", "Remover"], "o ⋯ da amostra: mover, remover")
    pagina.click(".popover >> text=Remover")
    pagina.wait_for_selector("dialog[open]", timeout=2000)
    pagina.click("dialog[open] button.aa-btn-primario")
    pagina.wait_for_timeout(150)
    q = pedidos(pagina, "esquecer-voz")[-1]
    conferir(q["pessoa"] == "Carol Souza" and q["indice"] == 0 and q["criada_em"], f"Remover confirma e tira aquela ({q})")
    pagina.locator(".vozes__detalhe .vozes__amostra").first.locator(".vozes__mais-amostra").click()
    pagina.click(".popover >> text=Mover para…")
    pagina.click(".popover >> text=Marcos")
    pagina.wait_for_timeout(150)
    q = pedidos(pagina, "mover-voz")[-1]
    conferir(q["pessoa"] == "Carol Souza" and q["nome"] == "Marcos", f"Mover para… leva a amostra ({q})")
    pagina.click(".vozes__mais-pessoa")
    conferir(textos(pagina, ".popover .vozes__menu > button") == ["Renomear", "Juntar com…", "Apagar perfil"],
             "o ⋯ do cabeçalho: renomear, juntar, apagar")
    pagina.click(".popover >> text=Apagar perfil")
    pagina.wait_for_selector("dialog[open]", timeout=2000)
    pagina.click("dialog[open] button.aa-btn-primario")
    pagina.wait_for_timeout(150)
    q = pedidos(pagina, "apagar-voz")[-1]
    conferir(q["pessoa"] == "Carol Souza" and q.get("amostras") == 12,
             f"Apagar perfil confirma e apaga, com a contagem que a tela mostrou ({q})")
    conferir(pagina.locator(".vozes__revisar").get_attribute("aria-current") == "true", "e volta para a fila")


@vozes
def prova_vozes_renomear(pagina) -> None:
    escolher_pessoa(pagina, "Marcos")
    pagina.click(".vozes__mais-pessoa")
    pagina.click(".popover >> text=Renomear")
    pagina.fill("dialog[open] input", "Marcos Paulo")
    pagina.keyboard.press("Enter")
    pagina.wait_for_selector(".vozes__detalhe-nome >> text='Marcos Paulo'", timeout=3000)
    q = pedidos(pagina, "juntar-vozes")[-1]
    conferir(q["pessoa"] == "Marcos" and q["nome"] == "Marcos Paulo", f"renomear é juntar num nome novo ({q})")


@vozes
def prova_vozes_abaixo(pagina) -> None:
    # D-C: o que a tela tinha e a prancha não mostra vem depois.
    escolher_pessoa(pagina, "Você (André)")
    inertes = pagina.locator(".vozes__inertes .vozes__amostra")
    conferir(inertes.count() == 20, f"as amostras fora de uso da pessoa aparecem, apagadas ({inertes.count()})")
    depois = pagina.evaluate("""() => {
      const a = document.querySelector('.vozes__amostras'), i = document.querySelector('.vozes__inertes');
      return Boolean(a.compareDocumentPosition(i) & Node.DOCUMENT_POSITION_FOLLOWING);
    }""")
    conferir(depois, "abaixo das que estão em uso")
    conferir("antes da guarda de contaminação" in inertes.first.inner_text(), "com o motivo")
    pagina.click(".vozes__fora > summary")
    pagina.click(".vozes__fora .vozes__item[data-pessoa='Dimi Randel']")
    pagina.wait_for_selector(".vozes__detalhe-nome >> text='Dimi Randel'", timeout=3000)
    conferir("modelo de voz antigo" in pagina.inner_text(".vozes__inertes"), "quem só tem voz fora de uso abre do 'Fora de uso'")
    escolher_pessoa(pagina, "Rafael Prado")
    conferir(pagina.locator(".vozes__amostra[data-quarentena='true'] >> text=Aprovar").count() == 1,
             "a amostra em revisão, dentro do perfil, ainda tem o Aprovar")
    conferir(pagina.is_visible(".vozes-obra") or pagina.locator(".painel .obra, .painel .campo__dica").count() > 0,
             "e a nota do que falta comprovar continua embaixo")
    conferir("contam as amostras em uso" in pagina.inner_text(".vozes-obra"),
             "e diz que 'boa' e 'pouca voz' são contagem, não qualidade medida")
    conferir("O ciclo completo ainda não foi visto" not in pagina.inner_text("body"),
             "a nota de obra do ciclo completo saiu da aba Vozes")


@vozes
def prova_vozes_carimbo(pagina) -> None:
    # A biblioteca mudou por baixo: a op volta com erro e a tela relê.
    pagina.evaluate("() => { const c = window.__vozes.responder; window.__vozes.responder = (q) => q.op === 'aprovar-voz' ? { erro: 'a biblioteca de vozes mudou; a tela foi atualizada' } : c(q); }")
    pagina.locator(".vozes__caso").first.locator("text=É Carol").click()
    pagina.wait_for_selector("dialog[open]", timeout=2000)
    conferir("mudou" in pagina.inner_text("dialog[open]"), "a recusa do núcleo aparece numa caixa")
    pagina.click("dialog[open] button")
    pagina.wait_for_timeout(150)
    conferir(len(pedidos(pagina, "vozes")) >= 2, "e a tela relê as vozes")


@vozes
def prova_vozes_estreita(pagina) -> None:
    conferir(pagina.evaluate(R.SEM_ROLAGEM_LATERAL), "a 1000 px não rola de lado")


prova_vozes_estreita.janela = (1000, 700)


@vozes
def prova_vozes_lado_a_lado_em_945(pagina) -> None:
    escolher_pessoa(pagina, "Carol Souza")
    lista = pagina.eval_on_selector(".vozes__mestre", "e => e.getBoundingClientRect().right")
    detalhe = pagina.eval_on_selector(".vozes__detalhe", "e => e.getBoundingClientRect().left")
    conferir(detalhe >= lista, f"a 945 a lista e o perfil de Vozes ficam lado a lado ({lista:.0f} <= {detalhe:.0f})")
    conferir(pagina.evaluate(R.SEM_ROLAGEM_LATERAL), "e a 945 Vozes não rola de lado")


prova_vozes_lado_a_lado_em_945.janela = (945, 610)

PROVAS = [prova_mestre, prova_projeto_na_lista, prova_menu_do_ultimo_projeto_cabe, prova_sem_parametros_em_ajustes,
          prova_parametros_na_pagina_do_projeto, prova_lado_a_lado, prova_juntar_pelo_menu, prova_busca, prova_gravar, prova_criar,
          prova_renomear_e_apagar, prova_renomear_cliente_sem_reuniao, prova_renomear_com_arquivo_preso,
          prova_juntar_diz_quantas_foram, prova_limpar, prova_renomear_para_nome_existente,
          prova_cliente_existente, prova_acabamento, prova_sem_rolagem_lateral_em_945, prova_estreita,
          prova_vozes_mestre, prova_vozes_fila, prova_vozes_tocar, prova_vozes_respostas,
          prova_vozes_sugestao, prova_vozes_juntar_sugerido, prova_vozes_perfil, prova_vozes_renomear,
          prova_vozes_abaixo, prova_vozes_carimbo, prova_vozes_estreita, prova_vozes_lado_a_lado_em_945]


# ───────────────────────────────────── as abas simples (plano 4b, 05/10/2026)

def secao(nome: str, antes: str | None = None):
    def marcar(prova):
        prova.secao = nome
        if antes:
            prova.antes = antes
        return prova
    return marcar


def ultimo_config(pagina) -> dict:
    salvos = pedidos(pagina, "salvar-config")
    return salvos[-1]["config"] if salvos else {}


def visivel(pagina, seletor: str) -> bool:
    return pagina.locator(seletor).first.is_visible()


@secao("Gravador")
def prova_gravador_dispositivos(pagina) -> None:
    conferir(pagina.input_value("#dispositivo-mic") == "mic-2", "o microfone escolhido vem marcado")
    conferir(pagina.input_value("#dispositivo-loopback") == "", "o áudio da reunião segue o Windows")
    conferir(not pagina.is_disabled("#dispositivo-mic"), "parado, dá para trocar")
    pagina.select_option("#dispositivo-mic", "mic-1")
    pagina.wait_for_timeout(150)
    feitos = pedidos(pagina, "escolher-dispositivo")
    conferir(feitos and feitos[-1]["faixa"] == "mic" and feitos[-1]["dispositivo"] == "mic-1",
             f"trocar manda escolher-dispositivo ({feitos[-1:]})")
    conferir(pagina.input_value("#dispositivo-mic") == "mic-1", "e a escolha fica depois do redesenho")
    conferir(pagina.locator(".ajustes__trava").count() == 0, "sem aviso de trava quando parado")


@secao("Gravador", "window.__gravador = { gravando: true }")
def prova_gravador_travado_gravando(pagina) -> None:
    conferir(pagina.is_disabled("#dispositivo-mic") and pagina.is_disabled("#dispositivo-loopback"),
             "gravando, os dois seletores ficam travados")
    conferir(visivel(pagina, ".ajustes__trava"), "e a trava diz por quê")


@secao("Gravador")
def prova_gravador_durante_a_reuniao(pagina) -> None:
    corpo = pagina.inner_text(".painel")
    conferir("Prévia" not in corpo and "prévia" not in corpo, "a prévia em blocos saiu da tela")
    conferir("Nomes na legenda" not in corpo, "nomes ao vivo só aparecem com a legenda ligada")
    conferir("Deixar o modelo pronto" not in corpo, "modelo pronto só aparece com perguntar ligado")
    pagina.click("input[aria-label='Legenda ao vivo']", force=True)
    pagina.wait_for_selector("text=Nomes na legenda", timeout=3000)
    c = ultimo_config(pagina)
    conferir(c.get("legenda_ao_vivo") is True and c.get("transcricao_ao_vivo") is False,
             f"ligar a legenda desliga a chave antiga da prévia ({c})")
    conferir(visivel(pagina, ".ajuste--sub >> text=Nomes na legenda"), "e os nomes aparecem recuados")
    pagina.click("input[aria-label='Perguntar durante a reunião']", force=True)
    pagina.wait_for_selector("text=Deixar o modelo pronto entre perguntas", timeout=3000)
    conferir(True, "ligar perguntar mostra o modelo pronto")
    custos = textos(pagina, ".ajuste__custo")
    conferir("≈ ⅓ da placa" in custos and "+1,5 GB de placa" in custos, f"o custo em etiqueta ({custos})")
    agenda = pagina.inner_text(".ajustes-secao:has(#dominios-da-casa)")
    conferir("Domínios da sua organização" in agenda, "os domínios moram na Agenda")


@secao("Gravador")
def prova_dica(pagina) -> None:
    linha = pagina.locator(".ajuste", has=pagina.locator("text=Legenda ao vivo")).first
    botao = linha.locator(".dica__botao")
    balao = linha.locator(".dica__balao")
    conferir(not balao.is_visible(), "o balão nasce fechado")
    conferir(botao.get_attribute("aria-describedby") == balao.get_attribute("id"),
             "o balão descreve o botão para o leitor de tela")
    conferir(botao.get_attribute("aria-label") == "Sobre legenda ao vivo", "o ⓘ tem nome")
    botao.hover()
    conferir(balao.is_visible(), "abre com o mouse por cima")
    pagina.mouse.move(0, 0)
    pagina.wait_for_timeout(50)
    conferir(not balao.is_visible(), "fecha quando o mouse sai")
    botao.focus()
    conferir(balao.is_visible(), "abre com o foco do teclado")
    pagina.keyboard.press("Escape")
    conferir(not balao.is_visible(), "Esc fecha")
    antes = linha.locator("input[type=checkbox]").is_checked()
    botao.click()
    pagina.mouse.move(0, 0)
    conferir(botao.get_attribute("aria-expanded") == "true" and balao.is_visible(),
             "o clique fixa aberto, mesmo sem o mouse em cima")
    conferir(linha.locator("input[type=checkbox]").is_checked() == antes, "e não liga a chave")
    largura = pagina.evaluate("() => document.documentElement.scrollWidth <= innerWidth")
    conferir(largura, "o balão aberto não cria rolagem lateral")


@secao("Transcrição")
def prova_transcricao_enxuta(pagina) -> None:
    fora = pagina.locator(".painel > .ajustes-secao:not(.ajustes-avancado) .ajuste").count()
    conferir(fora == 4, f"quatro ajustes à vista ({fora})")
    conferir(pagina.locator(".ajustes-avancado").get_attribute("open") is None,
             "o Avançado nasce fechado")
    conferir(not visivel(pagina, "text=Transcrever sem placa"), "e esconde transcrever sem placa")
    corpo = pagina.inner_text(".painel")
    for saiu in ["Legenda", "Perguntar", "Modelo que separa", "Domínios", "Ver a transcrição"]:
        conferir(saiu not in corpo, f"'{saiu}' saiu de Transcrição")
    pagina.click(".ajustes-avancado > summary")
    conferir(visivel(pagina, "text=Transcrever sem placa"), "abrir o Avançado mostra os dois")
    conferir(visivel(pagina, ".ajuste__linha--perigo"), "refazer avisa o que se perde")


@secao("Transcrição", "window.__config = { usar_hotwords: true }")
def prova_avancado_ligado_aparece(pagina) -> None:
    conferir(pagina.locator(".ajustes-avancado").get_attribute("open") is not None,
             "com um ajuste avançado ligado, o Avançado já abre")


@secao("Modelos")
def prova_modelos_falantes(pagina) -> None:
    opcoes = textos(pagina, "#diarizacao-padrao option")
    conferir(opcoes == ["Pyannote Community-1", "Nemotron 3"], f"Separar falantes oferece os dois ({opcoes})")
    conferir("não há o que" not in pagina.inner_text(".painel"), "sem o bloco que dizia não haver escolha")
    pagina.select_option("#diarizacao-padrao", "nemotron-3")
    pagina.wait_for_timeout(100)
    conferir(ultimo_config(pagina).get("diarizacao_padrao") == "nemotron-3", "escolher grava no app.json")
    ordem = pagina.eval_on_selector_all(".painel > .bloco > .bloco__titulo",
                                        "els => els.map((e) => e.firstChild.textContent)")
    conferir(ordem[:3] == ["Transcrição", "Separar falantes", "Ata"], f"a ordem dos blocos ({ordem})")


@secao("Geral")
def prova_geral_nome_do_dono(pagina) -> None:
    conferir(pagina.inner_text(".voce__quem--dono") == "You", "sem nome, a prévia mostra You")
    pagina.fill("#nome-do-dono", "André")
    conferir(pagina.inner_text(".voce__quem--dono") == "André", "a prévia acompanha o que se digita")
    pagina.press("#nome-do-dono", "Tab")
    pagina.wait_for_timeout(100)
    conferir(ultimo_config(pagina).get("nome_do_dono") == "André", "sair do campo grava o nome")
    sobre = pagina.inner_text(".painel > .bloco:has-text('Sobre')")
    conferir("Avisar de versão nova" in sobre, "o aviso de versão mora no Sobre")
    primeiro = pagina.evaluate("() => document.querySelector('.painel').firstElementChild.className")
    conferir("ajustes__estado" in primeiro, f"o 'salvo' fica no topo do painel ({primeiro})")


@secao("Geral", R.VERSAO_NOVA)
def prova_geral_versao_nova(pagina) -> None:
    # Prancha 4A: a versão nova saiu da lista de Reuniões e virou um ponto no
    # Ajustes do trilho (provar_reunioes.py, prova_versao_nova_vira_ponto); o
    # aviso inteiro é este, e vê-lo apaga o ponto.
    sobre = pagina.inner_text(".painel > .bloco:has-text('Sobre')")
    conferir("Saiu a versão 0.16.0" in sobre, f"Ajustes › Geral mostra a versão nova ({sobre[-160:]!r})")
    conferir(pagina.get_attribute("#ir-config", "data-novidade") != "true", "e abrir Ajustes › Geral apaga o ponto")
    conferir(pagina.get_attribute("#ir-config", "aria-label") is None, "e o rótulo volta a ser só 'Ajustes'")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector(".reuniao-linha", timeout=5000)
    conferir(pagina.get_attribute("#ir-config", "data-novidade") != "true",
             "voltando à lista, que confere de novo, o ponto segue apagado: a 0.16.0 foi vista")
    # O que se dispensa é a versão, e não o ponto: a próxima acende de novo.
    pagina.evaluate("() => { window.__atualizacao = { versao_instalada: '0.15.2', "
                    "nova: { versao: '0.17.0', notas: '', publicada: '2026-12-20', onde: null } }; }")
    pagina.click("#ir-reunioes")
    pagina.wait_for_selector("#ir-config[data-novidade='true']", timeout=3000)
    conferir(True, "saiu a 0.17.0: a próxima visita à lista acende o ponto de novo")


@secao("Gravador")
def prova_ajustes_estreita(pagina) -> None:
    for aba in ["Geral", "Gravador", "Modelos", "Transcrição"]:
        pagina.click(f".aba >> text={aba}")
        pagina.wait_for_timeout(100)
        conferir(pagina.evaluate("() => document.documentElement.scrollWidth <= innerWidth"),
                 f"{aba} a 1000 px não rola de lado")
prova_ajustes_estreita.janela = (1000, 700)

@secao("Geral")
def prova_secoes_no_topo_em_945(pagina) -> None:
    caixas = pagina.evaluate("""() => [...document.querySelectorAll('.abas .aba')].map(a => {
      const r = a.getBoundingClientRect(); return [a.textContent, r.top, r.left]; })""")
    nomes = [c[0] for c in caixas]
    conferir(nomes == ["Geral", "Gravador", "Modelos", "Transcrição", "Atas", "Clientes", "Vozes"], f"as sete seções ({nomes})")
    conferir(max(c[1] for c in caixas) - min(c[1] for c in caixas) <= 4, "a 945 estão todas no mesmo top: uma fileira")
    barra = pagina.eval_on_selector(".abas", "e => e.getBoundingClientRect().bottom")
    painel = pagina.evaluate("() => document.querySelector('.ajustes > :not(.abas)').getBoundingClientRect().top")
    conferir(painel >= barra - 1, f"e o conteúdo começa abaixo delas ({barra:.0f} <= {painel:.0f})")
    trilho = pagina.evaluate("() => { const t = document.querySelector('nav, .trilho'); return t ? t.getBoundingClientRect().right : 0; }")
    esq = pagina.evaluate("() => document.querySelector('.painel').getBoundingClientRect().left")
    conferir(esq - trilho < 140, f"o conteúdo começa a menos de 140 px do trilho ({esq - trilho:.0f})")
    conferir(pagina.locator(".abas").count() == 1, "uma navegação só no DOM")
    pe = pagina.locator(".abas__versao")
    conferir(pe.is_visible() and pe.inner_text().startswith("PulseMeet"), f"a versão aparece ({pe.inner_text()!r})")
    pagina.focus(".aba[aria-selected='true']")
    pagina.keyboard.press("ArrowRight")
    pagina.wait_for_timeout(100)
    conferir(pagina.inner_text(".aba[aria-selected='true']") == "Gravador", "→ vai para a seção seguinte")
    pagina.keyboard.press("ArrowLeft")
    pagina.wait_for_timeout(100)
    conferir(pagina.inner_text(".aba[aria-selected='true']") == "Geral", "← volta")
    conferir(pagina.evaluate("() => document.documentElement.scrollWidth <= innerWidth"), "sem rolagem lateral")
    # Teclado do tablist: tabindex móvel, Home/End, e a orientação que o CSS usa.
    tabindex = pagina.eval_on_selector_all(".abas .aba", "els => els.map(e => e.tabIndex)")
    conferir(tabindex.count(0) == 1 and tabindex.count(-1) == 6 and tabindex[0] == 0,
             f"só a aba ativa tem tabindex 0 ({tabindex})")
    conferir(pagina.get_attribute(".abas", "aria-orientation") == "horizontal", "a 945 o tablist é horizontal")
    pagina.focus(".aba[aria-selected='true']")
    pagina.keyboard.press("End")
    pagina.wait_for_timeout(100)
    conferir(pagina.inner_text(".aba[aria-selected='true']") == "Vozes", "End vai à última seção")
    conferir(pagina.evaluate("() => document.activeElement.textContent") == "Vozes", "e leva o foco com ela")
    tabindex = pagina.eval_on_selector_all(".abas .aba", "els => els.map(e => e.tabIndex)")
    conferir(tabindex.count(0) == 1 and tabindex[-1] == 0, f"o tabindex 0 foi junto ({tabindex})")
    pagina.keyboard.press("Home")
    pagina.wait_for_timeout(100)
    conferir(pagina.inner_text(".aba[aria-selected='true']") == "Geral", "Home volta à primeira")
    topo = pagina.eval_on_selector(".abas .aba", "e => e.getBoundingClientRect().top")
    print(f"         (top da fileira de abas a 945: {topo:.0f} px)")
    conferir(topo <= 82, f"a fileira sobe: sem a faixa de respiro de página de trabalho ({topo:.0f} px)")
prova_secoes_no_topo_em_945.janela = (945, 610)


@secao("Geral")
def prova_secoes_no_topo_em_1280(pagina) -> None:
    # Até 10/12 a 1280 as seções voltavam a uma coluna; o dono esperava as abas
    # em cima também na janela larga.
    tops = pagina.evaluate("() => [...document.querySelectorAll('.abas .aba')].map(a => a.getBoundingClientRect().top)")
    conferir(max(tops) - min(tops) <= 1, "a 1280 as seções também ficam numa fileira no topo")
    conferir(pagina.get_attribute(".abas", "aria-orientation") == "horizontal", "a 1280 o tablist é horizontal")
    barra = pagina.eval_on_selector(".abas", "e => e.getBoundingClientRect().bottom")
    painel = pagina.evaluate("() => document.querySelector('.ajustes > :not(.abas)').getBoundingClientRect().top")
    conferir(painel >= barra, "o painel começa abaixo da fileira")
prova_secoes_no_topo_em_1280.janela = (1280, 800)


PROVAS += [prova_secoes_no_topo_em_945, prova_secoes_no_topo_em_1280, prova_gravador_dispositivos, prova_gravador_travado_gravando,
           prova_gravador_durante_a_reuniao, prova_dica, prova_transcricao_enxuta,
           prova_avancado_ligado_aparece, prova_modelos_falantes, prova_geral_nome_do_dono,
           prova_geral_versao_nova, prova_ajustes_estreita]


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--fotos", type=Path, help="pasta onde deixar as fotos da seção")
    ap.add_argument("--so", help="só estas provas, separadas por vírgula")
    args = ap.parse_args()
    provas = PROVAS
    if args.so:
        pedidas = set(args.so.split(","))
        provas = [p for p in PROVAS if p.__name__ in pedidas]
        if len(provas) != len(pedidas):
            print(f"prova desconhecida: {sorted(pedidas - {p.__name__ for p in PROVAS})}", file=sys.stderr)
            return 2

    from playwright.sync_api import sync_playwright

    socketserver.TCPServer.allow_reuse_address = True
    with socketserver.TCPServer(("127.0.0.1", 0), R.Servidor) as srv:
        porta = srv.server_address[1]
        threading.Thread(target=srv.serve_forever, daemon=True).start()
        with sync_playwright() as pw:
            navegador = pw.chromium.launch(executable_path=os.environ.get("PROVA_CHROMIUM") or None)
            for prova in provas:
                print(f"── {prova.__name__}")
                largura, altura = getattr(prova, "janela", (1280, 800))
                try:
                    pagina, erros = abrir(navegador, porta, largura, altura,
                                          secao=getattr(prova, "secao", "Clientes"),
                                          antes=getattr(prova, "antes", None))
                except Exception as e:  # noqa: BLE001
                    conferir(False, f"{prova.__name__} não abriu: {str(e).splitlines()[0]}")
                    continue
                try:
                    prova(pagina)
                except Exception as e:  # noqa: BLE001
                    conferir(False, f"{prova.__name__} estourou: {str(e).splitlines()[0]}")
                conferir(not erros, f"sem erro de JavaScript {erros[:2] if erros else ''}")
                pagina.close()

            if args.fotos:
                args.fotos.mkdir(parents=True, exist_ok=True)
                for tema in ["escuro", "claro"]:
                    for largura, altura in [(1280, 800), (1000, 700)]:
                        pagina, _ = abrir(navegador, porta, largura, altura, tema)
                        pagina.mouse.move(0, 0)
                        pagina.evaluate("() => document.querySelector('.conteudo').scrollTo(0, 0)")
                        pagina.wait_for_timeout(300)
                        pagina.screenshot(path=str(args.fotos / f"clientes-{tema}-{largura}.png"))
                        pagina.close()
                        pagina, _ = abrir(navegador, porta, largura, altura, tema, secao="Vozes")
                        pagina.mouse.move(0, 0)
                        pagina.wait_for_timeout(300)
                        pagina.screenshot(path=str(args.fotos / f"vozes-{tema}-{largura}.png"))
                        escolher_pessoa(pagina, "Carol Souza")
                        pagina.mouse.move(0, 0)
                        pagina.wait_for_timeout(200)
                        pagina.screenshot(path=str(args.fotos / f"vozes-pessoa-{tema}-{largura}.png"))
                        pagina.close()
            navegador.close()
        srv.shutdown()

    if R.falhas:
        print(f"\n{len(R.falhas)} falha(s).", file=sys.stderr)
        return 1
    print("\ntudo certo.")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
