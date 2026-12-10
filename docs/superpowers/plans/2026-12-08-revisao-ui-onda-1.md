# Revisão da interface — onda 1: consertos rápidos e o cabeçalho da reunião (2A)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** os 14 consertos rápidos da revisão de dezembro e a reunião aberta com cabeçalho de uma linha, botão do próximo passo e menu ⋯, provados em 945×610.

**Architecture:** só a interface web (`app-net/App/web`), mais nada do núcleo: a única op que a 2A usa, `salvar-reuniao`, já serve para reunião transcrita. Regra que dá para testar fora do navegador vai para os módulos `*-regras.js` (com `node --test`); o que só existe com DOM é provado no Chromium pelas `tools/provar_*.py`, com a ponte falsa.

**Tech Stack:** JavaScript em módulos ES sem build, CSS com os tokens do AA Design System, `node --test`, Playwright (Python) com a ponte falsa.

**Spec:** `docs/superpowers/specs/2026-12-08-revisao-ui-design.md` (§5.1 e §5.2).

**Onde:** worktree `/home/andre/projects/mt-revisao-ui`, ramo `revisao-ui`. Nada de push.

## Global Constraints

- CSP `style-src 'self'`: nenhum atributo `style=` em HTML nem `setAttribute("style", …)`. `el.style.x = …` pelo CSSOM é permitido (já é usado).
- Nada de `innerHTML` com texto que veio do disco, do modelo ou da pessoa: `textContent` e `createElement`.
- No `app.css`, só tokens do design system (`var(--espaco-*)`, `var(--cor-*)`, `var(--texto-*)`, `var(--raio-*)`): nenhuma cor ou medida crua nova, salvo `0`, `1px` de filete e porcentagens.
- O `data-tema="claro"` do `index.html` não se toca (o núcleo o procura por texto exato).
- Textos da tela em português, no tom das telas vizinhas; o rótulo exato vem do plano quando o plano o dá.
- A janela que se prova é **945×610** (a padrão num notebook a 125%). A 1280×800 continua tendo de funcionar.
- Comentários seguem o estilo do arquivo: dizem o porquê, em português.
- Commit por tarefa, mensagem em português no estilo do `git log` (`fix(web): …`, `feat(reuniao): …`), terminando com a linha `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.

**Como rodar as provas no Chromium neste WSL** (o Playwright que o `uv` baixa pede um Chromium que não está no cache, e o node dele não abre):

```bash
export PATH="$HOME/.local/bin:$PATH" PLAYWRIGHT_NODEJS_PATH=$(which node)
export PROVA_CHROMIUM=$(ls ~/.cache/ms-playwright/chromium_headless_shell-1243/*/chrome-headless-shell)
uv run --with playwright python tools/provar_reunioes.py     # e provar_ajustes.py, provar_gravador.py
node --test tools/web                                        # as regras puras
```

A Tarefa 0 faz as provas lerem o `PROVA_CHROMIUM`.

## Review Focus

- **Reunião sem cliente nem projeto**: o chip diz "Sem cliente", o ⋯ não oferece "Abrir o projeto", e escolher um vínculo pelo chip grava pelo `salvar-reuniao` e repinta o cabeçalho sem recarregar.
- **Título longo** (80+ caracteres) em 945 px: o título corta com reticências numa linha e os botões continuam visíveis à direita, sem a barra crescer.
- **Gravação importada sem data no nome**, em `desenharUltima` e no cabeçalho: nem "Última gravação" nem a meta do cabeçalho podem mostrar o nome da pasta como se fosse data.
- **A ata gerada com a reunião aberta**: o botão principal passa de "Gerar a ata" para o passo seguinte sem reabrir a reunião.
- **Apagar pelo ⋯** confirma do mesmo jeito que o botão de hoje, com o aviso das pendências do projeto, e volta para a lista.

---

### Task 0: Provas verdes na base

Hoje, antes de qualquer mudança, `provar_reunioes.py` tem 1 falha, `provar_ajustes.py` 3 e `provar_gravador.py` 4. Elas ficaram para trás quando a rastreabilidade acrescentou Projetos ao trilho, o Briefing aos parâmetros e o Capturar tela ao gravador. Duas falhas do gravador ("e o botão volta", "o botão da faixa vira Desmutar") podem ser defeito de verdade: **diagnosticar antes de mudar a asserção**.

**Files:**
- Modify: `tools/provar_reunioes.py`, `tools/provar_ajustes.py`, `tools/provar_gravador.py`, `tools/provar_painel_ao_vivo.py` (o `pw.chromium.launch()` de cada uma)

- [ ] **Step 1:** em cada `tools/provar_*.py`, trocar `pw.chromium.launch()` por `pw.chromium.launch(executable_path=os.environ.get("PROVA_CHROMIUM") or None)` (com `import os`).
- [ ] **Step 2:** rodar as três provas e listar as 8 falhas.
- [ ] **Step 3:** para cada falha, decidir se a tela mudou de propósito (aí a asserção passa a esperar o que a tela faz hoje: o trilho com `ir-projetos`, os campos `Idioma, Modelo, Falantes, Tipo de ata, Briefing`, as ações do projeto, `Marcar momento · Capturar tela · Mutar · Parar`, "Vai gravar" com a linha de vídeo) ou se é defeito. Se as duas de Mutar forem defeito no `gravador.js`, consertar o código, com commit próprio (`fix(gravador): …`) dizendo qual era o defeito.
- [ ] **Step 4:** rodar as três até `tudo certo.`
- [ ] **Step 5:** commit `test(web): as provas voltam a valer depois da rastreabilidade`.

---

### Task 1: Uma seta só, números que dizem algo, nomes de fora (consertos 1, 10, 11)

**Files:**
- Modify: `app-net/App/web/app.css` (~661, ~1699-1702, ~2706-2708), `app-net/App/web/app.js:33-41`, `app-net/App/web/reuniao-regras.js`, `app-net/App/web/reuniao.js:52-53`, `app-net/App/web/atas.js:250-258`, `app-net/App/web/reunioes.js:601,877`, `app-net/App/web/configuracoes.js:1263-1290,1406,1436`, os outros seletores de diarizador (`grep -n diarizador clientes.js preparo.js`)
- Test: `tools/web/reuniao-regras.test.mjs`

**Interfaces:**
- Produces: `duracao(segundos: number) → string` e `nomeDoDiarizador(id: string) → string`, ambas exportadas de `reuniao-regras.js`. O `app.js` reexporta `duracao` (`export { duracao } from "/reuniao-regras.js"`), então quem já importa `duracao` de `/app.js` não muda.

- [ ] **Step 1: testes**

```js
test("duracao diz minutos redondos, e horas com os minutos colados", () => {
  assert.equal(R.duracao(3120), "52 min");
  assert.equal(R.duracao(3149), "52 min");
  assert.equal(R.duracao(4380), "1h 13");
  assert.equal(R.duracao(3600), "1h 00");
  assert.equal(R.duracao(40), "40 s");
  assert.equal(R.duracao(0), "0 s");
});

test("nomeDoDiarizador troca o id pelo nome, e o desconhecido fica como veio", () => {
  assert.equal(R.nomeDoDiarizador("community-1"), "Pyannote Community-1");
  assert.equal(R.nomeDoDiarizador("nemotron-3"), "Nemotron 3");
  assert.equal(R.nomeDoDiarizador("outro-9"), "outro-9");
});
```

- [ ] **Step 2:** `node --test tools/web/reuniao-regras.test.mjs` falha (as funções não existem).
- [ ] **Step 3:** mover `duracao` do `app.js` para `reuniao-regras.js` com o formato novo (< 60 s → `"N s"`; < 1 h → minutos arredondados `"N min"`; senão `"Hh MM"`), e criar `nomeDoDiarizador`.
- [ ] **Step 4:** a régua roda verde.
- [ ] **Step 5: o resto do conserto**
  - `app.css`: apagar `select.aa-entrada { appearance: auto; }` e as duas anulações locais (`.ajustes select.aa-entrada`, `.clientes select.aa-entrada`), com os comentários delas;
  - aba Transcrição sem número (`reuniao.js`, `rotulos.transcricao` com `null`);
  - a cabeça da ata sem "N linhas" (`atas.js` `contar`): fica só a contagem de pendências, e nada sem pendência;
  - a meta das linhas de Reuniões sem `"sem cliente"` (`reunioes.js` ~601 e ~877): sem vínculo, a parte some;
  - Ajustes › Atas: `"De hoje"` vira `"Clássico"` (o rótulo da opção `classico` e a explicação que começa com "De hoje:");
  - todo `<option>` de diarizador mostra `nomeDoDiarizador(id)` e guarda o id em `value` (Ajustes › Modelos, Clientes, preparo; o "(não instalado)" continua).
- [ ] **Step 6:** `node --test tools/web` e as três provas verdes (ajustar a asserção que esperava "52min 00s" ou "De hoje", se houver).
- [ ] **Step 7:** commit `fix(web): uma seta por seletor, durações curtas e nomes de modelo em vez de ids`.

---

### Task 2: A lista sem botão repetido, e a Semana sem cobrir os filtros (consertos 3, 12)

**Files:**
- Modify: `app-net/App/web/reunioes-regras.js`, `app-net/App/web/reunioes.js:737-743`, `app-net/App/web/app.css` (`.semana__detalhe` ~331-348 e os botões da barra da Semana)
- Test: `tools/web/reunioes-regras.test.mjs`, `tools/provar_reunioes.py`

**Interfaces:**
- Produces: `abrirRepete(acao: string) → boolean` em `reunioes-regras.js`: verdadeiro quando o botão principal já faz o que o "Abrir" faria, ou seja, `acao` ∈ {`transcrever`, `acompanhar-transcricao`}.

- [ ] **Step 1: teste**

```js
test("abrirRepete: o Abrir some quando o principal já abre a gravação", () => {
  assert.equal(R.abrirRepete("transcrever"), true);
  assert.equal(R.abrirRepete("acompanhar-transcricao"), true);
  assert.equal(R.abrirRepete("gerar-ata"), false);
  assert.equal(R.abrirRepete("conferir-ata"), false);
});
```

- [ ] **Step 2:** a régua falha.
- [ ] **Step 3:** criar `abrirRepete`; em `desenharPainel`, não acrescentar o "Abrir" quando `abrirRepete(passo.acao)`.
- [ ] **Step 4:** Semana: o painel flutuante (`.semana__detalhe`) começa abaixo da barra de filtros, sem cobri-la; os botões ‹ › Hoje e Lista/Semana ficam da mesma altura (o tamanho dos de 28 px, `aa-btn--pequeno` ou equivalente).
- [ ] **Step 5: provas** em `provar_reunioes.py`:
  - `prova_painel_sem_abrir_repetido`: escolher a "Semanal — Beegol · Uberlândia" (não transcrita) → o painel tem um botão só, "Transcrever"; escolher a "Comunicação Beegol + App" → tem o principal e o "Abrir";
  - `prova_semana_nao_cobre_os_filtros`, com `.janela = (945, 610)`: abrir a Semana, escolher um cartão; o `getBoundingClientRect().top` do painel é ≥ o `bottom` da barra de filtros; e os botões ‹, ›, Hoje, Lista e Semana têm a mesma `offsetHeight`.
- [ ] **Step 6:** régua e prova verdes.
- [ ] **Step 7:** commit `fix(reunioes): um botão quando o próximo passo é transcrever, e a semana sem cobrir os filtros`.

---

### Task 3: "Última gravação" é a mais recente com data (conserto 4)

**Files:**
- Modify: `app-net/App/web/reunioes-regras.js`, `app-net/App/web/gravador.js:812-833`
- Test: `tools/web/reunioes-regras.test.mjs`

**Interfaces:**
- Consumes: `diaDe(nome)` que já existe em `reunioes-regras.js` (nulo quando o nome da pasta não tem data).
- Produces: `ultimaGravacao(gravacoes: Gravacao[], emGravacao: string|null) → Gravacao|null`.

- [ ] **Step 1: teste**

```js
test("ultimaGravacao pula a importada sem data e a que está gravando", () => {
  const g = (nome) => ({ nome, caminho: "C:\\R\\" + nome });
  const lista = [g("reuniao-importada"), g("2026-12-03_14-00-00"), g("2026-12-03_10-30-00")];
  assert.equal(R.ultimaGravacao(lista, null).nome, "2026-12-03_14-00-00");
  assert.equal(R.ultimaGravacao(lista, "C:\\R\\2026-12-03_14-00-00").nome, "2026-12-03_10-30-00");
  assert.equal(R.ultimaGravacao([g("so-importada")], null).nome, "so-importada");
  assert.equal(R.ultimaGravacao([], null), null);
});
```

A ordem do núcleo é o nome da pasta decrescente, então a primeira com data é a mais recente. Sem nenhuma com data, vale a primeira que não está gravando.

- [ ] **Step 2:** falha. **Step 3:** criar `ultimaGravacao` e usá-la em `desenharUltima`. Na linha de fatos, sem data no nome, a parte "dia, hora" some, em vez de sair `", "`.
- [ ] **Step 4:** régua verde; `provar_gravador.py` verde.
- [ ] **Step 5:** commit `fix(gravador): a última gravação é a mais recente com data`.

---

### Task 4: Dentro da reunião, cada coisa no seu lugar (consertos 6, 7, 8, 9)

**Files:**
- Modify: `app-net/App/web/reuniao.js` (`mostrar`), `app-net/App/web/app.css`, `app-net/App/web/atas.js` (`montarAta`, `carregarAta`), `app-net/App/web/notas.js` (~313-341), `app-net/App/web/vozes.js:152-159`
- Test: `tools/provar_reunioes.py`, `tools/provar_ajustes.py`

- [ ] **Step 1: a dica do tocador.** `mostrar(id)` grava `raiz.dataset.aba = id`. No CSS, `.reuniao-aberta:not([data-aba="transcricao"]) .tocador__dica { display: none; }`.
- [ ] **Step 2: o tipo de ata.** O `ata.json` não guarda com que tipo a ata foi escrita, então o seletor não pode dizer o tipo dela. Quando a aba carrega uma ata (o mesmo ponto em que o botão vira "Refazer ata"), o rótulo do campo passa de "Tipo de ata" para **"Para a próxima geração"**. Sem ata, continua "Tipo de ata", com o padrão do projeto.
- [ ] **Step 3: os momentos das notas.** Na aba Notas, `.notas` vira uma grade de duas colunas (`minmax(0, 1fr)` e a lista de momentos com ~16rem, por token) quando há momentos e a largura deixa. Abaixo de 720 px a lista volta para baixo. O campo da aba Notas passa de 18 para 12 linhas (`reuniao.js`, `linhas: 12`).
- [ ] **Step 4: Vozes.** Trocar o parágrafo `.vozes-obra` por: `"“Boa” e “pouca voz” contam as amostras em uso: quatro ou mais é “boa”. Não é uma qualidade medida."`.
- [ ] **Step 5: provas**
  - `prova_dica_do_tocador_so_na_transcricao`: a reunião aberta mostra a `.tocador__dica`; ao trocar para a Ata e para as Notas, ela não está visível (`is_visible` falso); de volta à Transcrição, aparece;
  - `prova_momentos_a_vista`, `.janela = (945, 610)`: a ponte falsa devolve notas com duas linhas de momento (`[00:12:40] …`); na aba Notas, o primeiro botão de momento tem `top < 610`;
  - em `prova_ata_usa_o_tipo_do_projeto` (ou ao lado dela): com ata, o rótulo do campo é "Para a próxima geração"; sem ata, "Tipo de ata";
  - em `provar_ajustes.py`, a aba Vozes não contém o texto "O ciclo completo ainda não foi visto".
- [ ] **Step 6:** as provas ficam verdes. **Step 7:** commit `fix(reuniao): a dica só na transcrição, os momentos à vista e o tipo de ata dito como é`.

---

### Task 5: Um jeito só de voltar, na barra (conserto 13)

**Files:**
- Modify: `app-net/App/web/app.js` (`cabecalho`, o `voltar`, `abrirProjeto`), `app-net/App/web/projetos.js:604`
- Test: `tools/provar_reunioes.py`

**Interfaces:**
- Produces: `cabecalho(titulo, sub, voltar)`, em que `voltar` é `false`/omitido (sem botão), `true` (`"← Reuniões"` → `telaDeLista`, como hoje) ou `{ rotulo: string, ir: () => void }`. O ouvinte fixo `voltar.addEventListener("click", telaDeLista)` vira um que chama o `ir` corrente.
- Produces: `telaDoProjeto` passa a chamar `cabecalho(…, { rotulo: "← Projetos", ir: voltarAosProjetos })` e não desenha mais o `.projeto__volta` no conteúdo (o filete solto acima dele sai junto).

- [ ] **Step 1: prova** `prova_projeto_volta_pela_barra`: abrir `#projeto=Algar/Agentes`; `#voltar` está visível com o texto "← Projetos"; não existe `.projeto__volta`; clicar em `#voltar` leva à lista de Projetos (`#titulo` = "Projetos"); abrir uma reunião e clicar em `#voltar` leva a Reuniões.
- [ ] **Step 2:** a prova falha. **Step 3:** implementar. **Step 4:** verde.
- [ ] **Step 5:** commit `fix(projetos): o voltar mora na barra, como o da reunião`.

---

### Task 6: O ⋯ da reunião e o chip do vínculo (2A; consertos 2 e 14)

**Files:**
- Create: `app-net/App/web/vinculo.js`, `app-net/App/web/menu.js`
- Modify: `app-net/App/web/gravador.js:397-433`, `app-net/App/web/app.js` (`botaoApagarGravacao`, `cabecalho`), `app-net/App/web/reuniao.js`, `app-net/App/web/revisao.js:73,159-161,585-603,652-653`, `app-net/App/web/preparo.js:256`, `app-net/App/web/app.css`
- Test: `tools/provar_reunioes.py`, `tools/provar_gravador.py`

**Interfaces:**
- Produces, `vinculo.js`: `editorDeVinculo({ id: string, classe: string, atual: () => ({cliente, projeto}|null), clientes: () => Record<string,string[]>, aoSalvar: (v) => void }) → { raiz: HTMLElement, texto: HTMLElement }`. É o editor que hoje está dentro de `gravador.js` (popover com Cliente, Projeto e "Usar"), movido sem mudar o comportamento; o gravador passa a importá-lo para os dois lugares dele. Exporta também `rotuloDoVinculo(v) → string` ("Cliente › Projeto", ou "Sem cliente").
- Produces, `menu.js`: `menuDeAcoes(rotulo: string, itens: Array<{ rotulo: string, acao: () => void, perigo?: boolean } | "-">) → HTMLElement`, um botão "⋯" (`aria-label` = `rotulo`) num `popover` com os itens em coluna; `"-"` é um filete; `perigo` pinta como o `.clientes__perigo`. Clicar num item fecha o menu e chama `acao`.
- Produces, `app.js`: `apagarGravacao(g) → Promise<void>` (a confirmação, a op e a volta à lista que hoje moram no clique do `botaoApagarGravacao`). O `botaoApagarGravacao` some.
- Produces, `app.js`: `cabecalho(titulo, sub, voltar)` aceita `sub` como texto ou como lista de partes (texto ou nó), juntadas por `" · "` com `replaceChildren`.

- [ ] **Step 1: provas** (`provar_reunioes.py`; a `prova_reuniao_cabecalho` de hoje é reescrita):
  - `prova_reuniao_cabecalho`: na barra há `Falantes`, o botão principal e o ⋯ (`[aria-label="Mais ações da reunião"]`); abrir o ⋯ mostra, nesta ordem, "Exportar a transcrição…", "Abrir o projeto", "Mudar cliente e projeto…", um filete e "Apagar gravação…"; "Exportar a transcrição…" abre `#gaveta-exportar`;
  - `prova_exportar_sem_cliente_e_projeto`: a gaveta de exportar não tem `#exp-cliente` nem `#exp-projeto`, e o pedido `exportar` que a ponte falsa registra leva `cliente`/`projeto` iguais ao vínculo da reunião;
  - `prova_chip_do_vinculo`: na "Comunicação Beegol + App", o `#subtitulo` contém um botão com "Algar › Agentes"; abrir, trocar o projeto para "Agentes 2" e clicar em "Usar" registra `salvar-reuniao` com `{cliente: "Algar", projeto: "Agentes 2"}`, e o chip passa a dizer "Algar › Agentes 2" sem recarregar; numa reunião sem vínculo o chip diz "Sem cliente" e o ⋯ não tem "Abrir o projeto";
  - `prova_apagar_pelo_menu`: "Apagar gravação…" abre a confirmação com o título `Apagar "…"`; confirmar registra `apagar-gravacao` e volta para a lista;
  - `prova_apagar_fora_da_busca`: a aba Transcrição não tem botão "Apagar gravação" nas ferramentas; o preparo (reunião não transcrita) não tem "Apagar gravação" ao lado de Transcrever, e tem o ⋯ na barra com ele.
- [ ] **Step 2:** as provas falham.
- [ ] **Step 3:** mover o editor de vínculo para `vinculo.js` e o gravador passar a usá-lo (`provar_gravador.py` continua verde).
- [ ] **Step 4:** criar `menu.js`; `apagarGravacao` no `app.js`.
- [ ] **Step 5:** na reunião aberta:
  - a meta do `cabecalho` passa a ser `[quando, duração, chip, convidados]` (o chip é o `editorDeVinculo` gravando por `salvar-reuniao` com `{ gravacao: g.caminho, cliente, projeto }`; ao dar certo, atualiza `g.cliente`/`g.projeto` e repinta o chip e o ⋯; ao falhar, `avisar(e.message, { titulo: "Não deu para mudar o projeto" })`);
  - a barra fica com `Falantes`, o botão principal (nesta tarefa, provisoriamente, nenhum: ele chega na Tarefa 7) e o ⋯;
  - o botão "Projeto" de hoje vira o item "Abrir o projeto" do ⋯; "Mudar cliente e projeto…" abre o mesmo popover do chip (foco no chip, e clique nele); "Transcrever de novo" entra no ⋯ só quando a reunião recebeu `aoRefazer` (a confirmação de hoje vai junto); "Apagar gravação…" chama `apagarGravacao(g)`.
- [ ] **Step 6:** `revisao.js`: sai o `aoApagar` da revisão e o "Transcrever de novo" das ferramentas (moraram no ⋯); o Exportar perde os campos Cliente e Projeto e manda `cliente: estado.gravacao.cliente ?? ""`, `projeto: estado.gravacao.projeto ?? ""`.
- [ ] **Step 7:** `preparo.js`: o "Apagar gravação" sai de perto do Transcrever e vai para um `menuDeAcoes("Mais ações da gravação", …)` posto na barra com `acoesDaBarra`.
- [ ] **Step 8:** as provas das duas suítes ficam verdes.
- [ ] **Step 9:** commit `feat(reuniao): o ⋯ da reunião e o vínculo num chip; apagar e exportar saem do caminho`.

---

### Task 7: O botão principal é o próximo passo, e os selos dizem algo (2A)

**Files:**
- Modify: `app-net/App/web/reuniao-regras.js`, `app-net/App/web/reuniao.js`, `app-net/App/web/atas.js` (`montarAta`: nova opção `aoCarregar`), `app-net/App/web/conferencia.js:118` (o botão "Abrir no e-mail" ganha `dataset.acao = "abrir-no-email"`), `app-net/App/web/notas.js` (`blocoDeNotas`: nova opção `aoMudarTexto`)
- Test: `tools/web/reuniao-regras.test.mjs`, `tools/provar_reunioes.py`

**Interfaces:**
- Consumes: `emCurso(caminho)` de `transcricoes.js`; `pedeAtencao(item)` de `conferencia-regras.js`; `momentosDasNotas(texto)` de `reuniao-regras.js`; `copiarAta(markdown)` de `atas.js`.
- Produces: `passoDaReuniao(g, rodando) → { acao, rotulo }`, em `reuniao-regras.js`, nesta ordem:

| condição | acao | rotulo |
|---|---|---|
| `rodando?.tarefa === "ata"` | `acompanhar-ata` | Acompanhar a ata |
| `!g.tem_ata` | `gerar-ata` | Gerar a ata |
| `g.ata_velha` | `refazer-ata` | Refazer a ata |
| `g.ata_estado === "rascunho"` | `conferir-ata` | Conferir a ata |
| `g.ata_estado === "conferida"` | `abrir-no-email` | Abrir no e-mail |
| senão | `copiar-ata` | Copiar a ata |

- Produces: `seloDaAta(g, quantosPedemAtencao: number|null) → string|null` e `seloDasNotas(texto: string|null) → string|null`, em `reuniao-regras.js`.
- Produces: `montarAta(painel, g, { aoContar, aoMudarEstado, aoCarregar })`: `aoCarregar(r)` é chamada depois de cada leitura da ata, com a resposta da op `ata` (ou nulo).

- [ ] **Step 1: testes**

```js
test("passoDaReuniao segue a ata até o e-mail", () => {
  const g = (x) => ({ transcrita: true, tem_ata: false, ata_velha: false, ata_estado: null, ...x });
  assert.equal(R.passoDaReuniao(g({}), null).acao, "gerar-ata");
  assert.equal(R.passoDaReuniao(g({}), { tarefa: "ata" }).acao, "acompanhar-ata");
  assert.equal(R.passoDaReuniao(g({ tem_ata: true, ata_velha: true }), null).acao, "refazer-ata");
  assert.equal(R.passoDaReuniao(g({ tem_ata: true, ata_estado: "rascunho" }), null).rotulo, "Conferir a ata");
  assert.equal(R.passoDaReuniao(g({ tem_ata: true, ata_estado: "conferida" }), null).rotulo, "Abrir no e-mail");
  assert.equal(R.passoDaReuniao(g({ tem_ata: true }), null).rotulo, "Copiar a ata");
});

test("seloDaAta: rascunho diz quantos pedem atenção; sem ata, nada", () => {
  assert.equal(R.seloDaAta({ tem_ata: false }, null), null);
  assert.equal(R.seloDaAta({ tem_ata: true, ata_estado: "rascunho" }, 3), "rascunho · 3 pedem atenção");
  assert.equal(R.seloDaAta({ tem_ata: true, ata_estado: "rascunho" }, 1), "rascunho · 1 pede atenção");
  assert.equal(R.seloDaAta({ tem_ata: true, ata_estado: "rascunho" }, 0), "rascunho");
  assert.equal(R.seloDaAta({ tem_ata: true, ata_estado: "rascunho" }, null), "rascunho");
  assert.equal(R.seloDaAta({ tem_ata: true, ata_estado: "conferida" }, null), "conferida");
  assert.equal(R.seloDaAta({ tem_ata: true, ata_estado: null, pendencias: 2 }, null), "2 pendências");
  assert.equal(R.seloDaAta({ tem_ata: true, ata_estado: null, pendencias: 0 }, null), null);
});

test("seloDasNotas conta os momentos", () => {
  assert.equal(R.seloDasNotas(null), null);
  assert.equal(R.seloDasNotas("sem tempo nenhum"), null);
  assert.equal(R.seloDasNotas("[00:12:40] um\n[00:21:15] dois"), "2 momentos");
  assert.equal(R.seloDasNotas("[00:12:40] um"), "1 momento");
});
```

(Se o formato de momento que `momentosDasNotas` reconhece for outro, os textos do teste usam o formato dele, e a contagem esperada fica a mesma.)

- [ ] **Step 2:** a régua falha. **Step 3:** criar as três funções. **Step 4:** verde.
- [ ] **Step 5:** em `reuniao.js`, o botão principal (`aa-btn-primario`, `dataset.acao` = a ação) entra na barra entre Falantes e o ⋯, e se repinta quando `g` muda. As ações:
  - `acompanhar-ata`, `refazer-ata`, `conferir-ata` → `mostrar("ata", { focar: true })`;
  - `gerar-ata` → mostrar a Ata, esperar a montagem dela (o `montar.ata` devolve a promessa do `montarAta`) e clicar no `[data-acao="ata"]` dela, que é o "Gerar ata" de hoje;
  - `abrir-no-email` → mostrar a Ata, esperar, e clicar no `[data-acao="abrir-no-email"]` da conferência;
  - `copiar-ata` → `pedir("ata")`, `copiarAta(r.ata)`, e o botão diz "Copiada" por 2 s.
- [ ] **Step 6:** os selos. Ao abrir, quando `g.ata_estado === "rascunho"`, `pedir("ata")` uma vez e contar `r.conferencia.itens.filter(pedeAtencao)`. O `aoCarregar` do `montarAta` atualiza `g.tem_ata = Boolean(r?.ata)`, `g.ata_velha`, `g.ata_estado = r?.conferencia?.estado ?? null` e a contagem, e repinta o selo e o botão principal. As Notas pedem o texto pela mesma op que `notas.js` usa (`pedir("notas", …)`) para o selo, e o `aoMudarTexto` do `blocoDeNotas` o mantém em dia.
- [ ] **Step 7: provas**
  - `prova_proximo_passo_na_reuniao`: reunião sem ata → o principal é "Gerar a ata"; clicar registra `gerar-ata` na ponte falsa e mostra a aba Ata. Reunião com `tem_ata` e sem conferência → "Copiar a ata". Na ponte falsa, uma reunião com `ata_estado: "rascunho"` e uma conferência de três itens, dois com `avisos` → a aba diz "Ata" com o selo "rascunho · 2 pedem atenção", e o principal é "Conferir a ata";
  - `prova_selo_das_notas`: a reunião com notas de dois momentos mostra o selo "2 momentos" na aba Notas.
- [ ] **Step 8:** verde. **Step 9:** commit `feat(reuniao): o botão principal é o próximo passo da ata, e os selos dizem o que pede atenção`.

---

### Task 8: As abas na barra, e a medida em 945×610 (2A)

**Files:**
- Modify: `app-net/App/web/index.html` (um `<div class="barra__abas" id="abas-da-barra"></div>` dentro do `<header class="barra">`, depois de `#acoes-da-barra`), `app-net/App/web/app.js` (`abasDaBarra(no)` e o `navegar()` a esvazia), `app-net/App/web/reuniao.js`, `app-net/App/web/app.css` (`.barra`, `.barra__titulo`, `.reuniao-aberta__abas`, `.reuniao-aberta .controles`)
- Test: `tools/provar_reunioes.py`

**Interfaces:**
- Produces: `abasDaBarra(...nos)` em `app.js`, irmã de `acoesDaBarra`; toda troca de tela a esvazia.

- [ ] **Step 1: prova** `prova_reuniao_cabe_em_945`, `.janela = (945, 610)`, na reunião da ponte falsa com o título trocado por um de 90 caracteres:
  - `#titulo` tem uma linha só: `offsetHeight` ≤ 1,6 × o `line-height` computado, e `scrollWidth > clientWidth`, que é a reticência;
  - o `role="tablist"` mora dentro de `.barra`;
  - **a área livre**: `innerHeight − max(bottom da .barra, bottom de .reuniao-aberta .controles) − altura do .tocador` é **≥ 380 px**. Hoje é ~210 px: a prova imprime o número medido;
  - os botões da barra (`Falantes`, o principal, o ⋯) estão inteiros na tela (`right ≤ innerWidth`).
- [ ] **Step 2:** a prova falha (mede ~210).
- [ ] **Step 3:** implementar:
  - a barra ganha a área de grade `abas`, numa linha própria que ocupa a largura toda (também no corte de 899 px);
  - o `.barra__titulo` corta em uma linha (`white-space: nowrap; overflow: hidden; text-overflow: ellipsis; min-width: 0`);
  - a reunião põe o `tablist` dela com `abasDaBarra`, e não mais dentro da `.reuniao-aberta`. As abas deixam de ser um sticky próprio: `--altura-das-abas` sai, e `.reuniao-aberta .controles` gruda em `top: var(--altura-da-barra)`. O `ResizeObserver` do `app.js` já mede a barra com as abas dentro.
  - O que mais for preciso para chegar aos 380 px, nesta ordem: o respiro vertical da barra (`--espaco-4` → `--espaco-3`), e o da `.reuniao-aberta`.
- [ ] **Step 4:** a prova fica verde, e o resto da suíte também: o teclado das abas, a rolagem guardada por aba e o tocador.
- [ ] **Step 5: fotos** antes e depois, em 945×610 e 1280×800, nos temas claro e escuro, numa pasta do scratchpad: a reunião aberta nas abas Transcrição e Ata. As de "antes" saem do `HEAD` da Tarefa 0 (`git stash`/`git worktree` temporário), as de "depois" do fim desta tarefa.
- [ ] **Step 6:** commit `feat(reuniao): as abas sobem para a barra e a reunião cabe na janela padrão`.

---

## Ao fim da onda

- [ ] `node --test tools/web` e as quatro provas verdes; `dotnet test app-net/Tests/MeetingApp.Tests.csproj` verde (nenhum C# muda, mas os recursos embutidos da web mudam).
- [ ] Revisão do ramo inteiro antes de instalar.
- [ ] Instalar só com o app fechado pela bandeja: `tools/publicar.sh` a partir de `/home/andre/projects/mt-revisao-ui`. Isso **substitui a instalação oficial**, que hoje é a `envio-e-compartilhamento`. A `revisao-ui` a contém inteira.
- [ ] O dono percorre o acervo real: a reunião aberta em 945 px, o ⋯, o chip, a Semana, a última gravação.
