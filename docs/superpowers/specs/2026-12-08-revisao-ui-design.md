# A revisão da interface de dezembro

Aberto em 08/12/2026. **Estado: desenho para aprovação.** O que está aqui foi
escolhido pelo dono, prancha a prancha, no canvas da revisão
(<https://claude.ai/artifact/MMxQPmHp6tM1EUWAvm9TNN>, comentários de 08/12). O
que não foi escolhido por ele vai marcado como *(decisão minha)*: ele pediu, em
08/12, que eu seguisse as minhas recomendações nas perguntas que ficaram
abertas.

---

## 1. De onde se parte

Em 03/12 o dono pediu uma revisão completa da UI. A revisão foi feita sobre o
**ramo instalado**, `envio-e-compartilhamento`: a pilha da rastreabilidade
(`ata-conferida` → `pendencias-do-projeto` → `briefing-da-reuniao` →
`envio-e-compartilhamento`), 53 commits à frente da main e sem PR. A conferência
da ata, a página do projeto e o briefing **só existem nessa pilha**.

O achado central é de medida, não de gosto. A janela abre com 1200×800 px
físicos (`JanelaDoApp.cs`), o que dá **~945×610 px CSS num notebook a 125%**, e
os cortes de 960 e 1100 px do `app.css` caem dentro dela:

- **o Gravador gravando** vira uma coluna só, e as notas ficam abaixo de uma
  legenda de 60vh, fora da tela;
- **a reunião aberta** gasta a altura com título em duas linhas, a linha do
  vínculo, a fileira de botões e as abas. Sobram **~210 px de conteúdo**;
- **Ajustes** perde ~230 px para a coluna de seções, e Clientes empilha a lista
  em cima do detalhe;
- **a conferência** mostra um item e meio por tela, e cada item carrega a fala,
  o Ouvir, a ligação sugerida e quatro botões.

Além disso há 14 consertos pequenos, sem decisão de desenho (§5.1).

## 2. O que muda, em uma frase

**A janela padrão volta a caber: o Gravador põe as notas em primeiro, a reunião
aberta ganha um cabeçalho de uma linha, a conferência passa um item por vez, a
lista de Reuniões fica enxuta com o briefing da véspera em destaque, e Projetos
vira um painel cujas linhas abrem o projeto inteiro numa página.**

## 3. Objetivos, e o que fica de fora

**Objetivos**

- tudo o que se usa durante e logo depois da reunião cabe em 945×610 sem rolar
  para achar o principal;
- o botão principal de cada tela é o **próximo passo** (gravar → transcrever →
  gerar a ata → conferir → enviar), e as ações raras ou perigosas vão para um ⋯;
- o projeto é um lugar só: o que está aberto, o histórico e os parâmetros dele
  na mesma página;
- o Capturar tela sai da janela da reunião sempre que o app souber qual é ela,
  e não só quando a gravação de tela estiver ligada.

**Fora**

- o mini-gravador flutuante por cima da chamada (1C) vai para o backlog
  (§7, D3);
- as opções de tela larga (2B, 3C) ficam no canvas. Nenhuma foi escolhida;
- nada de gravação, captura de áudio, deriva ou mute muda. O "O que não se
  reabre" do `CLAUDE.md` vale inteiro. A captura de **tela** muda (§5.3), e só
  na escolha da janela;
- qualidade de transcrição, de diarização e de ata, que estão fora do backlog
  por decisão do dono.

**Antiobjetivos**: seria um fracasso, mesmo funcionando,

- se a conferência ficar mais lenta que hoje. A meta do passo 1 continua sendo
  5 min com a reunião fresca;
- se o print sair de uma reunião errada (a outra aba, a chamada de ontem) em
  silêncio. Na dúvida, vale o monitor em foco, como hoje;
- se mover os parâmetros para o projeto fizer alguém perder um ajuste que tinha
  (vocabulário, tipo de ata) ou deixar dois lugares para editar a mesma coisa.

## 4. Abordagens

A forma de construir foi decidida na conversa de 08/12. Ficaram três caminhos:

1. **Tudo de uma vez, um agente por prancha, em paralelo.** É o mais rápido no
   papel, mas as seis opções mexem nos mesmos arquivos (`app.css`, o cabeçalho,
   `reuniao.js`, `conferencia.js`, `clientes.js`), e a junção no fim seria
   manual.
2. **Começar a construir já, na ordem do canvas.** Havia quatro decisões
   abertas que mudavam o que se constrói (§7).
3. **Um desenho só, e depois três ondas, cada uma com o seu plano.**
   *Escolhida pelo dono em 08/12.* A onda 1 é em sequência e cria a base
   comum. A onda 2 tem três frentes que não dividem arquivo e por isso vão em
   paralelo. A onda 3 vem depois da D1. Ao fim de cada onda há instalação e o
   percurso do dono no acervo real.

## 5. O desenho, por prancha

As fotos de hoje e as maquetes estão no canvas. Os números de pixel abaixo são
de 945×610, que é a janela que se tem de provar.

### 5.1 Consertos rápidos (onda 1)

Os 14 do canvas, com o destino de cada um:

| # | O conserto | Onde |
|---|---|---|
| 1 | Tirar o `select.aa-entrada { appearance: auto }` global (`app.css` ~661), que dá duas setas. Os locais de Ajustes e Clientes ficam inúteis e saem junto | `app.css` |
| 2 | "Apagar gravação" sai da busca da Transcrição e do lado do Transcrever no preparo, e vai para o ⋯ da reunião | **absorvido pela 2A** (§5.2), e no preparo para um ⋯ próprio |
| 3 | No painel da lista, quando o próximo passo é transcrever, só um botão (hoje "Transcrever" e "Abrir" chamam o mesmo `abrirGravacao`) | `reunioes.js` |
| 4 | "Última gravação" do Gravador escolhe a mais recente **com data**, e não a primeira da ordem do núcleo, que é uma importada sem data | `gravador.js`, `desenharUltima` |
| 5 | Avisos no topo de Reuniões: o de versão sai da lista e vira um ponto em Ajustes, no trilho; o do briefing vira o cartão da 4A | **absorvido pela 4A** (§5.5) |
| 6 | Tirar a nota de obra de Vozes (`vozes.js` ~154) e pôr uma linha sobre o que "boa" e "pouca voz" querem dizer | `vozes.js` |
| 7 | A dica "Clique num trecho para ouvir · duplo clique para corrigir" só na aba Transcrição | `reuniao.js` |
| 8 | O seletor de tipo da aba Ata deixa de parecer o rótulo da ata exibida: com ata, o campo se chama **"Para a próxima geração"**. O `ata.json` não guarda com que tipo a ata foi escrita, e por isso mostrar o tipo dela não é possível sem mudar o núcleo *(decisão minha, a mais barata das duas do canvas)* | `atas.js`, `montarAta` |
| 9 | Na aba Notas, os momentos ao lado do campo, e não abaixo das 18 linhas | `notas.js`, `app.css` |
| 10 | Tirar os números que não dizem nada: o número de trechos na aba Transcrição, "14 linhas" na ata, "52min 00s" (vira "52 min") e "sem cliente" na meta da linha (some) | vários |
| 11 | Nomes internos: formato da ata "De hoje" vira "Clássico"; "community-1" no seletor de falantes vira o nome do modelo | `configuracoes.js`, `modelos-de-ata.js` |
| 12 | Semana: o painel flutuante não cobre a busca e os filtros, e os botões da barra ficam de um tamanho só | `reunioes.js`, `app.css` |
| 13 | Um só jeito de voltar, na barra: o "← Projetos" de dentro do conteúdo sobe para onde está o "← Reuniões" | `projetos.js` |
| 14 | O Exportar deixa de ter os campos Cliente e Projeto, que hoje escrevem `dados.client/project` na transcrição e não o vínculo da reunião | **absorvido pela 2A**: o vínculo ganha o chip |

**O 14 tem uma consequência de dados** *(decisão minha)*: projetos já
exportados com `dados.client` diferente do vínculo continuam como estão, e
nenhuma migração os reescreve. Quem lê o vínculo (lista, Projetos) já lê o
lugar certo.

### 5.2 A reunião aberta: cabeçalho de uma linha (2A, onda 1)

Escolhida como estava na prancha. Ela é a base comum das outras: o padrão
"título + chip + próximo passo + ⋯" é reaproveitado na conferência e na página
do projeto.

- **Uma linha de cabeçalho**: título com reticências; data, duração e
  convidados numa meta curta; o vínculo **cliente › projeto** vira um chip que
  abre "Mudar cliente e projeto".
- **O botão principal é o próximo passo** da reunião: Gerar a ata, Refazer a
  ata (quando está desatualizada), Conferir a ata, Abrir no e-mail (conferida),
  e Copiar a ata, que é o passo da ata pronta que não tem conferência
  *(decisão minha)*. Ele segue a ordem do `proximoPasso` do painel da lista
  (`reunioes-regras.js`), para os dois nunca discordarem, e só difere onde a
  lista leva para dentro da reunião ("Abrir a ata") e a reunião já está nela.
  O botão faz o que o botão da própria aba faria: mostrar a Ata e acionar o
  Gerar dela, ou o Abrir no e-mail da conferência. Não há uma segunda
  implementação.
- **O ⋯** leva Exportar a transcrição…, Abrir o projeto, Mudar cliente e
  projeto…, Transcrever de novo e Apagar gravação… (este por último, separado
  por um filete).
- **As abas sobem para a barra**, com selos que dizem algo: "Ata · 3 pedem
  atenção", "Notas · 2 momentos". Sem número de trechos.
- **Meta: de ~210 para ~400 px de conteúdo** em 945×610. A prova mede isso.

**Custo conhecido**: `reuniao.js`, `revisao.js` (o Apagar sai da busca), e uma
op para mudar o vínculo de uma reunião **já transcrita**. A `salvar-reuniao`
existe; o plano confere se ela serve para depois da transcrição ou se precisa
de irmã.

### 5.3 O Gravador gravando: notas em primeiro (1B, onda 2)

Escolhida pelo dono, no lugar da 1A que eu recomendava.

- **As notas tomam a área principal.** Os momentos marcados ficam numa coluna
  à direita das notas, e "Ctrl+V cola uma imagem · Inserir imagem" fica no pé.
- **A legenda vira uma faixa** com as três últimas falas, logo abaixo do
  relógio; "Ver a legenda ›" abre a legenda inteira ao lado das notas, como
  painel que se fecha. Com a legenda desligada, a faixa não aparece.
- **Uma linha de controle**: relógio, título com o vínculo, os dois medidores
  (mic e reunião) e os botões Marcar momento, Capturar tela, Mutar e Parar.
- Perguntar continua sendo aba das notas, como na maquete.
- **Em qualquer largura**: o corte de 960 px deixa de empilhar a faixa de
  controle e as notas. Abaixo dele a coluna de momentos desce para baixo do
  campo, mas o campo continua em cima.

**Pedido junto, no comentário da 1B: o Capturar tela sai da janela da
reunião sempre.**

Como é hoje (commit `45dc829`, 0.15.1): `Aplicacao.CapturarTela` tenta
`_gravador.AlvoDoPrint`, que só existe quando a **gravação de tela** está
ligada e apontando para a reunião. Sem ela, sai o monitor em foco
(`CapturaDeTela.DoMonitorEmFoco`), sem o próprio PulseMeet.

Como passa a ser:

- **Gravando, com ou sem vídeo, o print procura a reunião pela regra do
  Automático** (`FonteAutomatica.Escolher`): primeiro o que está acontecendo (a
  aba da reunião que a extensão aponta, a janela do Zoom desktop), e a agenda
  só desempata. Achou, copia a janela dela (`CapturaDeTela.DaJanela`). Com a
  gravação de tela ligada, continua valendo o alvo dela, que já é essa
  decisão.
- **Duas reuniões abertas ao mesmo tempo** *(decisão minha, a pergunta do
  comentário)*: vale a que a agenda diz que está sendo gravada; se a agenda não
  disser, vale **a que está na frente**; se nenhuma estiver, o monitor em foco.
  É a mesma ordem da gravação de tela, com a frente no lugar do "fica a que já
  estava" (um print não tem quadro anterior).
- **Teams desktop** *(decisão minha)*: não há detector de janela dele, nem para
  o vídeo. O print continua saindo do monitor em foco. Achar a janela do Teams
  desktop é trabalho novo e fica no backlog, junto da gravação de tela dele.
- **A extensão precisa estar ouvindo**: hoje a porta dela só abre quando o mute
  sincronizado ou a fonte de vídeo pedem (`Gravador.QuerAExtensao`). Passa a
  abrir também durante uma gravação. Sem a extensão instalada, a reunião no
  navegador não é achada e o print sai do monitor, como hoje.
- **Fora de uma gravação**, o atalho continua como está.
- **Na dúvida, o monitor.** Janela minimizada, protegida contra captura ou que
  sumiu entre a escolha e a cópia: monitor em foco, que é o comportamento de
  hoje. O print nunca falha por causa da escolha.

O que se mexe: `App/Aplicacao.cs`, `App/Bandeja/Gravador.cs` e uma função pura
nova ao lado de `FonteAutomatica`, com testes, que decide o alvo do print a
partir de (aba da extensão, Zoom aberto, plataforma da agenda, qual está na
frente). `CapturaDeTela` não muda.

### 5.4 A conferência: um item por vez (3B, onda 2)

Escolhida pelo dono, no lugar da 3A, **com o mapa lateral separado por grupo**.

- **Um cartão grande por item**: tipo (Pendente, Decidido…), "pede atenção"
  quando há, o texto, responsável, lado (Nós | cliente), prazo, e a sugestão de
  prazo quando a fala deu um relativo ("até a próxima semana" → "Pôr 10/12").
- **A prova toca sozinha** ao chegar no item: a fala citada e a seguinte, com
  quem falou e o tempo. Um clique numa fala a toca de novo.
- **Três botões grandes**: Aprovar (Enter), Corrigir (C), Tirar (T); ‹ anterior
  e próximo ›; "Sair da sequência".
- **O mapa à direita**, na ordem: Abertura do e-mail; **Resolvidos "N de M"**;
  **Pendentes "N de M"**; **A confirmar "N de M"**, em que N é quantos já foram
  vistos. Clicar num item do mapa vai a ele. Visto leva ✓.
- **No fim**, os itens do projeto que a ata não citou (o que o passo 2 já
  mostra), e depois "Concluir e abrir no e-mail".
- **O cabeçalho é o da 2A**: "Conferindo a ata · <título>", "item 5 de 7 · 4
  vistos".

**"Sair da sequência"** *(decisão minha)*: volta à aba Ata da reunião, que
mostra a ata e não uma lista de conferência. Não há uma segunda tela de
conferência: a 3B é a conferência. O que estava aprovado fica aprovado.

**Onde cada item cai no mapa**: pelo `tipo` que o passo 1 já grava, e na
ordem dos `GRUPOS` de `conferencia-regras.js` (`resolvido`, `pendente`,
`a_confirmar`). "Visto" é o `visto()` que já existe (`revisao !==
"a_conferir"`); o retirado conta como visto e aparece riscado no mapa *(decisão
minha)*. A ordem de passagem do cartão é a do mapa, de cima para baixo.

### 5.5 Reuniões: a lista acertada, com o briefing em destaque (4A, onda 2)

Escolhida pelo dono, no lugar da 4B, "só com o briefing em destaque".

- **Filtros numa linha** em 945 px: busca flexível e três botões compactos
  (Cliente, Data, Estado), cada um com uma seta só (conserto 1).
- **O aviso de versão sai da lista** e vira um ponto no item Ajustes do trilho,
  com o aviso dentro de Ajustes › Geral.
- **O briefing da véspera vira um cartão em destaque** acima da lista: "Briefing
  pronto · amanhã, 10:00", o título da reunião, e chips com o que está aberto,
  como "1 vencida da Ponte", "2 pendências da Ponte", "2 nossas" e "última
  conferida em 30/11". O botão principal é "Abrir o briefing", e o ✕
  dispensa. Hoje a `BriefingPendente` só traz cliente, projeto, título, início e
  texto. **Ela ganha as contagens**, calculadas no núcleo e não na página.
- **Meta da linha**: "52 min", sem "sem cliente"; e o painel perde o "Abrir"
  quando ele faz o mesmo que o botão principal (conserto 3).

**D2, o que "pendência" quer dizer na lista** *(decisão minha)*: a linha da
reunião conta **itens da ata**, e diz isso: "3 itens na ata", como na maquete.
A palavra **pendência** (e "aberta") fica reservada ao item do projeto, que
atravessa reuniões. Assim a lista de Reuniões e a de Projetos nunca mostram dois
números diferentes com o mesmo nome.

### 5.6 Projetos: o painel, e o projeto inteiro numa página (5A + 5B, onda 3)

Escolhidas como recomendado. **Clicar numa linha da 5A abre a 5B.**

**A lista (5A)**: uma linha por projeto, com cliente, próxima reunião (da
agenda, pelo mesmo casamento de série do briefing), abertas "cliente · nós",
o que pede atenção (vencida, ata a conferir, não transcrita, ata
desatualizada) e a última reunião. Ela é agrupada por urgência:

- **Precisa de você**: vencida, ata a conferir, ou reunião em menos de 24 h;
- **Em dia**;
- **Sem reunião marcada**.

O cabeçalho diz "6 com reunião · 2 precisam de você", e "Abertas" vêm das atas
de formalização conferidas. **Sem agenda conectada** *(decisão minha)*: a
coluna da próxima reunião mostra "—", o critério "menos de 24 h" não conta, e
não há grupo "Sem reunião marcada". O que não se sabe não vira afirmação.

**A página (5B)**: o ← volta para a barra (conserto 13). Ela tem três abas:

- **Visão geral**: o aviso de ata não conferida, com "Conferir agora"; as
  pendentes por lado, com responsável, prazo e quantas vezes foram cobradas;
  "+ Acrescentar fora de reunião"; as decisões vigentes; e a linha do tempo,
  que junta reuniões e marcos. "Preparar o briefing" fica no cabeçalho;
- **Reuniões**: as reuniões do projeto, com o mesmo desenho de linha da lista;
- **Parâmetros**: veja a D1, logo abaixo.

**D1, os parâmetros vão para o projeto** *(decisão minha, que o pedido "com
tudo que ele tem em uma página" sustenta)*: vocabulário, idioma, modelo,
falantes, tipo de ata, tipos de reunião, lembrete do briefing e painel de
pendências passam a ser editados **só** na aba Parâmetros. **Ajustes ›
Clientes** fica com o que é do cliente: a lista de clientes e de projetos,
criar, renomear, juntar e apagar, e cada projeto com "Abrir o projeto ›". Fica
um lugar só para cada coisa. Isso reabre o que a linha 4a do redesenho de
setembro pôs em Ajustes: o editor de parâmetros do projeto. A D-C, que só
nomeia as seções, fica de pé. A 4a é revogada nesse ponto e registrada na linha
dela.

**Projeto sem reunião ainda** *(decisão minha)*: criado em Ajustes › Clientes,
ele aparece em Projetos no grupo "Sem reunião marcada", e a página dele abre
direto em Parâmetros.

### 5.7 Ajustes: seções no topo em janela estreita (6A, onda 3)

Escolhida como recomendado ("sobra mais espaço").

- **Abaixo de 1100 px**, a coluna de seções vira uma barra de abas sob o
  título, e o conteúdo ganha ~230 px. A versão do app fica no pé da barra.
- **Clientes**, que com a D1 encolhe para a lista e os projetos, fica com lista
  e detalhe lado a lado de novo. Renomear, Juntar e Apagar do projeto vão para
  o ⋯ dele, como já é o do cliente.
- **A grade de seletores em duas colunas** do canvas passa para a aba
  Parâmetros da 5B, que é onde os seletores vão morar. Os rótulos ficam
  inteiros, sem "Formaliza" nem "Sem lemb".

## 6. Ondas, ramos e provas

| Onda | O que | Como | Arquivos que dividem |
|---|---|---|---|
| 1 | Consertos rápidos (§5.1), depois a 2A (§5.2) | em sequência, um ramo | `app.css`, `reuniao.js`, `revisao.js`, `reunioes.js` |
| 2 | 1B + captura (§5.3) · 3B (§5.4) · 4A (§5.5) | três ramos sobre a onda 1, em paralelo | 1B: `gravador.js`, `aovivo.js`, `notas.js`, C#. 3B: `conferencia.js`. 4A: `reunioes.js`, `Ponte.cs` (briefing). O `app.css` é dividido por seções com comentário de cabeça, para a junção não conflitar |
| 3 | 5A + 5B + D1, e a 6A | um ramo, depois da onda 2 | `projetos.js`, `clientes.js`, `projeto-regras.js`, `configuracoes.js` |

**Base** *(decisão minha, aceita pelo dono em 08/12)*: tudo nasce sobre
`envio-e-compartilhamento`, no ramo `revisao-ui` (worktree `../mt-revisao-ui`),
e a pilha da rastreabilidade vai para a main num PR próprio, com o merge do
dono. Se a pilha entrar na main antes, os ramos da revisão rebaseiam sem
conflito, porque só acrescentam por cima dela.

**Cada frente termina com**:

- os testes: `dotnet test` (para o C# da captura e do briefing) e
  `node --test tools/web` (as regras puras);
- uma prova no Chromium com a ponte falsa, `tools/provar_*.py`, **em 945×610**,
  com fotos antes e depois. A prova da 2A mede a altura do conteúdo, e a da 3B
  passa uma ata de sete itens só com o teclado;
- revisão de código antes da junção.

**Ao fim de cada onda**: um ramo de ensaio com tudo junto, `tools/publicar.sh`
com o app fechado pela bandeja, e o percurso do dono no acervo real antes de a
onda seguinte começar.

**As regras de sempre**: CSP `style-src 'self'` (nada de `style=`); nada de
`innerHTML` com texto do disco ou do modelo; só tokens do AA Design System no
`app.css`; o `data-tema="claro"` do `index.html` não se toca.

## 7. As perguntas abertas e como ficaram

| | A pergunta | Como ficou |
|---|---|---|
| Base | Integrar a pilha na main antes, ou empilhar mais um ramo? | Os dois: a revisão empilha agora, e a pilha vai num PR para o dono (§6) |
| D1 | Os parâmetros do projeto vão para a página do projeto? | Sim. Ajustes › Clientes fica com a lista e a administração (§5.6) |
| Captura | Duas reuniões, ou Teams desktop sem vídeo? | A da agenda, depois a da frente, depois o monitor; Teams desktop segue no monitor (§5.3) |
| D2 | "Pendência" na lista de Reuniões | A linha conta "itens na ata"; "pendência" é só do projeto (§5.5) |
| D3 | O mini-gravador (1C) | Para o backlog, como `UI-15`, no tema 1 |

## 8. O que fica para quem constrói

- os nomes das ops novas da ponte (vínculo de reunião transcrita, painel de
  projetos, contagens do briefing) e a forma das respostas;
- a migração do que hoje Ajustes › Clientes edita para a aba Parâmetros, sem
  mudar onde os dados moram em disco: muda a tela, não o arquivo;
- a ordem dos itens no ⋯ além do "Apagar por último";
- o texto exato dos selos e das metas, desde que siga o §5 e o conserto 10;
- em que seção do `app.css` cada regra nova mora.
