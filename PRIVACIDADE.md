# Política de privacidade do PulseMeet

*English version: [Privacy policy](#privacy-policy).*

**Última atualização:** 3 de dezembro de 2026.
**Vale para:** o PulseMeet 0.15.2 e as versões seguintes, até que este documento
diga outra coisa.

O PulseMeet é um aplicativo para Windows que grava reuniões, transcreve o que foi
dito, separa quem falou e escreve a ata. É software livre, sob a
[licença MIT](LICENSE), publicado por **decoworship** em
<https://github.com/decoworship/meeting-transcription>.

## Em resumo

- **Tudo roda no seu computador.** A gravação, a transcrição, a separação de
  falantes, o reconhecimento de vozes e a ata são feitos na sua máquina, por
  modelos que ficam nela.
- **O desenvolvedor não recebe nenhum dado seu.** O PulseMeet não tem conta,
  servidor, telemetria, análise de uso nem relatório de falhas. Nenhuma
  gravação, transcrição, ata, nota ou voz é enviada ao desenvolvedor.
- **Pouca coisa sai do computador, e está tudo na seção 5:** os downloads (dos
  motores e dos modelos), o aviso de versão nova, que pode ser desligado, e duas
  integrações opcionais que só você liga, o Google Calendar e o Claude Desktop.
- **O que o app guarda fica até você apagar**, inclusive depois de desinstalar.
  A seção 6 diz onde está cada coisa e como apagar.

## 1. O que o PulseMeet acessa

| o quê | quando | para quê |
|---|---|---|
| **Microfone** e **áudio que sai do computador** | Só enquanto você grava. A gravação começa apenas quando você manda (na janela, no ícone da bandeja ou no menu dele) e para quando você manda parar. | Gravar a reunião em duas faixas: a sua voz e a dos outros participantes. |
| **Tela ou janela da reunião** (opcional) | Só se você escolher uma tela em Ajustes › Gravador › Tela em vídeo. Vem desligado. | Gravar a reunião em vídeo, sem som, junto com o áudio. |
| **Prints da reunião** (opcional) | Quando você aperta o atalho ou o botão de print, ou cola uma imagem nas notas. | Guardar a imagem junto das notas. Se você pedir, o app lê na imagem os nomes dos participantes e os sugere. Você confirma, e a leitura roda no seu computador. |
| **Google Calendar** (opcional) | Só depois que você conecta a sua conta em Ajustes › Gravador. O acesso é somente leitura. | Mostrar a agenda do dia e identificar a reunião que você grava, pelo título, horário, participantes (nome e e-mail), organizador e link da reunião. |
| **Páginas do Google Meet, do Microsoft Teams e do Zoom no navegador** (opcional) | Só se você instalar a extensão de navegador que vem com o app. | Sincronizar o mute do navegador com o da gravação e dizer ao app qual janela é a da reunião. A extensão lê o estado do botão de microfone e o título da aba, e só fala com o PulseMeet no seu próprio computador (endereço 127.0.0.1). |
| **Microsoft Teams instalado** (opcional) | Só se você ligar a sincronia do mute com o Teams desktop. | O mesmo sincronismo de mute, pela interface local que o próprio Teams oferece. Nada sai do computador. |

## 2. O que o PulseMeet guarda, e onde

Tudo fica em arquivos comuns no seu computador:

| onde | o quê |
|---|---|
| `Documentos\MeetingRecordings\`, ou a pasta que você escolher em Ajustes, com uma pasta por reunião | O áudio das duas faixas (`mic.wav` e `system.wav`). A data, a duração e os dispositivos de áudio (`meta.json`), e, com a agenda conectada, também o título, o horário, o organizador e os nomes e e-mails dos participantes. A transcrição com os falantes (`transcricao.json`), a ata (`ata.md`, `ata.json`), as suas notas e os prints (`notas.md`, `capturas\`), o vídeo, se você gravou a tela (`tela.mp4`), e a legenda ao vivo, se você a ligou (`legenda.json`). |
| `%USERPROFILE%\.meeting-transcription\` | Os seus ajustes (`app.json`), entre eles o seu nome e os domínios de e-mail da sua organização, se você os preencheu. Os clientes e projetos que você cadastrou, com o vocabulário de cada um (`projects.json`). As vozes aprendidas (`vozes\`, ver a seção 3). Um registro técnico de eventos e erros (`registro.log`), que pode conter nomes de arquivos e de pessoas. Arquivos pequenos de estado. |
| `%USERPROFILE%\.meeting-recorder\` | Os ajustes do gravador (`settings.json`): dispositivos, tela escolhida e, se você ligou a sincronia com o Teams desktop, o código de pareamento dele. Com a agenda conectada, também a autorização do Google (`google_token.json`), o e-mail da conta (`google_account.json`) e a lista de eventos já consultados. |
| `%LOCALAPPDATA%\MeetingApp\webview\` | Dados internos da janela do app, como cache. |
| `%USERPROFILE%\.cache\huggingface\` | Os modelos de transcrição baixados. Não contêm dados seus. |
| `%LOCALAPPDATA%\Programs\MeetingApp\` | O app, os motores e os modelos de ata. Não contêm dados seus. |

O que você exporta (TXT, SRT, VTT, DOCX ou a ata) vai também para a pasta que
você escolher.

**Segurança.** Os arquivos não têm criptografia própria: quem os protege são as
permissões da sua conta do Windows. A autorização do Google também fica em texto
simples. Se o computador é compartilhado ou pode ser perdido, ligue a
criptografia de disco do Windows (BitLocker ou Criptografia de Dispositivo).
O que o PulseMeet abre para conversar com outros programas, como a extensão do
navegador e o Claude Desktop, só aceita conexões do próprio computador.

## 3. As vozes aprendidas

Quando você dá nome a um falante numa transcrição, o PulseMeet guarda amostras da
voz dessa pessoa, para reconhecê-la sozinho nas reuniões seguintes. Cada amostra
tem duas partes:

- um vetor numérico calculado a partir da voz, ou seja, uma impressão vocal;
- um trecho de poucos segundos do áudio original, que existe para você poder
  ouvir a amostra e julgar se ela está certa.

As amostras ficam em `%USERPROFILE%\.meeting-transcription\vozes\` e não saem do
computador. **Nada é aprendido sem que você dê nome a alguém.**

Em Ajustes › Vozes você vê quem o app conhece, ouve cada amostra, e apaga uma
amostra ou a pessoa inteira. Apagar remove também os trechos de áudio.

A impressão vocal pode ser considerada dado biométrico, que leis como a LGPD, no
Brasil, e o GDPR, na Europa, tratam como dado sensível. Veja a seção 7.

## 4. Para que os dados são usados

Só para as funções que você usa: gravar, transcrever, separar e reconhecer quem
falou, escrever a ata, buscar nas reuniões e mostrar tudo isso na tela.

Os nomes dos participantes que vêm da agenda entram como vocabulário da
transcrição. Os domínios de e-mail ajudam a ata a distinguir a sua equipe dos
convidados.

O desenvolvedor não vende, não compartilha e não usa os seus dados para
publicidade, para traçar perfil de ninguém ou para treinar modelos. Ele não tem
como fazer nada disso, porque não recebe os dados.

## 5. O que sai do seu computador

| para onde | quando | o que vai |
|---|---|---|
| **GitHub** (`github.com` e os domínios de download dele) | Ao instalar: o instalador baixa os motores do app (cerca de 1,8 GB, que ocupam cerca de 4,1 GB em disco). Ele baixa de novo só quando uma versão nova traz motores novos. Também quando você baixa o motor de ata em Ajustes › Modelos (641 MB). | Pedidos de download comuns. |
| **GitHub** (`raw.githubusercontent.com`) | Quando você abre a lista de reuniões ou os Ajustes, para avisar de versão nova. Vem ligado. Para desligar, use Ajustes › Geral › Avisar de versão nova. | O pedido de um arquivo público, sem nenhum parâmetro: não vai identificador nem a versão instalada. |
| **Hugging Face** (`huggingface.co` e os domínios de download dele) | Quando você baixa um modelo em Ajustes › Modelos, ou liga uma função que precisa de um, como a legenda ao vivo. O modelo de transcrição tem 3,1 GB; o de ata, 2,5 GB. | Pedidos de download comuns. |
| **Google** (`accounts.google.com`, `oauth2.googleapis.com`, `www.googleapis.com`) | Só se você conectar a agenda. | A autorização da sua conta e as consultas aos eventos da sua agenda principal. Nada da reunião (áudio, transcrição, ata) vai para o Google. |
| **Anthropic, pelo Claude Desktop** | Só se você conectar o Claude em Ajustes › Geral › Claude Desktop, e só o que o Claude ler a seu pedido. | O PulseMeet não envia nada por conta própria: ele responde ao Claude Desktop dentro do seu computador. Mas o que o Claude lê (uma ata, uma transcrição, as notas, os trechos de uma busca) entra na sua conversa com o Claude, que roda nos servidores da Anthropic e segue a política de privacidade dela. |
| **Microsoft** | Se o Windows não tiver o WebView2, o componente da Microsoft que desenha a janela do app, o instalador roda o instalador oficial dele. | O que o WebView2 envia à Microsoft, segundo as regras da Microsoft. |

Em qualquer download, o servidor vê o que vê em qualquer visita a um site: o seu
endereço IP e os dados técnicos do pedido. Dos downloads no GitHub, o
desenvolvedor vê só quantas vezes cada arquivo foi baixado, e não por quem.

**O PulseMeet não tem telemetria.** As bibliotecas que a teriam por conta
própria, como o pyannote, rodam com ela desligada. A janela do app só carrega
arquivos do próprio app.

**Exportar não é enviar.** Quando você exporta uma transcrição ou uma ata, o app
grava o arquivo na pasta que você escolheu. Se essa pasta é sincronizada com a
nuvem (OneDrive, Google Drive, Dropbox), quem envia o arquivo é o serviço de
sincronização, sob as regras dele.

As políticas de privacidade desses serviços:
[GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement),
[Hugging Face](https://huggingface.co/privacy),
[Google](https://policies.google.com/privacy),
[Anthropic](https://www.anthropic.com/legal/privacy),
[Microsoft](https://privacy.microsoft.com/privacystatement).

## 6. Quanto tempo os dados ficam, e como apagar

Os dados ficam no seu computador até você apagá-los. O app não apaga nada
sozinho.

Dentro do app:

- **Uma gravação:** apagar na lista de gravações remove a pasta inteira da
  reunião (áudio, vídeo, transcrição, ata, notas e prints). Ela **não vai para a
  Lixeira**, e não há como desfazer.
- **Uma voz:** em Ajustes › Vozes, apague uma amostra ou a pessoa inteira.
- **Clientes e projetos:** em Ajustes › Clientes.
- **A agenda:** desconectar apaga a autorização guardada no computador. Para
  revogar o acesso também do lado do Google, use
  <https://myaccount.google.com/permissions>.
- **O Claude:** desconectar tira o PulseMeet da configuração do Claude Desktop.
  O que o Claude já leu fica nas suas conversas com ele, que você gerencia no
  próprio Claude.

**Ao desinstalar**, saem o app, os motores e os modelos de ata. Ficam, de
propósito, as gravações, as transcrições, as atas, as notas, os ajustes, as vozes
aprendidas e os modelos de transcrição, e o desinstalador avisa isso no fim. Para
apagar tudo, apague à mão estas pastas:

- `Documentos\MeetingRecordings\`, ou a pasta de gravações que você escolheu;
- `%USERPROFILE%\.meeting-transcription\`;
- `%USERPROFILE%\.meeting-recorder\`;
- `%LOCALAPPDATA%\MeetingApp\`;
- `%USERPROFILE%\.cache\huggingface\`, se nenhum outro programa seu a usa;
- as pastas para onde você exportou arquivos.

## 7. As pessoas que você grava

Gravar uma reunião grava a voz de outras pessoas, e às vezes também a imagem e o
nome delas. Em muitos lugares a lei exige avisar essas pessoas ou pedir o
consentimento delas, e isso cabe a quem grava. O mesmo vale para as vozes
aprendidas: se alguém pedir para não ser reconhecido, apague a voz dessa pessoa
em Ajustes › Vozes.

Como os dados ficam só no seu computador, quem decide sobre eles é você, ou a
organização para a qual você grava. O desenvolvedor não tem acesso a eles e por
isso não tem como atender a pedidos de acesso ou de exclusão: esses pedidos se
resolvem no computador onde as gravações estão.

O PulseMeet é uma ferramenta de trabalho e não é dirigido a crianças.

## 8. Mudanças nesta política

Quando uma versão nova mudar o que o app acessa, guarda ou envia, este documento
muda junto, antes de a versão sair. O histórico das mudanças fica no próprio
repositório:
<https://github.com/decoworship/meeting-transcription/commits/main/PRIVACIDADE.md>.

## 9. Contato

Para dúvidas sobre privacidade, abra uma issue em
<https://github.com/decoworship/meeting-transcription/issues>. As issues são
públicas: não inclua nelas dados pessoais nem trechos de reuniões.

---

# Privacy policy

*Versão em português: [Política de privacidade do PulseMeet](#política-de-privacidade-do-pulsemeet).*

**Last updated:** December 3, 2026.
**Applies to:** PulseMeet 0.15.2 and later versions, until this document says
otherwise.

PulseMeet is a Windows app that records meetings, transcribes what was said,
tells speakers apart and writes the minutes. It is free software under the
[MIT license](LICENSE), published by **decoworship** at
<https://github.com/decoworship/meeting-transcription>.

The app's interface is in Brazilian Portuguese. The names of screens and
settings below are given in Portuguese, as they appear in the app, with a
translation in parentheses.

## In short

- **Everything runs on your computer.** Recording, transcription, speaker
  separation, voice recognition and minutes are all done on your machine, by
  models that stay on it.
- **The developer receives none of your data.** PulseMeet has no account, no
  server, no telemetry, no usage analytics and no crash reporting. No recording,
  transcript, minutes, note or voice is sent to the developer.
- **Little leaves your computer, and all of it is listed in section 5:**
  downloads (of the engines and models), the new-version notice, which can be
  turned off, and two optional integrations that only you can turn on: Google
  Calendar and Claude Desktop.
- **What the app stores stays until you delete it**, including after you
  uninstall. Section 6 says where everything is and how to delete it.

## 1. What PulseMeet accesses

| what | when | why |
|---|---|---|
| **Microphone** and **audio coming out of the computer** | Only while you record. Recording starts only when you tell it to (in the window, on the tray icon or in its menu), and stops when you tell it to. | To record the meeting in two tracks: your voice and the other participants'. |
| **Screen or meeting window** (optional) | Only if you pick a screen under Ajustes › Gravador › Tela em vídeo (Settings › Recorder › Screen video). Off by default. | To record the meeting as video, without sound, alongside the audio. |
| **Meeting screenshots** (optional) | When you press the screenshot shortcut or button, or paste an image into the notes. | To keep the image with the notes. If you ask, the app reads the participants' names in the image and suggests them. You confirm them, and the reading runs on your computer. |
| **Google Calendar** (optional) | Only after you connect your account under Ajustes › Gravador (Settings › Recorder). Read-only access. | To show today's schedule and identify the meeting you are recording, by its title, time, participants (name and email), organizer and meeting link. |
| **Google Meet, Microsoft Teams and Zoom pages in the browser** (optional) | Only if you install the browser extension that ships with the app. | To keep the browser's mute in sync with the recording's, and to tell the app which window is the meeting. The extension reads the state of the microphone button and the tab title, and only talks to PulseMeet on your own computer (address 127.0.0.1). |
| **Microsoft Teams desktop app** (optional) | Only if you turn on mute sync with Teams desktop. | The same mute sync, through the local interface that Teams itself provides. Nothing leaves the computer. |

## 2. What PulseMeet stores, and where

Everything is kept in ordinary files on your computer:

| where | what |
|---|---|
| `Documents\MeetingRecordings\`, or the folder you choose in Settings, with one folder per meeting | The audio of both tracks (`mic.wav` and `system.wav`). The date, duration and audio devices (`meta.json`), and, with the calendar connected, also the title, time, organizer, and the participants' names and emails. The transcript with speakers (`transcricao.json`), the minutes (`ata.md`, `ata.json`), your notes and screenshots (`notas.md`, `capturas\`), the video, if you recorded the screen (`tela.mp4`), and the live captions, if you turned them on (`legenda.json`). |
| `%USERPROFILE%\.meeting-transcription\` | Your settings (`app.json`), including your name and your organization's email domains, if you filled them in. The clients and projects you registered, with the vocabulary of each (`projects.json`). The learned voices (`vozes\`, see section 3). A technical log of events and errors (`registro.log`), which may contain file names and people's names. Small state files. |
| `%USERPROFILE%\.meeting-recorder\` | The recorder settings (`settings.json`): devices, chosen screen and, if you turned on mute sync with Teams desktop, its pairing code. With the calendar connected, also the Google authorization (`google_token.json`), the account email (`google_account.json`) and the list of events already looked up. |
| `%LOCALAPPDATA%\MeetingApp\webview\` | Internal data of the app window, such as cache. |
| `%USERPROFILE%\.cache\huggingface\` | The downloaded transcription models. They contain none of your data. |
| `%LOCALAPPDATA%\Programs\MeetingApp\` | The app, its engines and the minutes models. They contain none of your data. |

What you export (TXT, SRT, VTT, DOCX or the minutes) also goes to the folder you
choose.

**Security.** The files have no encryption of their own: they are protected by
your Windows account's permissions. The Google authorization is also stored as
plain text. If the computer is shared or could be lost, turn on Windows disk
encryption (BitLocker or Device Encryption). Whatever PulseMeet opens to talk to
other programs, such as the browser extension and Claude Desktop, only accepts
connections from the same computer.

## 3. Learned voices

When you give a name to a speaker in a transcript, PulseMeet keeps samples of
that person's voice, so it can recognize them on its own in later meetings. Each
sample has two parts:

- a numeric vector computed from the voice, that is, a voiceprint;
- a clip of a few seconds of the original audio, which exists so you can listen
  to the sample and judge whether it is right.

The samples are kept in `%USERPROFILE%\.meeting-transcription\vozes\` and never
leave the computer. **Nothing is learned unless you give someone a name.**

Under Ajustes › Vozes (Settings › Voices) you can see who the app knows, listen
to each sample, and delete one sample or the whole person. Deleting also removes
the audio clips.

A voiceprint may be considered biometric data, which laws such as Brazil's LGPD
and the EU's GDPR treat as sensitive data. See section 7.

## 4. What the data is used for

Only for the features you use: recording, transcribing, telling apart and
recognizing who spoke, writing minutes, searching across meetings and showing
all of this on screen.

Participant names from the calendar are used as transcription vocabulary. Email
domains help the minutes tell your team apart from guests.

The developer does not sell or share your data, and does not use it for
advertising, for profiling anyone, or for training models. The developer could
not do any of this, because the developer never receives the data.

## 5. What leaves your computer

| to where | when | what is sent |
|---|---|---|
| **GitHub** (`github.com` and its download domains) | At install time: the installer downloads the app's engines (about 1.8 GB, taking about 4.1 GB on disk). It downloads them again only when a new version brings new engines. Also when you download the minutes engine under Ajustes › Modelos (Settings › Models), 641 MB. | Ordinary download requests. |
| **GitHub** (`raw.githubusercontent.com`) | When you open the meetings list or Settings, to tell you about a new version. On by default. To turn it off, use Ajustes › Geral › Avisar de versão nova (Settings › General › Notify about new versions). | A request for a public file, with no parameters: no identifier and not the installed version. |
| **Hugging Face** (`huggingface.co` and its download domains) | When you download a model under Ajustes › Modelos (Settings › Models), or turn on a feature that needs one, such as live captions. The transcription model is 3.1 GB; the minutes model, 2.5 GB. | Ordinary download requests. |
| **Google** (`accounts.google.com`, `oauth2.googleapis.com`, `www.googleapis.com`) | Only if you connect the calendar. | Your account authorization and the queries for events in your primary calendar. Nothing from the meeting (audio, transcript, minutes) goes to Google. |
| **Anthropic, through Claude Desktop** | Only if you connect Claude under Ajustes › Geral › Claude Desktop (Settings › General › Claude Desktop), and only what Claude reads at your request. | PulseMeet sends nothing on its own: it answers Claude Desktop inside your computer. But what Claude reads (minutes, a transcript, notes, search excerpts) becomes part of your conversation with Claude, which runs on Anthropic's servers and follows Anthropic's privacy policy. |
| **Microsoft** | If Windows lacks WebView2, the Microsoft component that draws the app window, the installer runs its official installer. | Whatever WebView2 sends to Microsoft, under Microsoft's rules. |

On any download, the server sees what it sees on any visit to a website: your IP
address and the technical details of the request. Of the GitHub downloads, the
developer only sees how many times each file was downloaded, not by whom.

**PulseMeet has no telemetry.** Libraries that would send it on their own, such
as pyannote, run with it turned off. The app window only loads the app's own
files.

**Exporting is not sending.** When you export a transcript or minutes, the app
writes the file to the folder you chose. If that folder is synced to the cloud
(OneDrive, Google Drive, Dropbox), the sync service is what sends the file,
under its own rules.

The privacy policies of these services:
[GitHub](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement),
[Hugging Face](https://huggingface.co/privacy),
[Google](https://policies.google.com/privacy),
[Anthropic](https://www.anthropic.com/legal/privacy),
[Microsoft](https://privacy.microsoft.com/privacystatement).

## 6. How long data is kept, and how to delete it

Data stays on your computer until you delete it. The app deletes nothing on its
own.

Inside the app:

- **A recording:** deleting it from the recordings list removes the whole
  meeting folder (audio, video, transcript, minutes, notes and screenshots). It
  **does not go to the Recycle Bin**, and it cannot be undone.
- **A voice:** under Ajustes › Vozes (Settings › Voices), delete one sample or
  the whole person.
- **Clients and projects:** under Ajustes › Clientes (Settings › Clients).
- **The calendar:** disconnecting deletes the authorization stored on the
  computer. To also revoke access on Google's side, go to
  <https://myaccount.google.com/permissions>.
- **Claude:** disconnecting removes PulseMeet from Claude Desktop's
  configuration. What Claude has already read stays in your conversations with
  it, which you manage in Claude itself.

**When you uninstall**, the app, its engines and the minutes models are removed.
Recordings, transcripts, minutes, notes, settings, learned voices and
transcription models are kept on purpose, and the uninstaller says so at the
end. To delete everything, delete these folders by hand:

- `Documents\MeetingRecordings\`, or the recordings folder you chose;
- `%USERPROFILE%\.meeting-transcription\`;
- `%USERPROFILE%\.meeting-recorder\`;
- `%LOCALAPPDATA%\MeetingApp\`;
- `%USERPROFILE%\.cache\huggingface\`, if no other program of yours uses it;
- any folders you exported files to.

## 7. The people you record

Recording a meeting records other people's voices, and sometimes also their
image and name. In many places the law requires telling those people or asking
for their consent, and that is up to whoever records. The same goes for learned
voices: if someone asks not to be recognized, delete that person's voice under
Ajustes › Vozes (Settings › Voices).

Because the data stays only on your computer, the decisions about it are yours,
or those of the organization you record for. The developer has no access to the
data, so the developer cannot handle access or deletion requests: those are
resolved on the computer where the recordings are.

PulseMeet is a work tool and is not directed at children.

## 8. Changes to this policy

When a new version changes what the app accesses, stores or sends, this document
changes with it, before that version is released. The history of changes is in
the repository itself:
<https://github.com/decoworship/meeting-transcription/commits/main/PRIVACIDADE.md>.

## 9. Contact

For privacy questions, open an issue at
<https://github.com/decoworship/meeting-transcription/issues>. Issues are public:
do not include personal data or meeting excerpts in them.
