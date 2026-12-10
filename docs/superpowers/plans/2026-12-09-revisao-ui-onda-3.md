# Revisão da interface — onda 3: Projetos como painel, o projeto inteiro numa página (5A + 5B + D1) e Ajustes com as seções no topo (6A)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Projetos vira um painel agrupado por urgência cujas linhas abrem a página do projeto com três abas (Visão geral, Reuniões, Parâmetros); os parâmetros do projeto passam a ser editados só lá (D1), Ajustes › Clientes fica com a lista e a administração, e Ajustes troca a coluna de seções por abas no topo abaixo de 1100 px — tudo provado em 945×610.

**Architecture:** a interface web (`app-net/App/web`) e uma op nova na ponte (`painel-de-projetos`) que junta, por projeto, o que o registro sabe (abertas por lado, vencidas) e a próxima reunião da agenda. A regra do agrupamento é pura, em `projeto-regras.js`, com `node --test`. O editor de parâmetros sai de `clientes.js` para um módulo próprio antes de mudar de lugar, para a mudança de lugar não mudar comportamento.

**Tech Stack:** JavaScript em módulos ES sem build, CSS com tokens do AA Design System, C#/.NET 8 com xUnit, `node --test`, Playwright (Python).

**Spec:** `docs/superpowers/specs/2026-12-08-revisao-ui-design.md` (§5.6, §5.7, §7 D1 e D3).

**Maquetes:** `/home/andre/projects/mt-revisao-ui/.superpowers/maquetes/Projetos-A.dc.html`, `Projetos-B.dc.html`, `Ajustes-A.dc.html` (forma, não valores).

**Onde:** worktree `/home/andre/projects/mt-revisao-ui`, ramo `revisao-ui`, sobre a onda 2. Nada de push.

## Global Constraints

- CSP `style-src 'self'`: nenhum atributo `style=` nem `setAttribute("style", …)`; `el.style.x` pelo CSSOM pode.
- Nada de `innerHTML` com texto que veio do disco, do modelo ou da pessoa.
- No `app.css`, só tokens (`var(--espaco-*)`, `var(--cor-*)`, `var(--texto-*)`, `var(--raio-*)`); nenhuma cor ou medida crua nova, salvo `0`, `1px` de filete e porcentagens. Regra nova mora na seção da tela que ela desenha.
- O `data-tema="claro"` do `index.html` não se toca.
- **Onde os dados moram em disco não muda** (§8 do desenho): o que muda é a tela, não o arquivo. As mesmas ops (`prefs`, `salvar-projeto`, `renomear-projeto`, `juntar-projetos`, `apagar-projeto`, `atualizar-painel`…) continuam sendo as que gravam.
- **Um lugar só para cada coisa** (antiobjetivo do desenho): nenhum parâmetro do projeto pode ser editável em dois lugares ao fim da onda, e nenhum pode sumir.
- **O que não se sabe não vira afirmação**: sem agenda conectada, a próxima reunião é "—", o critério "menos de 24 h" não conta, e não há grupo "Sem reunião marcada".
- A janela que se prova é **945×610**; a 1280×800 continua tendo de funcionar.
- Textos em português, no tom das telas vizinhas; o rótulo exato vem do plano quando o plano o dá.
- Comentários dizem o porquê, em português.
- Commit por tarefa, em português no estilo do `git log`, terminando com `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`. Nunca `dotnet publish` à mão.

**Como rodar:**

```bash
export PATH="$HOME/.dotnet:$HOME/.local/bin:$PATH" PLAYWRIGHT_NODEJS_PATH=$(which node)
export PROVA_CHROMIUM=$(ls ~/.cache/ms-playwright/chromium_headless_shell-1243/*/chrome-headless-shell)
cd /home/andre/projects/mt-revisao-ui
dotnet test app-net/Tests/MeetingApp.Tests.csproj
dotnet build app-net/App/MeetingApp.App.csproj -p:EnableWindowsTargeting=true
node --test tools/web/*.test.mjs          # o "node --test tools/web" quebra no Node 22
uv run --with playwright python tools/provar_reunioes.py   # e provar_ajustes.py, provar_gravador.py, provar_painel_ao_vivo.py
```

As quatro provas terminam em `tudo certo.` (a do painel ao vivo, em `VEREDITO: o painel ao vivo desenha`) ao fim de cada tarefa.

## Review Focus

- **Agenda desconectada ou que falhou**: o painel aparece igual, sem erro, com "—" na próxima reunião e sem o grupo "Sem reunião marcada"; a op não demora mais que a leitura do acervo quando não há agenda.
- **Projeto criado em Ajustes sem reunião**: aparece em Projetos ("Sem reunião marcada" com agenda; "Em dia" sem), e a página dele abre direto em Parâmetros.
- **Mudar um parâmetro na aba Parâmetros e reabrir**: o valor gravado é o que volta (mesma op de antes), inclusive vocabulário com vírgulas e tipos de reunião.
- **Renomear ou juntar um projeto pelo ⋯ de Ajustes › Clientes**: a lista de Projetos e a página do projeto passam a mostrar o nome novo, e o endereço antigo não deixa a tela em branco.
- **Ajustes em 945 px com a aba Clientes**: lista e detalhe lado a lado, sem rolagem horizontal; acima de 1100 px a coluna de seções volta.

---

### Task 1: O editor de parâmetros num módulo próprio (preparo da D1)

Refatoração sem mudança visível: o corpo de cada projeto em Ajustes › Clientes (`linhaDeProjeto`, `clientes.js` ~231-536: vocabulário, idioma, modelo, falantes, tipo de ata, briefing, diarização, painel de pendências, tipos de reunião) vai para um módulo que a página do projeto vai usar na Tarefa 4.

**Files:**
- Create: `app-net/App/web/parametros-do-projeto.js`
- Modify: `app-net/App/web/clientes.js`
- Test: `tools/provar_ajustes.py`

**Interfaces:**
- Produces: `editorDeParametros(cliente: string, projeto: string, ctx: { catalogo, diarizadores, tipos, gravacoes, recarregar }) → HTMLElement` — os campos e o salvar de hoje, sem o topo do projeto e sem Renomear/Juntar/Apagar/"Ver as reuniões" (que ficam em `clientes.js`).

- [ ] **Step 1:** rodar `provar_ajustes.py` e guardar a saída (a base).
- [ ] **Step 2:** extrair, sem mudar texto, ids (`projeto-idioma`, `projeto-modelo`, `projeto-falantes`, `projeto-tipo`, `projeto-briefing`, `projeto-diarizacao`, `projeto-painel`, `projeto-vocabulario`, `tipo-N-*`) nem ordem; `clientes.js` passa a chamar `editorDeParametros` dentro do corpo do projeto.
- [ ] **Step 3:** `provar_ajustes.py` com a mesma saída da base; as outras três provas e o node verdes.
- [ ] **Step 4:** commit `refactor(clientes): o editor de parâmetros do projeto num módulo próprio`.

---

### Task 2: A op `painel-de-projetos` (5A, núcleo)

**Files:**
- Modify: `app-net/App/Ponte.cs` (a op e os tipos de resposta), um arquivo novo em `app-net/Nucleo/Projeto/` para a conta pura
- Test: `app-net/Tests/` (arquivo novo para a conta pura)

**Interfaces:**
- Consumes: `LeitorDoProjeto.Ler`, `RegistroDoProjeto.Abertas(lado)`, `Briefing.Vencida(item, hoje)` (onda 2, T5), `ProjetoDaAgenda.Achar(raiz, idDoEvento, titulo)`, `ClienteDaAgenda`.
- Produces: op `painel-de-projetos` → `{ agenda: "ok" | "desconectada" | "falhou", projetos: [{ cliente, projeto, abertas_cliente, abertas_nossas, vencidas, proxima: string|null /* ISO do início */ }] }`, um item por projeto que **existe** (`_projetos.ListarClientes()`/`ListarProjetos(c)`) ou que tem reunião.

- [ ] **Step 1: os testes da conta pura** (`ResumoDoProjeto.De(RegistroDoProjeto r, DateOnly hoje)` → abertas por lado e vencidas — vencida conta dos dois lados): um registro com 2 abertas do cliente (uma vencida), 1 nossa vencida e 1 concluída → `abertas_cliente 2, abertas_nossas 1, vencidas 2`; registro vazio → zeros. E o casamento da próxima reunião (`ProximaPorProjeto(eventos, achar)`): dois eventos do mesmo projeto → o mais cedo; evento sem projeto → ignorado.
- [ ] **Step 2:** rodar, ver falhar; implementar a conta pura.
- [ ] **Step 3: a op**: lê o registro de cada projeto; com agenda autorizada (`ClienteDaAgenda.EstaAutorizado()`), lê os próximos **7 dias** (uma busca só, se o cliente da agenda permitir o intervalo; senão dia a dia) e casa cada evento pelo `ProjetoDaAgenda.Achar`; sem autorização → `agenda: "desconectada"` sem tocar a rede; falha da agenda → `"falhou"` e `proxima: null` em todos, sem erro na resposta.
- [ ] **Step 4:** `dotnet test` e o build do App verdes.
- [ ] **Step 5:** commit `feat(projetos): o painel dos projetos com a próxima reunião da agenda`.

---

### Task 3: A lista de Projetos agrupada por urgência (5A, tela)

**Files:**
- Modify: `app-net/App/web/projeto-regras.js`, `app-net/App/web/projetos.js` (`telaDeProjetos` ~46-89), `app-net/App/web/app.css` (seção de Projetos)
- Test: `tools/web/projeto-regras.test.mjs`, `tools/provar_reunioes.py` (ou uma `tools/provar_projetos.py` nova, no molde das outras, se a de reuniões ficar grande demais — diga qual)

**Interfaces:**
- Consumes: Task 2 (`painel-de-projetos`); `estadoDe(g)` de `reunioes-regras.js` (as chaves `nao-transcrita`, `ata-velha`, e a de "Ata a conferir").
- Produces: `painelDeProjetos(gravacoes, resumo, agora: Date) → { cabecalho: string, grupos: [{ id: "precisa" | "em-dia" | "sem-reuniao", titulo, linhas: [{ cliente, projeto, proxima, abertas: "2 · 1" | "", atencao: string[], ultima }] }] }`.

- [ ] **Step 1: os testes de `painelDeProjetos`**:
  - um projeto com vencida → grupo "Precisa de você", `atencao` contém "1 vencida";
  - um com reunião em 3 h (agenda "ok") → "Precisa de você" (menos de 24 h), `atencao` vazio se nada mais;
  - um com a última reunião "Ata a conferir" → "Precisa de você", `atencao` contém "ata a conferir";
  - um com reunião em 3 dias e nada pendente → "Em dia";
  - um sem próxima reunião (agenda "ok") → "Sem reunião marcada";
  - com `agenda: "desconectada"`: nenhum grupo "sem-reuniao", a reunião em 3 h não conta como urgência, e `proxima` é "—";
  - "não transcrita" e "ata desatualizada" entram em `atencao` mas **não** puxam para "Precisa de você" (o desenho põe na urgência só vencida, ata a conferir e reunião em < 24 h);
  - `cabecalho` = `"6 com reunião · 2 precisam de você"` para seis com reunião e dois urgentes; grupo vazio não aparece;
  - projeto existente sem reunião nenhuma → "Sem reunião marcada" com agenda, "Em dia" sem.
- [ ] **Step 2:** rodar, ver falhar; implementar; verde.
- [ ] **Step 3: a prova** em 945×610 (ponte falsa com `painel-de-projetos` e `gravacoes`): os grupos na ordem, as linhas com cliente, próxima reunião ("amanhã, 10:00" / "—"), abertas "cliente · nós", o que pede atenção e a última; clicar numa linha abre a página do projeto (o pedido `projeto` com o cliente e o projeto da linha); com agenda desconectada, nenhuma "Sem reunião marcada".
- [ ] **Step 4:** a tela; a dica do pé ("Cliente e projeto se ajustam em Ajustes › Clientes") passa a dizer que os parâmetros ficam na página de cada projeto.
- [ ] **Step 5:** as quatro provas e o node verdes; fotos 945×610.
- [ ] **Step 6:** commit `feat(projetos): a lista agrupada pelo que precisa de você`.

---

### Task 4: A página do projeto em três abas (5B + D1, tela)

**Files:**
- Modify: `app-net/App/web/projetos.js` (`telaDoProjeto` ~91-630), `app-net/App/web/app.js` (se o endereço precisar levar a aba), `app-net/App/web/reunioes.js` (exportar o desenho da linha da reunião, se ainda não for), `app-net/App/web/app.css`
- Test: a prova da Task 3

**Interfaces:**
- Consumes: `editorDeParametros` (Task 1); `abasDaBarra` e `cabecalho` de `app.js` (onda 1).
- Produces: `telaDoProjeto(cliente, projeto, { …, aba: "geral" | "reunioes" | "parametros" })`.

O desenho é o da §5.6 e da maquete `Projetos-B`:

- **As abas na barra**, como na reunião aberta (onda 1, `abasDaBarra`): Visão geral · Reuniões · Parâmetros. "Preparar o briefing" fica no cabeçalho (onde hoje o briefing é acionado dentro da página).
- **Visão geral**: o que a página tem hoje — o aviso de ata não conferida com "Conferir agora" (que abre a reunião direto na sequência da onda 2), as pendentes por lado com responsável, prazo e quantas vezes foram cobradas, "+ Acrescentar fora de reunião", as decisões vigentes, a linha do tempo e a proposta do Claude quando há. Nada disso muda de regra; só de lugar.
- **Reuniões**: as reuniões do projeto, com o mesmo desenho de linha da lista de Reuniões (o mesmo código, exportado; não uma segunda versão), mais recente em cima; clicar abre a reunião.
- **Parâmetros**: o `editorDeParametros(cliente, projeto, …)`.
- **Projeto sem reunião** abre em Parâmetros.

- [ ] **Step 1: as provas**, 945×610: abrir um projeto pela lista mostra as três abas na barra e a Visão geral; "Reuniões" lista as reuniões do projeto na ordem e clicar numa abre a reunião; "Parâmetros" mostra `#projeto-idioma` e mudar o idioma pede `salvar-projeto` (ou a op que o editor usa hoje) com o valor novo; um projeto sem reunião abre em Parâmetros; "Preparar o briefing" no cabeçalho faz o que o botão de hoje faz.
- [ ] **Step 2:** rodar, ver falhar; implementar; verde.
- [ ] **Step 3:** as quatro provas e o node verdes; fotos 945×610 das três abas.
- [ ] **Step 4:** commit `feat(projetos): o projeto inteiro numa página, com os parâmetros dele`.

---

### Task 5: Ajustes › Clientes fica com a lista e a administração (D1, D3)

**Files:**
- Modify: `app-net/App/web/clientes.js`, `app-net/App/web/app.css` (seção de Clientes), `app-net/App/web/menu.js` (só se faltar algo ao `menuDeAcoes`), `docs/BACKLOG.md` (só o acréscimo do UI-15), o histórico da D-C no desenho do redesenho de setembro (`grep -ln "D-C" docs/superpowers/specs/`)
- Test: `tools/provar_ajustes.py`

- [ ] **Step 1: as provas** em `provar_ajustes.py`, 945×610 e 1280×800: a aba Clientes mostra a lista de clientes e, no detalhe, os projetos do cliente, cada um com "Abrir o projeto ›" e um ⋯ (Renomear…, Juntar com outro projeto…, filete, Apagar projeto…) — e **nenhum** `#projeto-idioma` (nem qualquer outro campo de parâmetro) em Ajustes; "Abrir o projeto ›" leva à página do projeto na aba Parâmetros; Renomear pelo ⋯ pede `renomear-projeto` como hoje; lista e detalhe lado a lado em 945 (o `left` do detalhe maior que o `right` da lista).
- [ ] **Step 2:** rodar, ver falhar; implementar (o "+ Cliente" e o ⋯ do cliente ficam como estão; o texto do bloco deixa de dizer que cada projeto guarda o vocabulário *aqui*); verde.
- [ ] **Step 3: os papéis**: no desenho de setembro, a D-C ganha uma linha "Revogada em 09/12/2026 pela D1 da revisão de dezembro (`docs/superpowers/specs/2026-12-08-revisao-ui-design.md` §5.6): os parâmetros do projeto passam a ser editados na página do projeto." No `docs/BACKLOG.md`, no tema 1, um item `UI-15` — o mini-gravador flutuante por cima da chamada (opção 1C do canvas da revisão de dezembro), com o gatilho "quando o Gravador na janela principal não bastar durante a chamada" — no formato dos itens vizinhos. Não mexer em mais nada do backlog.
- [ ] **Step 4:** as quatro provas e o node verdes.
- [ ] **Step 5:** commit `feat(clientes): Ajustes fica com a lista e a administração; os parâmetros moram no projeto`.

---

### Task 6: Ajustes com as seções no topo em janela estreita (6A)

**Files:**
- Modify: `app-net/App/web/configuracoes.js` (`telaDeAjustes` ~1608-1731), `app-net/App/web/app.css` (seção de Ajustes, o corte de 1099 px ~350)
- Test: `tools/provar_ajustes.py`

- [ ] **Step 1: as provas**: em 945×610 as seções (Geral, Gravador, Modelos, Transcrição, Atas, Clientes, Vozes) são uma fileira de abas sob o título (todas no mesmo `top` ± 4 px, ou rolando na horizontal sem quebrar linha), o conteúdo começa à esquerda a menos de 140 px da borda do trilho, e a versão do app aparece no pé da barra de abas (ou da página, se a barra rolar); em 1280×800 a coluna de seções continua à esquerda como hoje; as setas ← → navegam entre as abas como hoje.
- [ ] **Step 2:** rodar, ver falhar; implementar (o mesmo elemento de navegação nos dois modos, mudado por CSS — nada de duas navegações no DOM); verde.
- [ ] **Step 3:** as quatro provas e o node verdes; fotos 945×610 de Geral e Clientes.
- [ ] **Step 4:** commit `feat(ajustes): em janela estreita, as seções sobem para o topo`.
