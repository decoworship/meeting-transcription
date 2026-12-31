# PulseMeet no Mac

**Estado em 31/12/2026: instala, abre, grava, transcreve e escreve a ata nos Macs
do GitHub, M1 virtuais com o macOS 15 e o 26.** Falta o Mac de uma pessoa: a seção
"O que só um Mac de verdade prova" diz o quê.

Alvo: Mac com chip Apple e macOS 13.4 ou mais novo. A máquina de referência é um
M1 com 8 GB.

## Como é por dentro

```
PulseMeet.app
  MacOS/PulseMeet                    a casca, em Swift (mac/Sources)
                                     janela (WKWebView), barra de menus,
                                     microfone, áudio do sistema, permissões
        │  stdin/stdout, quadros binários
  Resources/nucleo/PulseMeetNucleo   o núcleo, em C# (app-net/AppMac)
                                     o Ponte, o Gravador e o pipeline do Windows
        │  stdin/stdout, JSON por linha (docs/SIDECAR.md)
~/Library/Application Support/PulseMeet/motores
                                     o Python e os mesmos sidecars
```

**Por que duas linguagens.** A captura do áudio do sistema só existe em API da
Apple, e o .NET para macOS (`net8.0-macos`) só compila num Mac com Xcode. Com o
núcleo em `net8.0` puro, tudo menos a casca compila, publica e se testa daqui.

**Por que os motores ficam fora do `.app`.** Escrever dentro dele invalida a
assinatura, e trocar o app apagaria os modelos baixados.

**O áudio.** A casca só entrega blocos de float32 a 48 kHz. A âncora no relógio,
o reamostrador, o preenchimento dos buracos e o mudo que escreve silêncio são os
mesmos do Windows, chamados pela `Gravacao/FaixaRecebida.cs`. Se o microfone
some no meio da reunião, a captura segue no padrão do sistema.

**Áudio atrasado não é áudio que faltou.** Com o Mac ocupado, os blocos demoram a
atravessar o pipe e chegam juntos. A primeira versão tomava o atraso por falta:
punha silêncio no meio da palavra e descartava a fala seguinte. Na máquina do
GitHub, com a legenda ligada, foram mil correções em 76 s; com o app sozinho, 13 em
20 minutos. Agora vale o menor atraso do último segundo, porque um bloco pode
chegar tarde, mas nunca cedo, e nos mesmos 20 minutos sobrou uma: a da partida.

**A faixa que para sem avisar é reaberta** (`Vigia.swift`). Do ScreenCaptureKit há
relato de parar em silêncio depois de 10 a 15 minutos
([fórum da Apple](https://developer.apple.com/forums/thread/822439)), e a voz dos
outros sumiria do resto da reunião. Uma captura viva entrega blocos mesmo em
silêncio; a que passa 5 s sem entregar, a casca fecha e abre de novo, e segue
tentando. Fechar vem antes: aberta ao lado da velha depois de o serviço de som do
macOS cair, a nova só entregava silêncio.

**Sem tela acesa não há som do sistema.** O ScreenCaptureKit captura a partir de
uma tela, e com ela apagada para. Por isso o app a mantém acesa enquanto grava.
Se a pessoa a apagar ou bloquear o Mac, a voz dos outros falta até ela acender; o
microfone segue. A saída é a captura só de áudio do Core Audio (macOS 14.4 em
diante), que também dispensaria a permissão de gravar a tela e o aviso mensal do
macOS 15.

**Se a casca morrer, a gravação se salva.** O pipe fecha, e o núcleo encerra os
WAV e escreve o `meta.json` antes de sair.

O protocolo está documentado em `app-net/AppMac/Hospedeiro.cs`.

## O que muda em relação ao Windows

| | Windows | Mac |
|---|---|---|
| Transcrição padrão | Large v3 (CUDA) | Parakeet Ultra (Metal) |
| Whisper (faster-whisper) | CUDA | só processador, e por isso bloqueado sem a chave de permitir CPU |
| Legenda ao vivo | CUDA | Metal |
| Separador de falantes padrão | community-1 | nemotron-3 |
| Separação de falantes | CUDA | processador; CoreML com `PULSEMEET_COREML=1`, sem medição |
| Ata | llama.cpp CUDA | llama.cpp Metal, a mesma versão |

**Por que o nemotron-3 é o padrão aqui.** No processador, 24 s de conversa
levaram 50,6 s com o community-1 e 3,3 s com ele: uma reunião de uma hora
passaria das duas horas só separando falantes. Ele também foi o melhor nas
quatro reuniões medidas ([NEMOTRON-DIARIZACAO.md](NEMOTRON-DIARIZACAO.md)), e o
teto de 8 vozes além da sua cobre quase todo o acervo. Um projeto que veio do
Windows com o community-1 escolhido continua com ele, e fica lento.

**Fora desta versão:** vídeo da tela (GRA-5), atalho de teclado global, iniciar
com o sistema e o aviso de versão nova apontando para o pacote do Mac.

## Empacotar e instalar

**Do GitHub, direto no Mac:**

```bash
git clone -b app-para-mac https://github.com/decoworship/meeting-transcription.git
bash meeting-transcription/mac/instalar_do_github.sh
```

Ele baixa o .NET e o uv para dentro de `dist/mac/ferramentas`, busca só os
modelos (~250 MB) no pacote de motores já publicado nos releases, monta e
instala. Atualizar é `git pull` e o mesmo comando; `dist/mac` só serve para a
próxima vez ser mais rápida, e pode ser apagado. O segredo do Google não está no
repositório, que é público: para ter a agenda, copie o `google_client_secret.json`
para `~/.meeting-recorder/` no Mac antes de rodar.

**Do pacote montado no WSL:**

```bash
tools/empacotar_mac.sh      # no WSL: dist/mac/PulseMeet-<versão>-mac.tar.gz
```

No Mac, extrair e rodar `bash instalar.command`. Ele compila a casca ali, porque
o SDK do macOS só existe num Mac, e porque um app montado na própria máquina
dispensa a autenticação paga da Apple. Exige as Ferramentas de Linha de Comando
(grátis; o macOS oferece sozinho).

**As permissões se perdem a cada atualização** com a assinatura padrão, que é
local. O instalador as zera para o macOS perguntar de novo, em vez de mostrar
ligada uma permissão que não vale. Com um certificado nas Chaves,
`PULSEMEET_ASSINATURA="nome"` resolve.

**O pacote leva o segredo do Google**, como o `.exe` do Windows.

## O que está provado, e como

O `.github/workflows/mac.yml` roda tudo a cada envio, num Mac que instala o app
como quem clonou o repositório.

| Prova | O que cobre |
|---|---|
| `mac/Testes/captura_real.py` | grava com o app instalado, pelos cliques no ícone da barra de menus: as duas faixas, o alinhamento, o volume, o mudo, o processador tomado por outros programas, a saída de som que muda no meio, o serviço de som que cai, a captura do macOS que trava e morre, a tela que apaga; e, com `--longa`, vinte minutos sem ninguém mexer no Mac, com a memória acompanhada. Só na máquina do GitHub, porque mexe nas permissões do macOS |
| `mac/Testes/ponta_a_ponta.py` | legenda ao vivo, transcrição, os dois separadores de falantes e uma ata, com os motores instalados e a voz do `say` |
| `mac/Testes/provar.sh` | o canal, os arquivos e o vigia da casca contra o núcleo; com uma pasta para as fotos, também a interface no WebKit do Mac: tocar, pular, copiar e percorrer as telas |
| `python3 tools/provar_nucleo_mac.py` | o núcleo com uma casca de mentira: página, ponte, gravação, faixa que cai, casca que morre, `--mcp`. Roda também no Linux |
| `Tests/MacTests.cs` | paridade dos recursos da página, extração do pacote de ata; na faixa, o bloco atrasado, o áudio que faltou, a deriva da placa, o mudo, a queda e a volta |

Os pacotes de `mac/pacotes.txt` são mais novos que os do Windows. Num minuto de
reunião real, a separação de falantes saiu idêntica nos dois conjuntos, com o
community-1 e com o Nemotron-3.

## Medidas

No M1 virtual do GitHub (macOS 26, 7 GB), em 30 e 31/12/2026, com 76 s de conversa em
duas vozes sintéticas:

| | |
|---|---|
| Transcrição (Parakeet Ultra, Metal) | 16 a 29 s |
| Separação com o Nemotron-3 (processador) | 8 s |
| Separação com o community-1 (processador) | 182 s |
| Memória dos motores, no pico | 1,6 GB com o Nemotron-3; 3,0 GB com o community-1 |
| Legenda ao vivo (processador, 2 threads) | acompanha a fala; no Metal de lá, metade da velocidade dela |
| Ata de quatro falas (Qwen3 4B, só no processador) | 2 a 6 min, conforme a máquina do dia |
| Vinte minutos gravando | a memória não cresce, pelo Monitor de Atividade: 25 MB na janela, 32 a 42 no núcleo, e a página oscila entre 50 e 72 |

**A placa de lá é virtual, e não tem as instruções de matriz que o Metal usa num
M1 de verdade.** Cada multiplicação de matriz volta para o processador, e nenhum
destes tempos vale para o Mac de uma pessoa. No Metal de lá a mesma ata levou 10
minutos numa rodada e passou de 25 em outra; por isso a legenda e a ata, na prova,
rodam só no processador. No Metal a ata ocupou 3,0 GB no pico.

O texto vale: 116 das 119 palavras na transcrição, com os dois separadores, e 110 na
legenda, com cada fala na pessoa certa. Na legenda eram 73 antes do `VIVO-9`
([BACKLOG.md](BACKLOG.md)).

## O que só um Mac de verdade prova

1. as permissões dadas por uma pessoa: o app pede as duas ao abrir, e a de
   gravação de tela só vale depois de reabrir;
2. **gravar um minuto** falando por cima de um vídeo, com o microfone e o fone
   de verdade, e tirar o fone no meio;
3. **uma reunião longa.** Há quem relate, no ScreenCaptureKit, o som que some
   depois de uns 10 minutos com a captura ainda rodando
   ([OBS](https://obsproject.com/forum/threads/macos-screen-capture-audio-stops-after-10-minutes-of-recording.196331/)):
   se vierem blocos de silêncio em vez de nenhum, o vigia não percebe;
4. a velocidade, da legenda principalmente;
5. gerar uma ata no Metal com o navegador aberto, que é onde os 8 GB apertam.

O registro fica no `registro.log`, na mesma pasta de dados do Windows
(`~/.meeting-transcription`), e a tela de Diagnóstico o copia.
