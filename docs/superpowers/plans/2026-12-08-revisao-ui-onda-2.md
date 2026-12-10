# Revisão da interface — onda 2: o Gravador com as notas em primeiro (1B), a conferência um item por vez (3B) e a lista com o briefing em destaque (4A)

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** as três pranchas da onda 2 da revisão de dezembro — o Gravador gravando com as notas na área principal e o print saindo da janela da reunião, a conferência da ata passando um item por vez, e a lista de Reuniões com o briefing da véspera num cartão com contagens —, provadas em 945×610.

**Architecture:** a interface web (`app-net/App/web`) e duas mudanças pequenas no C#: a escolha da janela do print (uma função pura ao lado de `FonteAutomatica`, e o `Gravador` que a usa) e as contagens do briefing (calculadas no núcleo, ditas pela ponte). Regra testável fora do navegador vai para `*-regras.js` (`node --test`) ou para o núcleo (`dotnet test`); o que só existe com DOM é provado no Chromium com a ponte falsa.

**Tech Stack:** JavaScript em módulos ES sem build, CSS com tokens do AA Design System, C#/.NET 8 com xUnit, `node --test`, Playwright (Python).

**Spec:** `docs/superpowers/specs/2026-12-08-revisao-ui-design.md` (§5.3, §5.4, §5.5, §5.1 conserto 5).

**Maquetes** (as pranchas escolhidas, para olhar a forma): `/home/andre/projects/mt-revisao-ui/.superpowers/maquetes/Gravador-B.dc.html`, `Conferencia-B.dc.html`, `Reunioes-A.dc.html`. São HTML com CSS de mentira (cores cruas): a forma vale, os valores não — no `app.css` só tokens.

**Onde:** worktree `/home/andre/projects/mt-revisao-ui`, ramo `revisao-ui`, sobre a onda 1 (f3fb255). Nada de push.

**Em sequência, não em paralelo** *(decisão do controlador)*: o desenho previa três ramos em paralelo; as seis tarefas vão em fila no mesmo ramo, porque as três frentes dividem `app.css` e a ponte falsa das provas, e a junção manual custaria mais que a espera.

## Global Constraints

- CSP `style-src 'self'`: nenhum atributo `style=` em HTML nem `setAttribute("style", …)`. `el.style.x = …` pelo CSSOM é permitido.
- Nada de `innerHTML` com texto que veio do disco, do modelo ou da pessoa: `textContent` e `createElement`.
- No `app.css`, só tokens do design system (`var(--espaco-*)`, `var(--cor-*)`, `var(--texto-*)`, `var(--raio-*)`): nenhuma cor ou medida crua nova, salvo `0`, `1px` de filete e porcentagens. Regra nova mora na seção do `app.css` da tela que ela desenha.
- O `data-tema="claro"` do `index.html` não se toca.
- **Nada da gravação de áudio muda**: `DriftAnchor`, `StreamingResampler`, `CrashSafeWavWriter`, `PacketTimeline`, `TrackStats`, `WasapiTrackCapture`, e "mute escreve silêncio". A captura de **tela** muda só na escolha da janela; `CapturaDeTela` não muda.
- A janela que se prova é **945×610**. A 1280×800 continua tendo de funcionar.
- Textos da tela em português, no tom das telas vizinhas; o rótulo exato vem do plano quando o plano o dá.
- Comentários dizem o porquê, em português, no estilo do arquivo.
- Commit por tarefa, mensagem em português no estilo do `git log` (`feat(gravador): …`, `fix(web): …`), terminando com `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`.
- **Nunca** `dotnet publish` à mão; `dotnet test` sim.

**Como rodar:**

```bash
export PATH="$HOME/.dotnet:$HOME/.local/bin:$PATH" PLAYWRIGHT_NODEJS_PATH=$(which node)
export PROVA_CHROMIUM=$(ls ~/.cache/ms-playwright/chromium_headless_shell-1243/*/chrome-headless-shell)
cd /home/andre/projects/mt-revisao-ui
dotnet test app-net/Tests/MeetingApp.Tests.csproj            # 1198 hoje
node --test tools/web                                        # 117 hoje
uv run --with playwright python tools/provar_gravador.py     # e provar_reunioes.py, provar_ajustes.py, provar_painel_ao_vivo.py
```

As quatro provas têm de terminar em `tudo certo.` (a do painel ao vivo, em `VEREDITO: o painel ao vivo desenha`) ao fim de **cada** tarefa, não só das que as mudam.

## Review Focus

- **Gravando sem legenda** (desligada ou impedida): a faixa da legenda some, "Ver a legenda ›" não existe, e as notas ocupam a largura toda — nada de cartão "Sem legenda" roubando a coluna das notas.
- **Print com duas reuniões abertas e a agenda sem plataforma**: sai a da frente; com nenhuma achável (extensão ausente, janela minimizada), sai o monitor em foco — o print nunca falha por causa da escolha.
- **Conferência com o foco num campo**: Enter, C e T dentro do editor de Corrigir (ou de qualquer `input`/`textarea`) escrevem, não aprovam nem tiram.
- **Ata conferida** aberta na aba: sem sequência, a ata e o "Abrir no e-mail" (o `data-acao="abrir-no-email"` que o botão principal da reunião clica continua existindo).
- **Briefing com projeto sem pendência nenhuma** (só "decidido" ou "próxima"): o cartão aparece sem chips de contagem vazios ("0 nossas" não se escreve).

---

### Task 1: O print sai da janela da reunião (§5.3, captura)

**Files:**
- Modify: `app-net/Gravacao/FonteAutomatica.cs`, `app-net/App/Bandeja/Gravador.cs` (`QuerAExtensao` ~570, `AlvoDoPrint` ~561, e onde a gravação começa e termina), `app-net/App/Aplicacao.cs` (`CapturarTela` ~218-230), se preciso `app-net/App/Nativo/Win32.cs`
- Test: `app-net/Tests/FonteAutomaticaTests.cs`

**Interfaces:**
- Produces: `FonteAutomatica.EscolherParaOPrint(string? appNoNavegador, bool zoomAberto, string? plataformaDaAgenda, EscolhaAutomatica naFrente) → EscolhaAutomatica`; `Gravador.AcharAlvoDoPrint() → AlvoDoPrint?` (nulo = monitor em foco).

- [ ] **Step 1: os testes da regra**, em `FonteAutomaticaTests`, um `[Theory]` com estes casos (`app`, `zoom`, `agenda`, `naFrente` → esperado):
  - `null, false, null, Nenhuma` → `Nenhuma`
  - `"meet", false, null, Nenhuma` → `Navegador`
  - `null, true, "meet", Nenhuma` → `Zoom` (uma só aberta: ela, diga a agenda o que disser)
  - `"teams", true, "teams", Zoom` → `Navegador` (a agenda desempata e ganha da frente)
  - `"meet", true, "zoom", Navegador` → `Zoom`
  - `"meet", true, null, Zoom` → `Zoom` (sem agenda, a da frente)
  - `"meet", true, "teams", Navegador` → `Navegador` (agenda de outra plataforma não desempata)
  - `"meet", true, null, Nenhuma` → `Nenhuma` (duas e nenhuma na frente: o monitor)
- [ ] **Step 2:** rodar, ver falhar (método não existe).
- [ ] **Step 3: `EscolherParaOPrint`**: a mesma ordem do `Escolher`, com `naFrente` no lugar do "fica a que já estava" (um print não tem quadro anterior — §5.3). Doc-comment dizendo isso.
- [ ] **Step 4: `Gravador.AcharAlvoDoPrint()`**: o `_tela?.Alvo` quando há vídeo (é a mesma decisão); senão, gravando, procura agora — a aba pela `_abaDaReuniao` com `JanelasDoNavegador.Listar()` + `JanelaDaReuniao.Escolher`/`Decidir` (vale só a situação sem aviso, `JanelaDaReuniao.Aviso(...) is null`), o Zoom com `JanelasDoZoom.Listar()` + `ReuniaoDoZoom.Decidir` (vale só sem aviso; `DaTela` quando compartilhando, como em `FonteDoZoom`), `plataformaDaAgenda = Evento?.Plataforma`, e `naFrente` pela ordem Z das duas janelas achadas (a que vem antes andando de cima para baixo, ignorando a janela do PulseMeet). Qualquer exceção na procura → nulo. Uma linha no `Registro` ("print: a reunião do navegador" / "do Zoom" / "o monitor em foco") para o diagnóstico.
- [ ] **Step 5: a extensão ouvindo durante a gravação**: `QuerAExtensao` passa a incluir `Estado.Gravando`, e `AplicarSincronia()` é chamado quando a gravação começa e quando termina, para a porta abrir e fechar junto. Fora de uma gravação, nada muda.
- [ ] **Step 6: `Aplicacao.CapturarTela`** usa `_gravador.AcharAlvoDoPrint()` no lugar da propriedade, mantendo o `?? CapturaDeTela.DoMonitorEmFoco(nossa)` — janela que não deixou copiar cai no monitor, como hoje. Atualizar o comentário de lá.
- [ ] **Step 7:** `dotnet test` verde (1198 + os novos).
- [ ] **Step 8:** commit `feat(gravador): o print sai da janela da reunião mesmo sem a gravação de tela`.

---

### Task 2: O Gravador gravando, notas em primeiro (1B)

**Files:**
- Modify: `app-net/App/web/gravador.js` (~221-366, `aplicar` ~469-544), `app-net/App/web/aovivo.js`, `app-net/App/web/notas.js`, `app-net/App/web/app.css` (seção do gravador ~2120-2280)
- Test: `tools/provar_gravador.py`, `tools/provar_painel_ao_vivo.py`

**Interfaces:**
- Consumes: `painelAoVivo(opcoes)` → `{ raiz, encerrar }` (aovivo.js); `blocoDeNotas(gravacao, opcoes)` (notas.js).
- Produces: `painelAoVivo` ganha `opcoes.aoFalar(falas)` — chamado com as **três últimas** falas fechadas (`[{ quem: "Você"|"Outros", texto, t }]`) cada vez que uma fala fecha, para a faixa; `blocoDeNotas` ganha `opcoes.listarMomentos` (booleano): a coluna de momentos aparece sem `aoTocar`, e clicar num momento põe o cursor do campo no começo daquela linha (a gravação ainda corre, não há o que tocar).

O desenho é o da §5.3 e da maquete `Gravador-B`:

- **Uma linha de controle** (`.grav-faixa`): ponto, relógio, título com o chip do vínculo e "N convidados", os dois medidores compactos ("mic" e "reunião", barras curtas lado a lado, na mesma linha), e Marcar momento, Capturar tela, Mutar, Parar. Abaixo de 62rem de container, os botões descem para uma segunda linha (como hoje); os medidores deixam de ter linha própria de ponta a ponta.
- **A faixa da legenda** (`.grav-legenda`), logo abaixo: rótulo "Legenda" com o selo "rascunho", as três últimas falas ("Outros · …", a mais recente por último, cada uma numa linha com reticências), e o botão "Ver a legenda ›". Some quando a legenda está desligada ou impedida (o mesmo `aoSaber` que hoje esconde `previa.raiz`).
- **As notas na área principal** (`.grav-grade`): as abas Notas | Perguntar ocupam a largura; dentro de Notas, o campo à esquerda e a coluna "Momentos · N" à direita (com `listarMomentos`), e no pé "Ctrl+V cola uma imagem · Inserir imagem" e o "salvo".
- **"Ver a legenda ›"** abre o painel ao vivo inteiro numa segunda coluna, ao lado das notas, com um "Fechar" no topo dele; fechado por padrão, e a escolha vale até a gravação acabar. O painel continua sendo um por gravação (o `novaPrevia` de hoje); ele só muda de lugar.
- **Sem legenda**, o cartão "Sem legenda nesta gravação" deixa de ocupar uma coluna: vira uma linha discreta no lugar da faixa ("Sem legenda nesta gravação · Abrir Ajustes › Gravador"), e as notas ficam com a largura toda.
- **Abaixo de 960 px**, nada empilha por cima das notas: a coluna de momentos desce para baixo do campo, e o painel da legenda aberto vai para baixo das notas. O campo das notas é sempre o primeiro bloco depois da faixa.
- O `title` do Capturar tela passa a dizer: "Guarda um print da janela da reunião — ou, sem ela, do monitor em que você está — na pasta da gravação, e põe nas notas com o tempo" (+ o atalho, como hoje).

- [ ] **Step 1: as provas novas**, em `provar_gravador.py`, numa função com `.janela = (945, 610)` e a cena gravando com legenda ligada e quatro falas enviadas (o `legenda(pagina, …)` que já existe):
  - a faixa `.grav-legenda` mostra exatamente as três últimas falas, na ordem;
  - o campo `.notas__texto` começa a menos de 170 px do topo da janela e tem pelo menos 250 px de altura; o `.aovivo` está escondido;
  - clicar "Ver a legenda ›" mostra o `.aovivo` à direita do campo (o `left` dele maior que o `right` do campo) e "Fechar" o esconde de novo;
  - com duas linhas `[00:00:12] …` no campo, a coluna de momentos mostra "Momentos · 2" ao lado do campo, e clicar no segundo põe a seleção do campo no começo da segunda linha;
  - outra função, sem legenda (`prova_sem_legenda` já monta a cena): `.grav-legenda` escondida, e o campo das notas tem a largura da grade (± 40 px);
  - a `prova_janela_estreita_gravando` (900×700) passa a conferir que `.notas__texto` vem antes de qualquer `.aovivo` visível, de cima para baixo.
- [ ] **Step 2:** rodar `provar_gravador.py`, ver as novas falharem.
- [ ] **Step 3:** `aoFalar` em `aovivo.js` e `listarMomentos` em `notas.js` (a lista se redesenha em toda mudança do texto, inclusive na linha que o Marcar momento e a captura põem).
- [ ] **Step 4:** a montagem nova em `gravador.js` e o CSS, aproveitando o que existe (a `prova_gravando_faixa_e_grade` e as demais continuam valendo; ajuste uma asserção antiga só se ela descreve o desenho velho, e diga qual no relatório).
- [ ] **Step 5:** as quatro provas e `node --test tools/web` verdes. Tirar fotos 945×610 de gravando com legenda, com a legenda aberta e sem legenda, para `/tmp/claude-1000/s/050158467604/scratchpad/fotos-onda2/` (o `fotografar` da prova já faz o molde).
- [ ] **Step 6:** commit `feat(gravador): gravando, as notas ficam com a tela e a legenda vira faixa`.

---

### Task 3: As contas da conferência em sequência (3B, regras)

**Files:**
- Modify: `app-net/App/web/conferencia-regras.js`
- Test: `tools/web/conferencia-regras.test.mjs`

**Interfaces:**
- Consumes: `GRUPOS`, `visto`, `fora`, `aberturaPedeAtencao` (já existem).
- Produces:
  - `sequencia(c) → string[]`: os ids na ordem do mapa — `"abertura"` primeiro quando `c.abertura` tem texto, depois os itens de `resolvido`, `pendente` e `a_confirmar`, nessa ordem (a dos `GRUPOS`), e dentro do grupo na ordem de `c.itens`.
  - `mapaDaConferencia(c) → [{ tipo, titulo, vistos, total, itens: [{ id, texto, visto, fora }] }]`: um grupo por tipo dos `GRUPOS`, na ordem deles; `a_confirmar` só aparece com item; `total` conta todos os itens do grupo, `vistos` os que `visto()` (o retirado conta como visto); `texto` é o `item.texto` cortado em 60 caracteres com "…".
  - `primeiroAVer(c) → string|null`: o primeiro id da `sequencia` ainda não visto (a abertura conta como não vista quando `aberturaPedeAtencao(c)`); se todos vistos, o primeiro da sequência; `null` sem nada.
  - `vizinho(c, id, passo) → string|null`: o id `passo` posições adiante (`+1`/`-1`) na `sequencia`, ou `null` fora dela.

- [ ] **Step 1: os testes**, com uma conferência de sete itens (2 resolvidos, 3 pendentes, 1 a confirmar, 1 retirado entre os pendentes) e abertura com texto:
  - `sequencia` = `["abertura", r1, r2, p1, p2, p3, a1]` (o retirado fica no lugar dele);
  - `mapaDaConferencia` com `vistos`/`total` de cada grupo, e "a_confirmar" ausente quando não há item desse tipo;
  - `primeiroAVer` pula a abertura aprovada e o retirado; devolve a sequência[0] quando tudo foi visto; `null` para `{ itens: [], abertura: "" }`;
  - `vizinho` no começo com `-1` e no fim com `+1` → `null`.
- [ ] **Step 2:** rodar, ver falhar.
- [ ] **Step 3:** implementar.
- [ ] **Step 4:** `node --test tools/web` verde.
- [ ] **Step 5:** commit `feat(conferencia): a ordem e o mapa da conferência em sequência`.

---

### Task 4: A conferência um item por vez (3B, tela)

**Files:**
- Modify: `app-net/App/web/conferencia.js`, `app-net/App/web/atas.js` (~213-250, onde `montarConferencia` é chamado), `app-net/App/web/reuniao.js` (o passo "conferir" e o cabeçalho), `app-net/App/web/app.css` (seção da conferência)
- Test: `tools/provar_reunioes.py` (a fixture `CONFERENCIA` cresce para sete itens, como na Task 3)

**Interfaces:**
- Consumes: Task 3 (`sequencia`, `mapaDaConferencia`, `primeiroAVer`, `vizinho`); `cabecalho(t, sub, voltar)` e as ações da barra da 2A.
- Produces: `montarConferencia(corpo, g, resposta, { recarregar, aoMudar, sequencia })` — com `sequencia: true` desenha o modo sequência; sem ela, a aba Ata da formalização.

O desenho é o da §5.4 e da maquete `Conferencia-B`:

- **A aba Ata de uma formalização** deixa de ser a lista de conferência. Ela mostra a ata (o mesmo desenho de leitura das outras atas) com, em cima, o estado: a conferir → "N de M itens vistos" e o botão primário "Conferir a ata", que entra na sequência; conferida → a linha de hoje com Copiar, "Abrir no e-mail" (`data-acao="abrir-no-email"`) e "Marcar como enviada".
- **O passo "Conferir a ata"** do cabeçalho da reunião (2A) entra direto na sequência.
- **Na sequência**, a reunião troca o cabeçalho: título "Conferindo a ata · <título>", sub "item 5 de 7 · 4 vistos", e na barra só "Sair da sequência", que volta à aba Ata. As abas e a busca somem enquanto ela dura.
- **O cartão** (um só): tipo (Resolvido / Pendente / A confirmar / Abertura do e-mail), "pede atenção" quando há aviso ou é a confirmar, o texto, responsável, lado, prazo, a sugestão de data (o `dataDoPrazo` de hoje), a ligação com o projeto (o `ligacao` de hoje), os avisos, e as falas (o `fala` de hoje). **Ao chegar num item, a primeira fala toca sozinha** (`ouvir(g, inicio)`); falha de áudio vira o aviso de hoje, sem travar.
- **Os botões**: Aprovar (`Enter`), Corrigir (`C`; "Dar destino" no a confirmar, que não tem Aprovar — `Enter` abre o destino), Tirar (`T`); "‹ anterior" e "próximo ›" (`←`/`→`). Aprovar e Tirar avançam para o próximo da sequência depois que o núcleo responde. Corrigir abre o `editor` de hoje **no lugar do cartão**; salvar volta ao cartão do mesmo item. Retirado mostra "Trazer de volta".
- **O mapa à direita**: um grupo por linha do `mapaDaConferencia` ("Resolvidos 2 de 2"), a abertura em cima quando há, cada item com ✓ quando visto e riscado quando retirado, o atual marcado (`aria-current="step"`); clicar vai a ele. No pé do mapa, "+ Acrescentar resolvido" e "+ Acrescentar pendente" abrem o editor de item novo no lugar do cartão.
- **No fim** (depois do último, ou "próximo ›" no último): o painel dos itens do projeto que a ata não citou (o `painelNaoFaladas` de hoje, quando há) e o botão "Concluir e abrir no e-mail", que roda o `concluir()` de hoje e, conferida, o `abrirNoEmail()`. Bloqueio (`bloqueios(c)`) leva ao item que bloqueia, com a frase em cima do cartão.
- **Teclas só com o foco fora de campo**: com o foco num `input`, `textarea`, `select` ou `[contenteditable]`, nenhuma tecla da sequência age.
- A janela 945×610 mostra o cartão e o mapa lado a lado; abaixo de 720 px o mapa desce.

- [ ] **Step 1: as provas**, em `provar_reunioes.py`, em 945×610 (`.janela`), com a fixture de sete itens: abrir a reunião, clicar o botão principal ("Conferir a ata") e então **só com o teclado**: `Enter` em cada item que aceita, `T` num, `→` para pular, até o fim, e conferir que a ponte falsa recebeu as `conferencia` com `aprovar`/`tirar` dos ids certos, na ordem; que o mapa mostra "Resolvidos 2 de 2"; que com o foco no editor (`C`) digitar "t" escreve no campo e não pede `tirar`; que "Sair da sequência" volta à aba Ata com "Conferir a ata" visível; e que a fala tocou (`window.__pedidos` com a op que o `ouvir` usa, ou o `<audio>` com o tempo da fala — o que a ponte falsa já registrar). Uma segunda prova: ata conferida → a aba mostra "Abrir no e-mail" e o botão principal da reunião o aciona (a prova da onda 1 que já faz isso continua valendo).
- [ ] **Step 2:** rodar, ver falhar.
- [ ] **Step 3:** implementar.
- [ ] **Step 4:** as quatro provas e `node --test tools/web` verdes; fotos 945×610 da sequência e do mapa para a pasta de fotos.
- [ ] **Step 5:** commit `feat(conferencia): um item por vez, com o mapa ao lado e o teclado`.

---

### Task 5: As contagens do briefing, no núcleo (4A)

**Files:**
- Modify: `app-net/Nucleo/Projeto/Briefing.cs` (ou um arquivo novo ao lado, `ContagensDoBriefing.cs`), `app-net/App/Ponte.cs` (`BriefingPendente` ~722 e `RodadaDoBriefingAsync` ~3650)
- Test: `app-net/Tests/` (o arquivo de testes do briefing que existe; `grep -l "Briefing.Montar" app-net/Tests`)

**Interfaces:**
- Produces: `ContagensDoBriefing De(RegistroDoProjeto r, DateOnly hoje)` com `VencidasDoCliente`, `AbertasDoCliente`, `AbertasNossas` (ints) e `UltimaConferida` (`"dd/MM"` ou `""`); na ponte, `BriefingPendente` ganha `contagens: { vencidas_cliente, abertas_cliente, abertas_nossas, ultima_conferida }` e `cliente_nome` (o nome do lado do cliente quando o projeto tem, senão o nome do cliente).

- [ ] **Step 1: os testes**: um registro com 3 pendências abertas do cliente (uma com prazo antes de `hoje`), 2 nossas, uma concluída (não conta) e duas atas conferidas (a última em 30/11) → `1, 3, 2, "30/11"`; registro vazio → `0, 0, 0, ""`. "Vencida" usa a mesma regra que o briefing já usa para dizer atraso na `LinhaDaPendencia` — reaproveitar, não reescrever.
- [ ] **Step 2:** rodar, ver falhar.
- [ ] **Step 3:** implementar, e preencher `contagens` e `cliente_nome` no `BriefingPendente` da rodada (o registro já está lido ali).
- [ ] **Step 4:** `dotnet test` verde.
- [ ] **Step 5:** commit `feat(briefing): o aviso da véspera leva as contagens do projeto`.

---

### Task 6: A lista de Reuniões acertada, com o cartão do briefing (4A; conserto 5)

**Files:**
- Modify: `app-net/App/web/reunioes.js` (`avisarDeVersaoNova` ~76-125, `faixaDoBriefing` ~311-335, `metaDe` ~900, o painel ~737-761, as `ferramentas` ~118), `app-net/App/web/trilho.js`, `app-net/App/web/index.html` (só o ponto no item Ajustes, sem tocar o `data-tema`), `app-net/App/web/reunioes-regras.js`, `app-net/App/web/app.css`
- Test: `tools/web/reunioes-regras.test.mjs`, `tools/provar_reunioes.py`

**Interfaces:**
- Consumes: Task 5 (`briefing_pendente.contagens`, `briefing_pendente.cliente_nome`).
- Produces: `chipsDoBriefing(b) → string[]` e `quandoDoBriefing(inicioIso, agora) → string` em `reunioes-regras.js`.

- [ ] **Step 1: os testes de regra**:
  - `chipsDoBriefing({ cliente_nome: "Ponte", contagens: { vencidas_cliente: 1, abertas_cliente: 2, abertas_nossas: 2, ultima_conferida: "30/11" } })` → `["1 vencida da Ponte", "2 pendências da Ponte", "2 nossas", "última conferida em 30/11"]`; singular/plural ("1 pendência da Ponte", "2 vencidas…", "1 nossa"); contagem zero some; sem `contagens` → `[]`.
  - `quandoDoBriefing` → `"hoje, 10:00"`, `"amanhã, 10:00"`, e fora disso `"qui, 10/12, 10:00"`.
- [ ] **Step 2:** rodar, ver falhar; implementar; verde.
- [ ] **Step 3: as provas** em `provar_reunioes.py`, 945×610, com a ponte falsa devolvendo um `briefing_pendente` com contagens e uma `atualizacao` com versão nova:
  - o cartão `.reunioes__briefing` acima da lista mostra "Briefing pronto · amanhã, 10:00", o título, os quatro chips e "Abrir o briefing"; o ✕ (`aria-label="Dispensar o briefing"`) pede `briefing-visto` e tira o cartão;
  - nenhum `.aa-alerta` de versão na tela de Reuniões; o item Ajustes do trilho tem o ponto aceso (`#ir-config[data-novidade="true"]`), e Ajustes › Geral mostra o aviso (já mostra hoje);
  - busca e os três filtros (Cliente, Data, Estado) numa linha só em 945 px (mesmo `top` ± 4 px);
  - a meta de uma linha com ata e pendências diz "N itens na ata", nunca "pendência(s)".
- [ ] **Step 4: implementar**: o cartão (rótulo "Briefing pronto · <quando>", título, chips, "Abrir o briefing" primário, ✕); o ponto do Ajustes no `trilho.js` a partir do `pedir("atualizacao")` (aceso quando `atualizacao.nova` e a chave `avisar_de_atualizacao` não está desligada; apaga ao abrir Ajustes › Geral), com `aria-label` "Ajustes — saiu versão nova"; tirar o `avisarDeVersaoNova` de Reuniões; os filtros compactos numa linha; "itens na ata" no `metaDe` e no painel (D2: "pendência" fica só para o projeto).
- [ ] **Step 5:** as quatro provas e `node --test tools/web` verdes; fotos 945×610 da lista com o cartão.
- [ ] **Step 6:** commit `feat(reunioes): o briefing da véspera num cartão, e a versão nova vira um ponto em Ajustes`.
