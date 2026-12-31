# PulseMeet no Mac

**Estado em 30/12/2026: escrito e provado até onde o Linux alcança. Nunca rodou
num Mac.** A seção "A primeira prova" é o que falta.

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
próxima vez ser mais rápida, e pode ser apagado. O segredo do Google não está no repositório, que é público: para ter a
agenda, copie o `google_client_secret.json` para `~/.meeting-recorder/` no Mac
antes de rodar.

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

| Prova | O que cobre |
|---|---|
| `python3 tools/provar_nucleo_mac.py` | o núcleo inteiro com uma casca de mentira: página, ponte, gravação, faixa que cai, casca que morre, `--mcp`. Com `NUCLEO=<binário>`, prova o publicado e aparado |
| `mac/Testes/provar.sh` | o `Canal.swift` e o `Arquivos.swift` de verdade contra o núcleo de verdade |
| `Tests/MacTests.cs` | paridade dos recursos da página, extração do pacote de ata, faixa mutada |
| `.github/workflows/mac.yml` | compila e abre o app num Mac do GitHub |

Os pacotes de `mac/pacotes.txt` são mais novos que os do Windows. Num minuto de
reunião real, a separação de falantes saiu idêntica nos dois conjuntos, com o
community-1 e com o Nemotron-3. A interface foi aberta no WebKit 27.2 para Linux
com o adaptador da casca, sem erro de JavaScript.

**Nada disso prova** a captura de áudio, as permissões, o Metal nem a memória.

## A primeira prova

Na ordem, porque cada uma depende da anterior:

1. `bash instalar.command` termina, e a janela abre;
2. as duas permissões aparecem, são dadas, e o app é reaberto;
3. **gravar um minuto** com um vídeo tocando e falando por cima: as duas faixas
   têm som, e tocam na conferência, inclusive pulando para o meio;
4. tirar o fone no meio de uma gravação: ela continua no microfone do Mac;
5. baixar o Parakeet e transcrever: o Diagnóstico tem de dizer Metal, e o tempo
   vai para a tabela abaixo;
6. gerar uma ata, com o navegador fechado. É onde os 8 GB apertam.

| Medida | M1, 8 GB |
|---|---|
| Transcrição, × o tempo real | |
| Separação de falantes, × o tempo real | |
| Ata de uma hora | |
| Pico de memória | |

O registro fica no `registro.log`, na mesma pasta de dados do Windows
(`~/.meeting-transcription`), e a tela de Diagnóstico o copia.
