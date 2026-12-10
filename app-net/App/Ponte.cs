using System.Text.Json;
using System.Text.Json.Serialization;
using MeetingApp.App.Nativo;
using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Atas;
using MeetingApp.Nucleo.Claude;
using MeetingApp.Sidecar;

namespace MeetingApp.App;

/// <summary>
/// O que a página pede ao núcleo, e o que o núcleo devolve.
/// </summary>
/// <remarks>
/// Mesma forma do contrato com os motores (docs/SIDECAR.md): JSON com um campo
/// <c>op</c> e um <c>id</c> que volta na resposta. Ter um só formato de
/// mensagem no projeto inteiro significa um só jeito de depurar quando algo não
/// chega do outro lado.
/// </remarks>
internal sealed class Pedido
{
    [JsonPropertyName("id")] public int Id { get; init; }
    [JsonPropertyName("op")] public string? Op { get; init; }
    [JsonPropertyName("gravacao")] public string? Gravacao { get; init; }
    [JsonPropertyName("vocabulario")] public string? Vocabulario { get; init; }
    [JsonPropertyName("idioma")] public string? Idioma { get; init; }
    [JsonPropertyName("modelo")] public string? Modelo { get; init; }
    [JsonPropertyName("cliente")] public string? Cliente { get; init; }
    [JsonPropertyName("projeto")] public string? Projeto { get; init; }
    [JsonPropertyName("data")] public string? Data { get; init; }

    /// <summary>Separar quem falou. Ausente equivale a sim.</summary>
    [JsonPropertyName("diarizar")] public bool? Diarizar { get; init; }

    /// <summary>
    /// Qual pipeline separa os falantes. Ausente usa o padrão do app.
    /// </summary>
    /// <remarks>
    /// Vinha das preferências do projeto e <b>não saía delas</b>: era colhido na
    /// tela, salvo em disco e ignorado até 20/08/2026. Ver FASE6 §4.6.
    /// </remarks>
    [JsonPropertyName("diar_model")] public string? DiarModel { get; init; }
    [JsonPropertyName("prefs")] public PreferenciasDoProjeto? Prefs { get; init; }

    /// <summary>Rótulo do falante e o nome dado a ele, para aprender a voz.</summary>
    [JsonPropertyName("falante")] public string? Falante { get; init; }
    [JsonPropertyName("nome")] public string? Nome { get; init; }

    /// <summary>"txt", "srt", "vtt" ou "docx".</summary>
    [JsonPropertyName("formato")] public string? Formato { get; init; }
    [JsonPropertyName("com_falantes")] public bool? ComFalantes { get; init; }

    /// <summary>Também salvar uma cópia numa pasta escolhida pelo usuário.</summary>
    [JsonPropertyName("copiar")] public bool? Copiar { get; init; }

    [JsonPropertyName("config")] public ConfiguracoesDoApp? Config { get; init; }

    /// <summary>A transcrição inteira, como a página a tem depois de editada.</summary>
    [JsonPropertyName("conteudo")] public string? Conteudo { get; init; }

    /// <summary>Qual pessoa e qual amostra dela, na tela de vozes.</summary>
    [JsonPropertyName("pessoa")] public string? Pessoa { get; init; }
    [JsonPropertyName("indice")] public int? Indice { get; init; }

    /// <summary>Uma ação da tela de conferência. Ver <c>Nucleo/Atas/RevisaoDaAta.cs</c>.</summary>
    [JsonPropertyName("mudanca")] public MudancaDaConferencia? Mudanca { get; init; }

    /// <summary>Uma ação na página do projeto. Ver <c>Nucleo/Projeto/AcoesDoProjeto.cs</c>.</summary>
    [JsonPropertyName("mudanca_do_projeto")] public MeetingApp.Nucleo.Projeto.MudancaDoProjeto? MudancaDoProjeto { get; init; }

    /// <summary>
    /// O tipo de reunião do vínculo. Ausente, o que estava fica; vazio, limpa.
    /// </summary>
    [JsonPropertyName("tipo_de_reuniao")] public string? TipoDeReuniao { get; init; }

    /// <summary>O projeto em que outro é juntado (op <c>juntar-projetos</c>).</summary>
    [JsonPropertyName("destino_cliente")] public string? DestinoCliente { get; init; }
    [JsonPropertyName("destino_projeto")] public string? DestinoProjeto { get; init; }

    /// <summary>A chave da série de reuniões, no briefing; nulo é o projeto todo.</summary>
    [JsonPropertyName("serie")] public string? Serie { get; init; }

    /// <summary>As posições dos itens aceitos no estado que o Claude propôs para o projeto.</summary>
    [JsonPropertyName("aceitos")] public List<int>? Aceitos { get; init; }

    /// <summary>
    /// A pendência que a tela marcou: o texto dela confere o índice
    /// (Nucleo/Atas/Pendencias.cs), e <c>feita</c> é o estado novo da caixinha.
    /// </summary>
    [JsonPropertyName("texto")] public string? Texto { get; init; }
    [JsonPropertyName("feita")] public bool? Feita { get; init; }

    /// <summary>
    /// O carimbo da amostra que a tela mostrou: o núcleo só age se o índice
    /// ainda for ela (Vozes.Achar).
    /// </summary>
    [JsonPropertyName("criada_em")] public string? CriadaEm { get; init; }

    /// <summary>
    /// Quantas amostras a tela mostrou da pessoa, em apagar e juntar: o núcleo
    /// recusa se já não são essas.
    /// </summary>
    [JsonPropertyName("amostras")] public int? Amostras { get; init; }

    /// <summary>De onde o diálogo de pasta começa.</summary>
    [JsonPropertyName("pasta")] public string? Pasta { get; init; }

    /// <summary>"mic" ou "loopback", nas operações do gravador.</summary>
    [JsonPropertyName("faixa")] public string? Faixa { get; init; }

    /// <summary>O id WASAPI escolhido, ou nulo para o padrão do Windows.</summary>
    [JsonPropertyName("dispositivo")] public string? Dispositivo { get; init; }

    /// <summary>Liga/desliga, nas opções do gravador.</summary>
    [JsonPropertyName("ligado")] public bool? Ligado { get; init; }

    /// <summary>O id do evento da agenda a fixar; vazio solta a escolha.</summary>
    [JsonPropertyName("evento")] public string? Evento { get; init; }

    /// <summary>O que se quer saber da reunião em curso, em português.</summary>
    [JsonPropertyName("pergunta")] public string? Pergunta { get; init; }

    /// <summary>
    /// <c>true</c> no botão de resumo, que tem forma; ausente na caixa livre.
    /// </summary>
    [JsonPropertyName("resumo")] public bool? Resumo { get; init; }

    /// <summary>
    /// O momento da reunião em que a imagem foi colada nas notas, quando há
    /// gravação correndo. Ausente na reunião já gravada.
    /// </summary>
    [JsonPropertyName("segundos")] public double? Segundos { get; init; }

    /// <summary>Os participantes que a pessoa confirmou, em <c>salvar-participantes</c>.</summary>
    [JsonPropertyName("nomes")] public List<string>? Nomes { get; init; }
}

internal sealed class Resposta
{
    [JsonPropertyName("id")] public int Id { get; init; }

    /// <summary>
    /// <c>"progresso"</c> numa mensagem intermediária; ausente na final.
    /// </summary>
    /// <remarks>
    /// É o que permite uma operação longa reportar andamento sem inventar um
    /// segundo canal: a página só resolve a promessa quando o tipo não vem.
    /// </remarks>
    [JsonPropertyName("tipo")] public string? Tipo { get; init; }
    [JsonPropertyName("etapa")] public string? Etapa { get; init; }
    [JsonPropertyName("fracao")] public double? Fracao { get; init; }
    [JsonPropertyName("texto")] public string? Texto { get; init; }

    /// <summary>Um bloco da prévia ao vivo. Só no evento <c>id: 0</c>.</summary>
    [JsonPropertyName("aovivo")] public BlocoDaPrevia? AoVivo { get; init; }

    /// <summary>
    /// A imagem que entrou nas notas: no evento <c>captura</c> (o print do
    /// atalho ou do botão) e na resposta de <c>salvar-imagem</c>.
    /// </summary>
    [JsonPropertyName("captura")] public CapturaJson? Captura { get; init; }

    /// <summary>Os nomes que o OCR achou num print, em <c>ler-nomes</c>.</summary>
    [JsonPropertyName("nomes_lidos")] public List<NomeLidoJson>? NomesLidos { get; init; }

    /// <summary>O print tem cara de tela de reunião: as caixinhas já vêm marcadas.</summary>
    [JsonPropertyName("parece_reuniao")] public bool? PareceReuniao { get; init; }

    /// <summary>Quem estava, e as sugestões de nome de falante.</summary>
    [JsonPropertyName("participantes")] public List<string>? Participantes { get; init; }

    /// <summary>Um pedaço da legenda ao vivo. Só no evento <c>id: 0</c>.</summary>
    [JsonPropertyName("legenda")] public PedacoDaLegendaJson? Legenda { get; init; }

    /// <summary>O que a legenda deixou numa gravação já encerrada.</summary>
    [JsonPropertyName("legenda_gravada")] public List<TurnoJson>? LegendaGravada { get; init; }

    /// <summary>
    /// A diarização já passou por esta legenda. <c>false</c> = ainda vem.
    /// </summary>
    /// <remarks>
    /// Nulo quando não há legenda, e aí a tela não afirma nada. É o que separa
    /// "ficou sem falante" de "ainda está separando".
    /// </remarks>
    [JsonPropertyName("legenda_falantes")] public bool? LegendaFalantes { get; init; }

    /// <summary>O que impede a prévia, ou nulo quando ela pode acontecer.</summary>
    [JsonPropertyName("aovivo_impedimento")] public string? AoVivoImpedimento { get; init; }

    /// <summary>Qual dos dois modos ao vivo está ligado: legenda, bloco ou nada.</summary>
    [JsonPropertyName("aovivo_modo")] public string? AoVivoModo { get; init; }

    /// <summary>Os blocos já entregues, para a tela que chegou no meio.</summary>
    [JsonPropertyName("aovivo_ate")] public List<BlocoDaPrevia>? AoVivoAte { get; init; }

    /// <summary>A legenda firme da gravação em curso, para a tela que volta.</summary>
    [JsonPropertyName("legenda_ate")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<PedacoDaLegendaJson>? LegendaAte { get; init; }

    /// <summary>
    /// O que impede a caixa de perguntar, ou nulo quando ela pode existir.
    /// </summary>
    /// <remarks>
    /// A tela pergunta ao montar. Sem isto a caixa apareceria ligada com a chave
    /// desligada, e o erro só viria depois de a pessoa escrever a pergunta.
    /// </remarks>
    [JsonPropertyName("perguntar_impedimento")] public string? PerguntarImpedimento { get; init; }

    /// <summary>O que o modelo respondeu sobre a reunião em curso.</summary>
    [JsonPropertyName("resposta")] public string? RespostaDoModelo { get; init; }

    /// <summary>
    /// O modelo só viu a parte final da reunião — o começo não coube.
    /// </summary>
    /// <remarks>
    /// Vai para a tela, e não só para o prompt: quem perguntou tem direito de
    /// saber que a resposta não considerou a reunião inteira.
    /// </remarks>
    [JsonPropertyName("cortado")] public bool? Cortado { get; init; }

    [JsonPropertyName("erro")] public string? Erro { get; init; }
    [JsonPropertyName("gravacoes")] public List<GravacaoResumo>? Gravacoes { get; init; }
    [JsonPropertyName("transcricao")] public string? Transcricao { get; init; }

    /// <summary>Onde o arquivo exportado foi parar.</summary>
    [JsonPropertyName("arquivo")] public string? Arquivo { get; init; }

    /// <summary>A cópia, quando pedida.</summary>
    [JsonPropertyName("copia")] public string? Copia { get; init; }

    [JsonPropertyName("config")] public ConfiguracoesDoApp? Config { get; init; }

    /// <summary>O que aconteceu ao aprender uma voz, para a UI poder dizer.</summary>
    [JsonPropertyName("voz")] public string? Voz { get; init; }

    /// <summary>Cliente → seus projetos. A UI precisa dos dois para o cadastro.</summary>
    [JsonPropertyName("clientes")] public Dictionary<string, List<string>>? Clientes { get; init; }

    /// <summary>O vínculo desta gravação, na resposta a <c>reuniao</c>.</summary>
    [JsonPropertyName("cliente")] public string? Cliente { get; init; }
    [JsonPropertyName("projeto")] public string? Projeto { get; init; }
    [JsonPropertyName("tipo_de_reuniao")] public string? TipoDeReuniao { get; init; }

    /// <summary>O que está escrito em notas.md.</summary>
    [JsonPropertyName("notas")] public string? Notas { get; init; }

    /// <summary>Nomes e siglas achados nas notas, para sugerir como vocabulário.</summary>
    [JsonPropertyName("termos")] public List<string>? Termos { get; init; }

    /// <summary>Os tipos de ata que a tela pode oferecer.</summary>
    [JsonPropertyName("tipos")] public List<TipoDeAtaResumo>? Tipos { get; init; }

    /// <summary>A ata em Markdown, ou nulo quando ainda não existe.</summary>
    [JsonPropertyName("ata")] public string? Ata { get; init; }

    /// <summary>
    /// Na op <c>abrir-no-email</c>: os destinatários, o assunto e o link
    /// <c>mailto:</c> que foi aberto, e os endereços que não couberam nele.
    /// </summary>
    [JsonPropertyName("para")] public List<string>? Para { get; init; }
    [JsonPropertyName("assunto")] public string? Assunto { get; init; }
    [JsonPropertyName("link")] public string? Link { get; init; }
    [JsonPropertyName("fora")] public List<string>? Fora { get; init; }

    [JsonPropertyName("modelo_de_ata")] public ModeloDeAtaAberto? ModeloDeAta { get; init; }

    /// <summary>O id do tipo de ata recém-criado.</summary>
    [JsonPropertyName("criado")] public string? Criado { get; init; }

    /// <summary>O <c>ata.observacoes.md</c>, quando a ata foi gerada por tema (ATA-5).</summary>
    [JsonPropertyName("observacoes")] public string? Observacoes { get; init; }

    /// <summary>A transcrição mudou depois de a ata ter sido escrita.</summary>
    [JsonPropertyName("ata_velha")] public bool AtaVelha { get; init; }

    /// <summary>
    /// O registro da conferência da formalização, quando existe e se lê. É a
    /// fonte da ata; o <see cref="Ata"/> é derivado dele.
    /// </summary>
    [JsonPropertyName("conferencia")] public Conferencia? Conferencia { get; init; }

    /// <summary>
    /// O painel do projeto, nas ops <c>projeto</c> e <c>projeto-acao</c>. Não se
    /// chama <c>projeto</c> porque esse campo já é o nome do projeto do vínculo.
    /// </summary>
    [JsonPropertyName("painel")] public MeetingApp.Nucleo.Projeto.ProjetoNaTela? Painel { get; init; }

    /// <summary>O último aviso de briefing ainda não aberto (op <c>briefing-pendente</c>).</summary>
    [JsonPropertyName("briefing_pendente")] public BriefingPendente? BriefingPendente { get; init; }

    /// <summary>O briefing antes da reunião (op <c>briefing</c>).</summary>
    [JsonPropertyName("briefing")] public MeetingApp.Nucleo.Projeto.BriefingNaTela? Briefing { get; init; }

    /// <summary>O estado do projeto que o Claude propôs, esperando a pessoa aceitar.</summary>
    [JsonPropertyName("estado_proposto")] public MeetingApp.Nucleo.Projeto.EstadoPropostoDoProjeto? EstadoProposto { get; init; }

    /// <summary>As sugestões do fim da conferência: datas de prazo e o que a ata não menciona.</summary>
    [JsonPropertyName("sugestoes_da_conferencia")]
    public MeetingApp.Nucleo.Projeto.SugestoesDaConferencia? SugestoesDaConferencia { get; init; }

    /// <summary>A proposta do Claude esperando um gesto, quando há.</summary>
    [JsonPropertyName("proposta")] public PropostaResumo? Proposta { get; init; }

    /// <summary>
    /// Como a ata chama cada lado sem nome — para a tela mostrar a linha do
    /// item como ela sai no <c>ata.md</c>. Só quando há <see cref="Conferencia"/>.
    /// </summary>
    [JsonPropertyName("nomes")] public NomesResumo? Nomes { get; init; }
    [JsonPropertyName("prefs")] public PreferenciasDoProjeto? Prefs { get; init; }

    /// <summary>Os pacotes de modelo com o estado de cada um.</summary>
    [JsonPropertyName("catalogo")] public List<PacoteComEstado>? Catalogo { get; init; }

    /// <summary>
    /// Os pipelines de diarização que existem em disco, pelo nome da pasta.
    /// </summary>
    /// <remarks>
    /// Vai junto do catálogo e não dentro dele: a diarização deixou de ser um
    /// download na Fase 4, e um cartão de catálogo prometeria "Baixar" e
    /// "Remover" sobre arquivos que vieram no instalador. O que a tela precisa
    /// saber daqui é só o que dá para escolher.
    /// </remarks>
    [JsonPropertyName("diarizadores")] public List<string>? Diarizadores { get; init; }

    /// <summary>A biblioteca de vozes como a tela precisa vê-la.</summary>
    [JsonPropertyName("vozes")] public List<PessoaResumo>? Vozes { get; init; }

    /// <summary>Pares de pessoas que parecem a mesma (Vozes.Parecidos), junto das vozes.</summary>
    [JsonPropertyName("parecidos")] public List<ParDeVozes>? Parecidos { get; init; }

    /// <summary>A pasta escolhida no diálogo, ou nulo se foi cancelado.</summary>
    [JsonPropertyName("pasta")] public string? Pasta { get; init; }

    /// <summary>O gravador como a tela precisa vê-lo.</summary>
    [JsonPropertyName("gravador")] public EstadoDoGravador? Gravador { get; init; }

    /// <summary>O que está sendo transcrito, e o que acabou de terminar.</summary>
    [JsonPropertyName("transcricoes")] public EstadoDasTranscricoes? Transcricoes { get; init; }

    /// <summary>Os dispositivos de áudio, para a tela poder escolher.</summary>
    [JsonPropertyName("dispositivos")] public DispositivosDisponiveis? Dispositivos { get; init; }

    /// <summary>O estado desta instalação, para quem vai relatar um problema.</summary>
    [JsonPropertyName("diagnostico")] public Diagnostico? Diagnostico { get; init; }

    /// <summary>O motor de ata, que desde a Fase 4 se baixa em vez de vir junto.</summary>
    [JsonPropertyName("motor_de_ata")] public EstadoDoMotorDeAta? MotorDeAta { get; init; }

    /// <summary>Saiu versão nova? É o único caminho até quem já instalou.</summary>
    [JsonPropertyName("atualizacao")] public EstadoDaAtualizacao? Atualizacao { get; init; }

    /// <summary>As próximas reuniões da agenda, para escolher qual gravar.</summary>
    [JsonPropertyName("proximas")] public ProximasReunioes? Proximas { get; init; }

    /// <summary>Se a agenda respondeu ao painel dos projetos: "ok", "desconectada" ou "falhou".</summary>
    [JsonPropertyName("agenda")] public string? Agenda { get; init; }

    /// <summary>Um item por projeto, com as contagens e a próxima reunião (op <c>painel-de-projetos</c>).</summary>
    [JsonPropertyName("projetos")] public List<ProjetoDoPainel>? Projetos { get; init; }

    /// <summary>O PulseMeet está na configuração do Claude Desktop?</summary>
    [JsonPropertyName("claude")] public EstadoDoClaude? Claude { get; init; }
}

/// <summary><see cref="EstadoDaConexao"/> com os nomes da ponte.</summary>
internal sealed class EstadoDoClaude
{
    [JsonPropertyName("encontrado")] public bool Encontrado { get; init; }
    [JsonPropertyName("conectado")] public bool Conectado { get; init; }
    [JsonPropertyName("neste_executavel")] public bool NesteExecutavel { get; init; }
    [JsonPropertyName("arquivo")] public string? Arquivo { get; init; }
    [JsonPropertyName("erro")] public string? Erro { get; init; }
}

/// <summary>Uma reunião da agenda, como a tela precisa vê-la.</summary>
/// <remarks>
/// Só o que a tela desenha: o horário para ordenar e situar, o título para
/// reconhecer, e a <b>contagem</b> de participantes — a lista inteira de nomes
/// e e-mails de doze reuniões atravessaria a ponte cinco vezes por dia para
/// caber num rótulo de duas palavras.
/// </remarks>
internal sealed class ReuniaoDaAgenda
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("titulo")] public required string Titulo { get; init; }

    /// <summary>ISO 8601 com fuso, como veio do Google. A tela formata.</summary>
    [JsonPropertyName("inicio")] public string? Inicio { get; init; }
    [JsonPropertyName("fim")] public string? Fim { get; init; }
    [JsonPropertyName("participantes")] public int Participantes { get; init; }
    [JsonPropertyName("organizador")] public string? Organizador { get; init; }
}

/// <summary>O que a tela do Gravador mostra do calendário antes de gravar.</summary>
internal sealed class ProximasReunioes
{
    /// <summary>
    /// O <see cref="MeetingRecorder.Agenda.StatusDaAgenda"/> em minúsculas.
    /// </summary>
    /// <remarks>
    /// A tela precisa dele inteiro, e não de um booleano: agenda nunca conectada
    /// pede um convite discreto; token morto pede um aviso. Ver o comentário do
    /// enum, que é onde essa distinção foi paga.
    /// </remarks>
    [JsonPropertyName("status")] public required string Status { get; init; }
    [JsonPropertyName("detalhe")] public string? Detalhe { get; init; }
    [JsonPropertyName("eventos")] public List<ReuniaoDaAgenda> Eventos { get; init; } = [];

    /// <summary>Qual seria escolhida se a gravação começasse agora.</summary>
    [JsonPropertyName("pre_definido")] public string? PreDefinido { get; init; }
}

/// <summary>
/// O gravador num instante: o que a bandeja diz num tooltip, aberto em campos.
/// </summary>
/// <remarks>
/// Chega à página de dois jeitos — como resposta a <c>gravador</c> e empurrado a
/// cada 200 ms enquanto a janela está aberta e gravando. É o mesmo objeto nos
/// dois casos de propósito: a tela desenha do estado que recebeu, sem precisar
/// saber se pediu ou se foi avisada.
/// </remarks>
/// <summary>Um nome que o OCR leu, como a tela o oferece.</summary>
internal sealed class NomeLidoJson
{
    [JsonPropertyName("nome")] public required string Nome { get; init; }
    [JsonPropertyName("original")] public required string Original { get; init; }
    [JsonPropertyName("convidado")] public string? Convidado { get; init; }

    /// <summary>Já está em <c>participantes.json</c>, de um print anterior.</summary>
    [JsonPropertyName("guardado")] public bool Guardado { get; init; }
}

/// <summary>Uma imagem guardada em <c>capturas/</c> e a linha dela nas notas.</summary>
internal sealed class CapturaJson
{
    [JsonPropertyName("gravacao")] public required string Gravacao { get; init; }

    /// <summary>Relativo à pasta da gravação, com barra normal: "capturas/tela-00-12-34.png".</summary>
    [JsonPropertyName("caminho")] public required string Caminho { get; init; }

    [JsonPropertyName("linha")] public required string Linha { get; init; }
}

internal sealed class EstadoDoGravador
{
    [JsonPropertyName("gravando")] public bool Gravando { get; init; }
    [JsonPropertyName("mudo")] public bool Mudo { get; init; }

    /// <summary>Há quanto tempo está mudo. Mute esquecido é o modo de falha mais provável.</summary>
    [JsonPropertyName("mudo_ha_s")] public double MudoHaS { get; init; }

    /// <summary>"cinza", "vermelho", "laranja" ou "amarelo" — a cor da bandeja.</summary>
    /// <remarks>
    /// A tela usa a <b>mesma</b> escala de cor do ícone, e não uma própria:
    /// laranja é você tendo mutado, amarelo é um canal sem áudio sem ninguém ter
    /// pedido. Inventar outra linguagem na janela obrigaria a traduzir de cabeça
    /// entre dois lugares que mostram a mesma coisa.
    /// </remarks>
    [JsonPropertyName("cor")] public required string Cor { get; init; }

    /// <summary>O texto de status pronto, do EstadoDaBandeja.</summary>
    [JsonPropertyName("status")] public required string Status { get; init; }

    [JsonPropertyName("duracao_s")] public double DuracaoS { get; init; }
    [JsonPropertyName("pasta")] public required string Pasta { get; init; }

    /// <summary>
    /// A pasta <b>desta</b> gravação, e não a raiz onde elas moram.
    /// </summary>
    /// <remarks>
    /// É o endereço para onde as notas escritas durante a reunião vão. Sem ele
    /// a tela do Gravador saberia que está gravando e não saberia onde — a raiz
    /// não serve, porque nota pertence a uma reunião, não à coleção delas.
    /// </remarks>
    [JsonPropertyName("gravacao")] public string? Gravacao { get; init; }

    /// <summary>A reunião da agenda que está sendo gravada, quando há uma.</summary>
    [JsonPropertyName("titulo")] public string? Titulo { get; init; }
    [JsonPropertyName("participantes")] public List<string>? Participantes { get; init; }

    /// <summary>
    /// O id da reunião fixada à mão, quando há uma.
    /// </summary>
    /// <remarks>
    /// Vai no estado, e não só na resposta da listagem, porque quem fixa pela
    /// bandeja ou por outra tela tem de aparecer aqui — o estado é empurrado, a
    /// listagem só chega quando alguém pede.
    /// </remarks>
    [JsonPropertyName("fixado")] public string? Fixado { get; init; }

    [JsonPropertyName("notificacoes")] public bool Notificacoes { get; init; }
    [JsonPropertyName("usar_agenda")] public bool UsarAgenda { get; init; }
    [JsonPropertyName("conta")] public string? Conta { get; init; }
    [JsonPropertyName("agenda_configurada")] public bool AgendaConfigurada { get; init; }

    /// <summary>GRA-3: o mute acompanha o da reunião do Teams.</summary>
    [JsonPropertyName("sincronizar_mute")] public bool SincronizarMute { get; init; }

    /// <summary>A ponte com o Teams, como em <c>Gravador.SituacaoDoTeams</c>.</summary>
    [JsonPropertyName("teams")] public required string Teams { get; init; }

    [JsonPropertyName("sincronizar_mute_navegador")] public bool SincronizarMuteNoNavegador { get; init; }

    /// <summary>A extensão do Meet e do Teams na web, como em <c>Gravador.SituacaoDoNavegador</c>.</summary>
    [JsonPropertyName("navegador")] public required string Navegador { get; init; }

    /// <summary>"meet" ou "teams": a reunião que a extensão está seguindo.</summary>
    [JsonPropertyName("navegador_app")] public string? NavegadorApp { get; init; }

    /// <summary>Onde está a extensão, ou nulo se a instalação não a tem.</summary>
    [JsonPropertyName("extensao")] public string? Extensao { get; init; }

    [JsonPropertyName("faixas")] public List<FaixaAoVivo> Faixas { get; init; } = [];

    /// <summary>
    /// O atalho global de capturar a tela, quando está ligado. Nulo parado, ou
    /// quando outro programa já tinha a combinação — aí só o botão funciona, e
    /// a tela não promete um atalho que não existe.
    /// </summary>
    [JsonPropertyName("atalho_de_captura")] public string? AtalhoDeCaptura { get; init; }

    /// <summary>A tela está sendo gravada em vídeo junto com o áudio.</summary>
    [JsonPropertyName("gravando_tela")] public bool GravandoTela { get; init; }
}

/// <summary>Uma faixa enquanto grava — é daqui que sai o medidor de nível.</summary>
internal sealed class FaixaAoVivo
{
    [JsonPropertyName("nome")] public required string Nome { get; init; }
    [JsonPropertyName("dispositivo")] public required string Dispositivo { get; init; }

    /// <summary>RMS instantâneo, 0 a 1. Ver WasapiTrackCapture.Nivel.</summary>
    [JsonPropertyName("nivel")] public double Nivel { get; init; }
    [JsonPropertyName("ja_ouviu")] public bool JaOuviu { get; init; }
    [JsonPropertyName("mudo")] public bool Mudo { get; init; }
    [JsonPropertyName("silencio_s")] public double SilencioS { get; init; }
    [JsonPropertyName("desconectado")] public bool Desconectado { get; init; }
    [JsonPropertyName("falha")] public string? Falha { get; init; }
}

/// <summary>
/// As transcrições como a página precisa vê-las.
/// </summary>
/// <remarks>
/// Chega de dois jeitos, como o gravador: como resposta a <c>transcricoes</c> e
/// empurrado a cada aviso de andamento do pipeline. É o mesmo objeto nos dois
/// casos, para a tela desenhar do que recebeu sem saber se pediu ou foi avisada.
/// </remarks>
internal sealed class EstadoDasTranscricoes
{
    /// <summary>A que está rodando agora, ou nulo. É ela que acende a bolinha.</summary>
    [JsonPropertyName("atual")] public TranscricaoResumo? Atual { get; init; }

    /// <summary>A última que terminou, para a tela poder mostrar como acabou.</summary>
    [JsonPropertyName("ultimo")] public TranscricaoResumo? Ultimo { get; init; }
}

internal sealed class TranscricaoResumo
{
    /// <summary>A pasta da gravação: é por ela que a tela sabe se é a sua.</summary>
    [JsonPropertyName("gravacao")] public required string Gravacao { get; init; }
    [JsonPropertyName("nome")] public required string Nome { get; init; }

    /// <summary>
    /// "transcricao" ou "ata".
    /// </summary>
    /// <remarks>
    /// A tela precisa saber qual dos dois está rodando: os dois usam o mesmo
    /// registro (disputam a mesma placa), e sem isto a lista dizia
    /// "Transcrevendo…" numa reunião cuja ata estava sendo escrita, com a
    /// bolinha acesa no destino errado.
    /// </remarks>
    [JsonPropertyName("tarefa")] public required string Tarefa { get; init; }

    [JsonPropertyName("etapa")] public required string Etapa { get; init; }
    [JsonPropertyName("fracao")] public double Fracao { get; init; }
    [JsonPropertyName("texto")] public required string Texto { get; init; }
    [JsonPropertyName("comecou_em")] public required string ComecouEm { get; init; }
    [JsonPropertyName("terminou")] public bool Terminou { get; init; }
    [JsonPropertyName("erro")] public string? Erro { get; init; }

    /// <summary>Parou a pedido. A tela trata diferente de falha.</summary>
    [JsonPropertyName("cancelada")] public bool Cancelada { get; init; }
}

/// <summary>Um tipo de reunião, como a tela o oferece.</summary>
internal sealed class TipoDeAtaResumo
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("nome")] public required string Nome { get; init; }

    /// <summary>Veio da pasta do perfil: a tela oferece "voltar ao original".</summary>
    [JsonPropertyName("do_usuario")] public bool DoUsuario { get; init; }

    /// <summary>Vem de dentro do app: personalizado volta ao original, e não se apaga.</summary>
    [JsonPropertyName("do_app")] public bool DoApp { get; init; }
}

/// <summary>Um modelo de ata aberto em Ajustes › Atas, para ver e ajustar.</summary>
internal sealed class ModeloDeAtaAberto
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("nome")] public required string Nome { get; init; }
    [JsonPropertyName("texto")] public required string Texto { get; init; }
    [JsonPropertyName("secoes")] public required List<SecaoDoModeloResumo> Secoes { get; init; }
    [JsonPropertyName("agrupa")] public bool Agrupa { get; init; }
    [JsonPropertyName("do_usuario")] public bool DoUsuario { get; init; }
    [JsonPropertyName("do_app")] public bool DoApp { get; init; }

    /// <summary>A versão do app mudou o modelo depois que o usuário o personalizou.</summary>
    [JsonPropertyName("original_mudou")] public bool OriginalMudou { get; init; }

    /// <summary>O texto do app, para comparar com a cópia; nulo nos tipos do usuário.</summary>
    [JsonPropertyName("original")] public string? Original { get; init; }
}

internal sealed class SecaoDoModeloResumo
{
    [JsonPropertyName("titulo")] public required string Titulo { get; init; }
    [JsonPropertyName("do_app")] public bool DoApp { get; init; }
}

internal sealed class DispositivosDisponiveis
{
    [JsonPropertyName("entradas")] public List<DispositivoResumo> Entradas { get; init; } = [];
    [JsonPropertyName("saidas")] public List<DispositivoResumo> Saidas { get; init; } = [];

    /// <summary>Os escolhidos, ou nulo para "padrão do Windows".</summary>
    [JsonPropertyName("mic_id")] public string? MicId { get; init; }
    [JsonPropertyName("loopback_id")] public string? LoopbackId { get; init; }

    /// <summary>Os monitores, para gravar um deles em vídeo.</summary>
    [JsonPropertyName("telas")] public List<DispositivoResumo> Telas { get; init; } = [];

    /// <summary>O monitor gravado, ou nulo para não gravar a tela.</summary>
    [JsonPropertyName("tela_id")] public string? TelaId { get; init; }
}

internal sealed class DispositivoResumo
{
    [JsonPropertyName("id")] public required string Id { get; init; }
    [JsonPropertyName("nome")] public required string Nome { get; init; }
    [JsonPropertyName("padrao")] public bool Padrao { get; init; }
}

/// <summary>Uma pessoa conhecida, e as amostras que o sistema guarda dela.</summary>
/// <remarks>
/// O vetor <b>não</b> vem junto de propósito: são 256 floats por amostra que a
/// tela não tem como usar e que só engordariam cada mensagem. O que a tela
/// precisa é da procedência — é ela que permite tocar o trecho, e é ouvindo
/// quatro segundos que uma pessoa julga o que nenhum número mostra.
/// </remarks>
internal sealed class PessoaResumo
{
    [JsonPropertyName("nome")] public required string Nome { get; init; }
    [JsonPropertyName("amostras")] public List<AmostraResumo> Amostras { get; init; } = [];
}

/// <summary>Duas pessoas que parecem a mesma, e o quanto.</summary>
internal sealed class ParDeVozes
{
    [JsonPropertyName("a")] public required string A { get; init; }
    [JsonPropertyName("b")] public required string B { get; init; }
    [JsonPropertyName("semelhanca")] public double Semelhanca { get; init; }
}

internal sealed class AmostraResumo
{
    /// <summary>
    /// O quanto ela se parece com o resto do perfil (Vozes.SemelhancaNoPerfil),
    /// ou nulo sem com o que comparar. É o número da fila de revisão.
    /// </summary>
    [JsonPropertyName("semelhanca")] public double? Semelhanca { get; init; }

    /// <summary>A posição dentro do perfil: é por ela que se aprova ou esquece.</summary>
    [JsonPropertyName("indice")] public int Indice { get; init; }
    [JsonPropertyName("criada_em")] public required string CriadaEm { get; init; }
    [JsonPropertyName("duracao_s")] public double DuracaoS { get; init; }
    [JsonPropertyName("gravacao")] public required string Gravacao { get; init; }
    [JsonPropertyName("faixa")] public required string Faixa { get; init; }
    [JsonPropertyName("t0")] public double T0 { get; init; }
    [JsonPropertyName("t1")] public double T1 { get; init; }
    [JsonPropertyName("dispositivo")] public string? Dispositivo { get; init; }
    [JsonPropertyName("quarentena")] public bool Quarentena { get; init; }

    /// <summary>
    /// A amostra veio de um modelo de voz diferente do que o app usa hoje.
    /// </summary>
    /// <remarks>
    /// Ela não é apagada nem entra em nenhuma comparação — vetores de modelos
    /// diferentes não se comparam. Precisa aparecer porque, sem isso, a tela
    /// mostraria cinco amostras de alguém que o app não reconhece, e nada
    /// explicaria a contradição. Ver <see cref="Vozes.ModeloDe"/>.
    /// </remarks>
    [JsonPropertyName("outro_modelo")] public bool OutroModelo { get; init; }

    /// <summary>
    /// A amostra foi colhida sob regras de inscrição que já não valem.
    /// </summary>
    /// <remarks>
    /// Mesmo tratamento do <see cref="OutroModelo"/> e pelo mesmo motivo: ela
    /// não entra em conta nenhuma, e precisa aparecer para a tela não mostrar
    /// amostras de alguém que o app não reconhece sem explicar por quê. O texto
    /// é diferente porque a causa é diferente — e a diferença importa para quem
    /// decide se apaga ou espera. Ver <see cref="Vozes.RegrasAtuais"/>.
    /// </remarks>
    [JsonPropertyName("regras_antigas")] public bool RegrasAntigas { get; init; }

    /// <summary>
    /// O caminho do trecho relativo à pasta de vozes, ou nulo se não houver.
    /// </summary>
    /// <remarks>
    /// Relativo, e não absoluto: a página o concatena em <c>vozes.local</c>,
    /// que é a pasta mapeada. Mandar o caminho absoluto obrigaria a tela a
    /// conhecer a estrutura de disco do app.
    /// </remarks>
    [JsonPropertyName("trecho")] public string? Trecho { get; init; }
}

/// <summary>Um projeto como o painel dos projetos o agrupa por urgência.</summary>
internal sealed class ProjetoDoPainel
{
    [JsonPropertyName("cliente")] public string Cliente { get; init; } = "";
    [JsonPropertyName("projeto")] public string Projeto { get; init; } = "";
    [JsonPropertyName("abertas_cliente")] public int AbertasCliente { get; init; }
    [JsonPropertyName("abertas_nossas")] public int AbertasNossas { get; init; }
    [JsonPropertyName("vencidas")] public int Vencidas { get; init; }

    /// <summary>ISO do início da próxima reunião dos próximos 7 dias; nulo se não há ou a agenda não disse.</summary>
    [JsonPropertyName("proxima")] public string? Proxima { get; init; }
}

/// <summary>Um aviso de briefing da véspera, para a faixa da lista de reuniões e o evento empurrado.</summary>
internal sealed class BriefingPendente
{
    [JsonPropertyName("cliente")] public string Cliente { get; init; } = "";
    [JsonPropertyName("projeto")] public string Projeto { get; init; } = "";
    [JsonPropertyName("titulo")] public string Titulo { get; init; } = "";
    [JsonPropertyName("inicio")] public string Inicio { get; init; } = "";
    [JsonPropertyName("texto")] public string Texto { get; init; } = "";
    [JsonPropertyName("serie")] public string? Serie { get; init; }

    /// <summary>Como o cartão chama o lado do cliente (os chips dizem "da Ponte", não "do cliente").</summary>
    [JsonPropertyName("cliente_nome")] public string ClienteNome { get; init; } = "";

    [JsonPropertyName("contagens")] public ContagensDoBriefingJson? Contagens { get; init; }
}

/// <summary>As contagens do projeto para os chips do cartão do briefing; saem do núcleo, a página só desenha.</summary>
internal sealed class ContagensDoBriefingJson
{
    [JsonPropertyName("vencidas_cliente")] public int VencidasCliente { get; init; }
    [JsonPropertyName("abertas_cliente")] public int AbertasCliente { get; init; }
    [JsonPropertyName("abertas_nossas")] public int AbertasNossas { get; init; }
    [JsonPropertyName("ultima_conferida")] public string UltimaConferida { get; init; } = "";
}

/// <summary>A proposta do Claude que está na pasta, sem os itens: só para o aviso.</summary>
internal sealed class PropostaResumo
{
    [JsonPropertyName("itens")] public int Itens { get; init; }
    [JsonPropertyName("criada_em")] public string CriadaEm { get; init; } = "";
}

internal sealed class NomesResumo
{
    [JsonPropertyName("cliente")] public string? Cliente { get; init; }
    [JsonPropertyName("casa")] public string? Casa { get; init; }
}

/// <summary>Uma gravação como a lista precisa mostrá-la.</summary>
/// <remarks>
/// Os avisos vêm prontos do núcleo, e não como campos crus para a página
/// interpretar: decidir que 3% de conteúdo útil é um problema é regra de
/// produto, e regra de produto fica de um lado só.
/// </remarks>
internal sealed class GravacaoResumo
{
    [JsonPropertyName("nome")] public required string Nome { get; init; }
    [JsonPropertyName("caminho")] public required string Caminho { get; init; }
    [JsonPropertyName("duracao_s")] public double DuracaoS { get; init; }
    [JsonPropertyName("titulo")] public string? Titulo { get; init; }
    /// <summary>Quantos a agenda listou — convidados, não presentes.</summary>
    [JsonPropertyName("convidados")] public int Convidados { get; init; }
    [JsonPropertyName("transcrita")] public bool Transcrita { get; init; }

    /// <summary>O vínculo escolhido na tela de preparo, que sobrevive a ela.</summary>
    [JsonPropertyName("cliente")] public string? Cliente { get; init; }
    [JsonPropertyName("projeto")] public string? Projeto { get; init; }

    /// <summary>O tipo de reunião dentro do projeto (diária, semanal…), quando a pessoa deu um.</summary>
    [JsonPropertyName("tipo_de_reuniao")] public string? TipoDeReuniao { get; init; }

    /// <summary>Alguém escreveu notas nesta reunião.</summary>
    [JsonPropertyName("com_notas")] public bool ComNotas { get; init; }

    [JsonPropertyName("avisos")] public List<string> Avisos { get; init; } = [];

    /// <summary>Os convidados da agenda por nome — é por eles que a busca acha a reunião.</summary>
    [JsonPropertyName("nomes")] public List<string> Nomes { get; init; } = [];

    /// <summary>
    /// O estado da ata, para a lista dizer o que a reunião precisa sem abri-la.
    /// Ver <c>Nucleo/EstadoDaAta.cs</c>.
    /// </summary>
    [JsonPropertyName("tem_ata")] public bool TemAta { get; init; }
    [JsonPropertyName("ata_velha")] public bool AtaVelha { get; init; }

    /// <summary><c>"rascunho"</c>, <c>"conferida"</c>, ou nulo sem conferência.</summary>
    [JsonPropertyName("ata_estado")] public string? AtaEstado { get; init; }
    [JsonPropertyName("pendencias")] public int Pendencias { get; init; }
    [JsonPropertyName("pendencias_inicio")] public List<string> PendenciasInicio { get; init; } = [];
    [JsonPropertyName("resumo")] public string? Resumo { get; init; }

    /// <summary>O começo das notas, para o painel. Ver <c>Notas.Inicio</c>.</summary>
    [JsonPropertyName("notas_inicio")] public string? NotasInicio { get; init; }

    /// <summary>
    /// Onde o vídeo da tela começa no áudio, em segundos, ou nulo se a
    /// gravação não tem vídeo. Ver <c>Nucleo/VideoDaTela.cs</c>.
    /// </summary>
    [JsonPropertyName("video_inicio_s")] public double? VideoInicioS { get; init; }
}

/// <summary>Uma fala da legenda gravada, como a tela a recebe.</summary>
internal sealed class TurnoJson
{
    [JsonPropertyName("dono")] public required bool Dono { get; init; }
    [JsonPropertyName("texto")] public required string Texto { get; init; }

    /// <summary>
    /// Quem falou, quando a separação já rodou. Nulo até lá.
    /// </summary>
    /// <remarks>
    /// <b>A tela desenha o que a separação produziu, e não os turnos crus.</b>
    /// O turno agrupa por dono — "você" contra "os outros" — e o falante é mais
    /// fino que isso: vem dos trechos, que carregam tempo. Quando há falante, a
    /// fala é agrupada por ele.
    /// </remarks>
    [JsonPropertyName("falante")] public string? Falante { get; init; }
}

/// <summary>Um pedaço da legenda ao vivo, como a tela o recebe.</summary>
/// <remarks>
/// <b>Só o que firmou agora</b> — ver <c>Nucleo/LegendaAoVivo.cs</c>. Mandar o
/// acumulado a cada parcial seria O(n²) ao longo da reunião.
/// </remarks>
internal sealed class PedacoDaLegendaJson
{
    [JsonPropertyName("novo")] public required string Novo { get; init; }
    [JsonPropertyName("tentativo")] public required string Tentativo { get; init; }
    [JsonPropertyName("dono")] public required bool Dono { get; init; }

    /// <summary>Quem dos outros falou, com os nomes ao vivo ligados; senão nulo.</summary>
    [JsonPropertyName("falante")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Falante { get; init; }

    /// <summary>Onde o pedaço termina, em segundos da gravação; 0 no rascunho.</summary>
    [JsonPropertyName("ate_s")] public double AteS { get; init; }

    /// <summary>Ordem de entrega, para a tela que volta não repetir pedaço.</summary>
    [JsonPropertyName("seq")] public int Seq { get; init; }

    /// <summary>
    /// A pasta da gravação de que o pedaço é — a mesma do <c>gravacao</c> do
    /// estado. A legenda fecha em segundo plano depois de parar, e os últimos
    /// pedaços da reunião anterior chegavam à tela da seguinte (01/10/2026).
    /// </summary>
    [JsonPropertyName("gravacao")] public string? Gravacao { get; init; }
}

/// <summary>Um bloco de 3 minutos da prévia, como a tela o recebe.</summary>
/// <remarks>
/// <b>Chega inteiro e uma vez.</b> Nada de trecho a trecho: o produto é de
/// blocos de três minutos, e fingir granularidade menor é fingir tempo real.
/// Ver docs/FASE7-FRONTEND.md §8.
/// </remarks>
internal sealed class BlocoDaPrevia
{
    [JsonPropertyName("n")] public int Numero { get; init; }
    [JsonPropertyName("inicio_s")] public double InicioS { get; init; }
    [JsonPropertyName("fim_s")] public double FimS { get; init; }

    /// <summary><c>"provisorio"</c> ou <c>"mudo"</c>.</summary>
    [JsonPropertyName("estado")] public required string Estado { get; init; }

    [JsonPropertyName("trechos")] public required List<TrechoDaPrevia> Trechos { get; init; }
}

/// <summary>Um trecho da prévia.</summary>
/// <remarks>
/// O <c>speaker</c> é o rótulo <b>local ao bloco</b> (<c>b3_S1</c>) ou
/// <c>You</c>, que vem da faixa do microfone e é certeza. A tela nunca mostra
/// nome de pessoa aqui: a costura só acontece na passada final, e um nome que
/// troca sozinho é pior que "Falante 2" (docs/FASE7-RESULTADOS.md §5.3).
/// </remarks>
internal sealed class TrechoDaPrevia
{
    [JsonPropertyName("start")] public double Start { get; init; }
    [JsonPropertyName("end")] public double End { get; init; }
    [JsonPropertyName("text")] public required string Text { get; init; }
    [JsonPropertyName("speaker")] public string? Speaker { get; init; }
}

[JsonSourceGenerationOptions(DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(Pedido))]
[JsonSerializable(typeof(Resposta))]
[JsonSerializable(typeof(BlocoDaPrevia))]
[JsonSerializable(typeof(PedacoDaLegendaJson))]
[JsonSerializable(typeof(List<TurnoJson>))]
[JsonSerializable(typeof(PacoteComEstado))]
[JsonSerializable(typeof(EstadoDoGravador))]
[JsonSerializable(typeof(EstadoDasTranscricoes))]
[JsonSerializable(typeof(DispositivosDisponiveis))]
[JsonSerializable(typeof(PessoaResumo))]
[JsonSerializable(typeof(PreferenciasDoProjeto))]
[JsonSerializable(typeof(ConfiguracoesDoApp))]
[JsonSerializable(typeof(Diagnostico))]
[JsonSerializable(typeof(EstadoDoMotorDeAta))]
[JsonSerializable(typeof(EstadoDaAtualizacao))]
[JsonSerializable(typeof(ProximasReunioes))]
[JsonSerializable(typeof(EstadoDoClaude))]
internal sealed partial class PonteJsonBase : JsonSerializerContext;

internal static class PonteJson
{
    // Acento literal, como em todo JSON deste projeto: o nome do dispositivo e o
    // título da reunião passam por aqui.
    public static readonly PonteJsonBase Default = new(new JsonSerializerOptions
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    });
}

/// <summary>Atende os pedidos da página.</summary>
/// <param name="responder">
/// Envia uma mensagem à página. Chamado mais de uma vez por pedido quando há
/// progresso, e sempre na thread da UI — quem passa o delegate garante isso.
/// </param>
/// <param name="gravador">
/// O gravador do mesmo processo. A ponte não o comanda de longe: chama métodos,
/// e o efeito aparece na bandeja e na janela pelo mesmo evento.
/// </param>
/// <param name="avisar">
/// Um balão da bandeja. Serve à transcrição que termina com a janela escondida —
/// que é o caso normal, já que ela passou a rodar sem ninguém olhando.
/// </param>
internal sealed class Ponte(string pastaDasGravacoes, Action<string> responder,
                            Bandeja.Gravador gravador, Action<string> avisar)
{
    private readonly Transcritor _transcritor = new(Motores.AoLadoDoExecutavel());
    private readonly Projetos _projetos = new();

    /// <summary>Serializa as correções da legenda disparadas por salvar o vínculo.</summary>
    private readonly object _correcaoDaLegenda = new();

    /// <summary>
    /// O que está sendo transcrito. Vive na ponte, e não na página, porque a
    /// página troca de tela e o pipeline não pode saber disso (FASE3.md §2).
    /// </summary>
    private readonly RegistroDeTranscricoes _transcricoes = new();

    /// <summary>
    /// A prévia da reunião em curso, quando ligada. Nula o resto do tempo.
    /// </summary>
    /// <remarks>
    /// Uma por gravação, criada no <c>gravar</c> e descartada no
    /// <c>parar-gravacao</c>. Ela não é dona de nada que a gravação precise: se
    /// morrer, some da tela e o áudio continua sendo escrito.
    /// </remarks>
    private SessaoAoVivo? _aoVivo;
    private LegendaAoVivo? _legenda;

    //: **A legenda firme já entregue**, para a tela que sai do Gravador e volta
    //: (30/09/2026): os pedaços passam pelo canal de eventos uma vez só, e sem
    //: isto a volta encontrava o painel vazio. Zera a cada gravação. O número de
    //: ordem é o que deixa a tela descartar o que chegou duas vezes.
    private readonly List<PedacoDaLegendaJson> _legendaHistorico = [];
    private int _legendaSeq;

    private List<PedacoDaLegendaJson> HistoricoDaLegenda()
    {
        lock (_legendaHistorico) return [.. _legendaHistorico];
    }
    private FalantesAoVivo? _falantesAoVivo;

    /// <summary>
    /// A pasta da gravação em curso, para a pergunta saber sobre o que é.
    /// </summary>
    /// <remarks>
    /// Guardada mesmo quando nem a legenda nem a prévia ligaram: é o que separa
    /// "não há reunião acontecendo" de "há, mas ninguém está transcrevendo ela"
    /// — duas frases que pedem coisas diferentes de quem lê.
    /// </remarks>
    private string? _pastaAoVivo;

    /// <summary>
    /// Quem leva a pergunta ao modelo, uma de cada vez.
    /// </summary>
    /// <remarks>
    /// Uma instância só para a ponte inteira, e é ela que guarda a vez: duas
    /// subidas do <c>llama-server</c> ao mesmo tempo são dois modelos na placa
    /// durante uma reunião que está sendo gravada.
    /// </remarks>
    private readonly PerguntaDaReuniao _pergunta = new(PerguntarAoMotorAsync);

    /// <summary>
    /// O motor de pé entre perguntas, quando a chave <c>modelo_quente</c> liga.
    /// </summary>
    /// <remarks>
    /// <b>Nulo é o estado normal</b>: com a chave desligada, cada pergunta sobe
    /// e mata o seu próprio motor. Quando existe, ele morre ao parar a gravação
    /// (<see cref="EncerrarAPrevia"/>), por ociosidade, e quando a chave é
    /// desligada em Ajustes.
    /// </remarks>
    private MotorQuente? _motorQuente;

    public async Task AtenderAsync(string mensagem)
    {
        Pedido? p;
        try
        {
            p = JsonSerializer.Deserialize(mensagem, PonteJson.Default.Pedido);
        }
        catch (JsonException e)
        {
            Responder(new Resposta { Id = 0, Erro = $"pedido ilegível: {e.Message}" });
            return;
        }
        if (p is null)
        {
            Responder(new Resposta { Id = 0, Erro = "pedido vazio" });
            return;
        }

        try
        {
            switch (p.Op)
            {
                case "gravacoes":
                    Responder(new Resposta { Id = p.Id, Gravacoes = Listar() });
                    break;

                case "clientes":
                    Responder(new Resposta { Id = p.Id, Clientes = MapaDeClientes() });
                    break;

                // Com tipo de reunião, as preferências dele já com o que herda do
                // projeto: é o que o preparo e a escolha do tipo de ata usam.
                case "prefs":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Prefs = _projetos.Preferencias(p.Cliente ?? "", p.Projeto ?? "", p.TipoDeReuniao),
                    });
                    break;

                // Só o que o tipo sobrepõe, sem herança: o que Ajustes › Clientes mostra.
                case "prefs-do-tipo":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Prefs = _projetos.PreferenciasDoTipo(p.Cliente ?? "", p.Projeto ?? "", p.TipoDeReuniao ?? "")
                                ?? new PreferenciasDoProjeto(),
                    });
                    break;

                case "salvar-tipo":
                    _projetos.SalvarTipo(p.Cliente ?? "", p.Projeto ?? "", p.TipoDeReuniao ?? "",
                                         p.Prefs ?? new PreferenciasDoProjeto());
                    Responder(new Resposta { Id = p.Id });
                    break;

                // O vínculo da reunião com cliente/projeto, guardado na hora em
                // que se escolhe — e não só quando se transcreve. Ver
                // DadosDaReuniao: o defeito que originou isto era sair da tela
                // de preparo e voltar com os campos em branco.
                case "salvar-reuniao":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    // A reunião que muda de projeto leva junto o que aconteceu com os
                    // itens dela fora de reunião: senão eles ficam órfãos no antigo.
                    var antes = DadosDaReuniao.Ler(onde);
                    // O tipo só muda quando vem: o preparo e o gravador mandam só
                    // cliente e projeto, e não podem apagar o tipo que a pessoa deu.
                    new DadosDaReuniao
                    {
                        Cliente = p.Cliente, Projeto = p.Projeto,
                        Tipo = p.TipoDeReuniao is null ? antes.Tipo
                            : p.TipoDeReuniao.Trim() is { Length: > 0 } tipo ? tipo : null,
                    }.Salvar(onde);
                    if (antes.Cliente is { Length: > 0 } || antes.Projeto is { Length: > 0 })
                        MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.MoverAcontecimentos(pastaDasGravacoes,
                            (antes.Cliente ?? "", antes.Projeto ?? ""), (p.Cliente ?? "", p.Projeto ?? ""),
                            Path.GetFileName(onde));
                    CorrigirLegendaDeNovo(onde);
                    // A reunião sai de um painel e entra no outro.
                    AtualizarOPainel(antes.Cliente, antes.Projeto);
                    AtualizarOPainel(p.Cliente, p.Projeto);
                    Responder(new Resposta { Id = p.Id });
                    break;
                }

                // ─────────────────────────────────────────────── atas

                case "modelos-de-ata":
                    Responder(new Resposta { Id = p.Id, Tipos = TiposDeAta() });
                    break;

                case "ler-modelo-de-ata":
                {
                    var m = ModelosDeAta.Buscar(p.Modelo)
                        ?? throw new InvalidOperationException($"tipo desconhecido: {p.Modelo}");
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        ModeloDeAta = new ModeloDeAtaAberto
                        {
                            Id = m.Id, Nome = m.Nome, Texto = m.Texto,
                            Secoes = [.. ModelosDeAta.Resumo(m).Select(x => new SecaoDoModeloResumo
                            {
                                Titulo = x.Titulo, DoApp = x.DoApp,
                            })],
                            Agrupa = m.ItensPorSecao,
                            DoUsuario = m.DoUsuario,
                            DoApp = ModelosDeAta.EhDoApp(m.Id),
                            OriginalMudou = ModelosDeAta.OriginalMudou(m.Id),
                            Original = m.DoUsuario ? ModelosDeAta.Original(m.Id) : null,
                        },
                    });
                    break;
                }

                case "salvar-modelo-de-ata":
                    ModelosDeAta.Salvar(p.Modelo ?? "", p.Texto ?? "");
                    Responder(new Resposta { Id = p.Id, Tipos = TiposDeAta() });
                    break;

                case "novo-modelo-de-ata":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Criado = ModelosDeAta.Criar(p.Modelo ?? "", p.Nome ?? ""),
                        Tipos = TiposDeAta(),
                    });
                    break;

                case "ata":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    Responder(RespostaDaAta(p.Id, onde));
                    break;
                }

                // A conferência da formalização: toda a regra mora em
                // Nucleo/Atas/RevisaoDaAta.cs, onde a suíte alcança. Aqui só
                // se repassa, e se devolve a ata como a op "ata".
                case "conferencia":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    var conferida = RevisaoDaAta.AplicarNaPasta(onde,
                        p.Mudanca ?? throw new InvalidOperationException("sem mudança"),
                        Nomes(onde), DateTimeOffset.Now);
                    if (conferida.Estado == Conferencia.Conferida) AtualizarOPainelDa(onde);
                    Responder(RespostaDaAta(p.Id, onde));
                    break;
                }

                // O degrau 1 do envio: o programa de e-mail abre com os
                // destinatários e o assunto, e a pessoa cola a ata, que a tela
                // já copiou. Sem permissão nova, e com qualquer programa. Ver
                // docs/superpowers/specs/2026-11-11-envio-e-compartilhamento-design.md §4.1.
                case "abrir-no-email":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    if (Conferencia.Ler(onde) is not { Estado: Conferencia.Conferida })
                        throw new InvalidOperationException("só a ata conferida pode ser enviada");

                    // Vazio sem conta conectada: aí o dono sai da lista pela tela.
                    string conta = MeetingRecorder.Agenda.ClienteDaAgenda.EmailDaConta();
                    var para = MeetingApp.Nucleo.Envio.Destinatarios.DaReuniao(onde, conta);
                    var achada = new MeetingApp.Nucleo.Claude.Acervo(pastaDasGravacoes).Achar(Path.GetFileName(onde));
                    string assunto = MeetingApp.Nucleo.Envio.LinkDeEmail.Assunto("ata", achada?.Titulo,
                        achada?.Quando ?? DateTime.Now);
                    var (link, fora) = MeetingApp.Nucleo.Envio.LinkDeEmail.Mailto(para, assunto);

                    // Só um mailto: sai daqui para o shell, e nunca outra coisa.
                    if (link.StartsWith("mailto:", StringComparison.Ordinal))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link)
                        { UseShellExecute = true });
                    Responder(new Resposta { Id = p.Id, Para = para, Assunto = assunto, Link = link, Fora = [.. fora] });
                    break;
                }

                // ─────────────────────────────────────────────── o projeto
                // As pendências que atravessam reuniões. A regra mora em
                // Nucleo/Projeto/; aqui só se repassa.

                case "projeto":
                    Responder(RespostaDoProjeto(p.Id, p.Cliente ?? "", p.Projeto ?? ""));
                    break;

                // O painel do projeto na pasta compartilhada, agora: é o que a
                // tela chama ao ligar a chave, para mostrar onde o arquivo ficou.
                case "atualizar-painel":
                {
                    var cfg = ConfiguracoesDoApp.Carregar();
                    if (cfg.PastaDosPaineis is not { Length: > 0 } destino)
                        throw new InvalidOperationException(
                            "escolha a pasta dos painéis compartilhados em Ajustes › Geral");
                    string cliente = p.Cliente ?? "", projeto = p.Projeto ?? "";
                    bool escreveu;
                    lock (TravaDoPainel)
                        escreveu = MeetingApp.Nucleo.Envio.PainelCompartilhado.Atualizar(pastaDasGravacoes,
                            cliente, projeto, destino, new NomesDosLados(cliente, cfg.NomeDaCasa()), DateTimeOffset.Now);
                    if (!escreveu)
                        throw new InvalidOperationException(
                            $"não deu para escrever o painel em {destino} — a pasta existe, e a planilha está fechada?");
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Arquivo = Path.Combine(destino,
                            MeetingApp.Nucleo.Envio.PainelCompartilhado.NomeBase(cliente, projeto) + ".html"),
                    });
                    break;
                }

                // O briefing antes da reunião: sem modelo, do registro do projeto,
                // por série. Ver Nucleo/Projeto/Briefing.cs.
                case "briefing":
                {
                    var registro = MeetingApp.Nucleo.Projeto.LeitorDoProjeto.Ler(pastaDasGravacoes, p.Cliente ?? "", p.Projeto ?? "");
                    var b = MeetingApp.Nucleo.Projeto.Briefing.Montar(registro, p.Projeto ?? "",
                        new NomesDosLados(p.Cliente, ConfiguracoesDoApp.Carregar().NomeDaCasa()),
                        DateOnly.FromDateTime(DateTime.Now), p.Serie is { Length: > 0 } s ? s : null);
                    Responder(new Resposta { Id = p.Id, Briefing = MeetingApp.Nucleo.Projeto.BriefingNaTela.De(b) });
                    break;
                }

                case "briefing-pendente":
                    Responder(new Resposta { Id = p.Id, BriefingPendente = _briefingPendente });
                    break;

                case "briefing-visto":
                    if (_briefingPendente is { } visto
                        && MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(visto.Cliente) == MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(p.Cliente ?? "")
                        && MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(visto.Projeto) == MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(p.Projeto ?? ""))
                        _briefingPendente = null;
                    Responder(new Resposta { Id = p.Id });
                    break;

                // O estado que o Claude propôs para um projeto em andamento: só vira
                // item o que a pessoa marcou. Ver Nucleo/Projeto/EstadoPropostoDoProjeto.cs.
                case "estado-proposto-aceitar":
                    MeetingApp.Nucleo.Projeto.EstadoPropostoDoProjeto.Aceitar(pastaDasGravacoes, p.Cliente ?? "",
                        p.Projeto ?? "", p.Aceitos ?? [], DateTimeOffset.Now);
                    AtualizarOPainel(p.Cliente, p.Projeto);
                    Responder(RespostaDoProjeto(p.Id, p.Cliente ?? "", p.Projeto ?? ""));
                    break;

                case "estado-proposto-descartar":
                    MeetingApp.Nucleo.Projeto.EstadoPropostoDoProjeto.Descartar(pastaDasGravacoes, p.Cliente ?? "", p.Projeto ?? "");
                    Responder(RespostaDoProjeto(p.Id, p.Cliente ?? "", p.Projeto ?? ""));
                    break;

                case "projeto-acao":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Painel = MeetingApp.Nucleo.Projeto.ProjetoParaTela.De(
                            MeetingApp.Nucleo.Projeto.AcoesDoProjeto.AplicarNoDisco(pastaDasGravacoes,
                                p.Cliente ?? "", p.Projeto ?? "",
                                p.MudancaDoProjeto ?? throw new InvalidOperationException("sem mudança"),
                                DateTimeOffset.Now),
                            DateOnly.FromDateTime(DateTime.Now)),
                    });
                    AtualizarOPainel(p.Cliente, p.Projeto);
                    break;

                case "sugestoes-da-conferencia":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    var c = Conferencia.Ler(onde) ?? throw new InvalidOperationException("esta ata não tem conferência");
                    var vinculo = DadosDaReuniao.Ler(onde);
                    var registro = vinculo.Cliente is { Length: > 0 } || vinculo.Projeto is { Length: > 0 }
                        ? MeetingApp.Nucleo.Projeto.LeitorDoProjeto.Ler(pastaDasGravacoes, vinculo.Cliente ?? "",
                            vinculo.Projeto ?? "", semAReuniao: Path.GetFileName(onde))
                        : MeetingApp.Nucleo.Projeto.RegistroDoProjeto.Montar([], new());
                    var dia = new MeetingApp.Nucleo.Claude.Acervo(pastaDasGravacoes).Achar(Path.GetFileName(onde))?.Quando
                              ?? DateTime.Now;
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        SugestoesDaConferencia = MeetingApp.Nucleo.Projeto.ProjetoParaTela.Sugestoes(
                            c, DateOnly.FromDateTime(dia), registro, DateOnly.FromDateTime(DateTime.Now)),
                    });
                    break;
                }

                case "usar-proposta":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    RevisaoDaAta.UsarProposta(onde, Nomes(onde));
                    // O Claude já manda as ligações que viu; a sugestão só alcança os itens sem.
                    MeetingApp.Nucleo.Projeto.LigacoesDoProjeto.SugerirNaPasta(pastaDasGravacoes, onde);
                    // A ata que era conferida voltou a rascunho: o painel deixa de vê-la.
                    AtualizarOPainelDa(onde);
                    Responder(RespostaDaAta(p.Id, onde));
                    break;
                }

                case "descartar-proposta":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    RevisaoDaAta.DescartarProposta(onde);
                    Responder(RespostaDaAta(p.Id, onde));
                    break;
                }

                case "gerar-ata":
                    GerarAta(p);
                    break;

                case "perguntar-ao-vivo":
                    await PerguntarAoVivoAsync(p);
                    break;

                case "exportar-ata":
                    Responder(new Resposta { Id = p.Id, Arquivo = ExportarAta(p) });
                    break;

                case "marcar-pendencia":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    Pendencias.MarcarNoArquivo(onde, p.Indice ?? -1, p.Texto ?? "", p.Feita == true);
                    Responder(new Resposta { Id = p.Id });
                    break;
                }

                case "customizar-tipo-de-ata":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Arquivo = ModelosDeAta.Customizar(p.Modelo ?? ""),
                    });
                    break;

                // Volta ao original os tipos do app, e apaga os criados pelo usuário.
                case "restaurar-tipo-de-ata":
                    ModelosDeAta.VoltarAoOriginal(p.Modelo ?? "");
                    Responder(new Resposta { Id = p.Id, Tipos = TiposDeAta() });
                    break;

                // ─────────────────────────────────── notas da reunião

                case "notas":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Notas = Notas.Ler(onde),
                        Termos = Notas.TermosSugeridos(Notas.Ler(onde)),
                    });
                    break;
                }

                case "salvar-notas":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    Notas.Salvar(onde, p.Conteudo);
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Termos = Notas.TermosSugeridos(p.Conteudo ?? ""),
                    });
                    break;
                }

                case "capturar-tela":
                    // Quem tira o print é a Aplicacao, que tem a janela e a
                    // bandeja; a linha chega à página pelo evento "captura".
                    gravador.PedirCaptura();
                    Responder(new Resposta { Id = p.Id });
                    break;

                case "salvar-imagem":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    if (p.Conteudo is not { Length: > 0 } base64)
                        throw new InvalidOperationException("sem imagem");
                    // Sem criar a pasta: as notas criam a delas de propósito,
                    // mas uma imagem para uma gravação apagada é um diretório
                    // novo com um arquivo solto que ninguém vai achar.
                    if (!Directory.Exists(onde))
                        throw new InvalidOperationException("a gravação não existe mais");

                    byte[] bytes;
                    try { bytes = Convert.FromBase64String(base64); }
                    catch (FormatException) { throw new InvalidOperationException("imagem ilegível"); }

                    string nome = p.Segundos is { } s
                        ? Capturas.NomeNoMomento("imagem", s) : "imagem";
                    string caminho = Capturas.Guardar(onde, bytes, nome);
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Captura = new CapturaJson
                        {
                            Gravacao = onde,
                            Caminho = caminho,
                            Linha = Capturas.LinhaDaNota(caminho, p.Segundos, "imagem"),
                        },
                    });
                    break;
                }

                // ─────────────────────────────── quem estava (UI-12)

                case "ler-nomes":
                    await LerNomesAsync(p);
                    break;

                // O print com o arquivo selecionado no Explorer: é onde a pessoa
                // descobre o que o botão guardou, e de onde ela o copia.
                case "mostrar-imagem":
                {
                    var (_, imagem) = ImagemDasNotas(p);
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                        "explorer.exe", $"/select,\"{imagem}\"") { UseShellExecute = true });
                    Responder(new Resposta { Id = p.Id });
                    break;
                }

                case "salvar-participantes":
                {
                    if (p.Gravacao is not { Length: > 0 } onde || !Directory.Exists(onde))
                        throw new InvalidOperationException("a gravação não existe mais");
                    Participantes.Juntar(onde, p.Nomes ?? []);
                    Responder(new Resposta { Id = p.Id, Participantes = Participantes.Ler(onde) });
                    break;
                }

                case "participantes":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Participantes = Participantes.Sugestoes(onde, ConvidadosEmCurso(onde)),
                    });
                    break;
                }

                case "reuniao":
                {
                    if (p.Gravacao is not { Length: > 0 } onde)
                        throw new InvalidOperationException("sem gravação");
                    var d = DadosDaReuniao.Ler(onde);
                    Responder(new Resposta
                    {
                        Id = p.Id, Cliente = d.Cliente, Projeto = d.Projeto, TipoDeReuniao = d.Tipo,
                    });
                    break;
                }

                case "salvar-projeto":
                    // Cliente e projeto novos nascem aqui: digitar um nome
                    // inédito e transcrever é o fluxo do app Python que o
                    // usuário pediu para manter.
                    _projetos.Salvar(p.Cliente ?? "", p.Projeto ?? "",
                                     p.Prefs ?? new PreferenciasDoProjeto());
                    Responder(new Resposta { Id = p.Id, Clientes = MapaDeClientes() });
                    break;

                case "config":
                    Responder(new Resposta { Id = p.Id, Config = ConfiguracoesDoApp.Carregar() });
                    break;

                case "diagnostico":
                    // Fora da thread da UI: o nvidia-smi é um processo filho, e
                    // esperar por ele aqui congelaria a janela por até 5 s na
                    // máquina em que ele estiver lento.
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Diagnostico = await Task.Run(() =>
                            Diagnostico.Coletar(ConfiguracoesDoApp.Carregar(), pastaDasGravacoes)),
                    });
                    break;

                case "escolher-pasta":
                    Responder(new Resposta { Id = p.Id, Pasta = EscolherPasta(p.Pasta) });
                    break;

                // Renomear leva as reuniões junto (UI-10): o vínculo de cada uma, o
                // arquivo do projeto e a proposta do Claude. Recusado — nome em uso,
                // alvo sumido —, a exceção diz por quê e nada no disco mudou; não
                // responder "ok" com nada feito é o que impede a tela de ir para o
                // outro (revisão final do 4a). Um arquivo preso no meio vira a frase
                // RenomeacaoDeProjetos.ArquivoEmUso, e o cadastro fica no nome antigo
                // para a pessoa tentar de novo.
                case "renomear-cliente":
                {
                    int movidas = MeetingApp.Nucleo.Projeto.RenomeacaoDeProjetos.RenomearCliente(
                        pastaDasGravacoes, _projetos, p.Cliente ?? "", p.Nome ?? "");
                    // O painel compartilhado de cada projeto passa a sair com o nome novo.
                    string novoCliente = (p.Nome ?? "").Trim();
                    foreach (string projeto in _projetos.ListarProjetos(novoCliente))
                        AtualizarOPainel(novoCliente, projeto);
                    Responder(new Resposta { Id = p.Id, Clientes = MapaDeClientes(), Texto = ReunioesQueForamJunto(movidas) });
                    break;
                }

                case "renomear-projeto":
                {
                    int movidas = MeetingApp.Nucleo.Projeto.RenomeacaoDeProjetos.RenomearProjeto(
                        pastaDasGravacoes, _projetos, p.Cliente ?? "", p.Projeto ?? "", p.Nome ?? "");
                    AtualizarOPainel(p.Cliente, (p.Nome ?? "").Trim());
                    Responder(new Resposta { Id = p.Id, Clientes = MapaDeClientes(), Texto = ReunioesQueForamJunto(movidas) });
                    break;
                }

                // Junta um projeto em outro: as reuniões, o que aconteceu fora de
                // reunião e o vocabulário; o nome do que some vira o tipo de reunião.
                case "juntar-projetos":
                {
                    int movidas = MeetingApp.Nucleo.Projeto.JuncaoDeProjetos.Juntar(pastaDasGravacoes, _projetos,
                        (p.Cliente ?? "", p.Projeto ?? ""), (p.DestinoCliente ?? "", p.DestinoProjeto ?? ""),
                        p.TipoDeReuniao);
                    Responder(new Resposta
                    {
                        Id = p.Id, Clientes = MapaDeClientes(),
                        Texto = movidas == 1 ? "1 reunião mudou de projeto." : $"{movidas} reuniões mudaram de projeto.",
                    });
                    break;
                }

                case "apagar-cliente":
                    _projetos.ApagarCliente(p.Cliente ?? "");
                    Responder(new Resposta { Id = p.Id, Clientes = MapaDeClientes() });
                    break;

                case "apagar-projeto":
                    _projetos.ApagarProjeto(p.Cliente ?? "", p.Projeto ?? "");
                    Responder(new Resposta { Id = p.Id, Clientes = MapaDeClientes() });
                    break;

                case "apagar-gravacao":
                {
                    // O vínculo é lido antes: depois de apagada, a pasta não diz mais de que projeto era.
                    var vinculo = p.Gravacao is { Length: > 0 } apagada ? DadosDaReuniao.Ler(apagada) : new DadosDaReuniao();
                    ApagarGravacao(p.Gravacao);
                    AtualizarOPainel(vinculo.Cliente, vinculo.Projeto);
                    Responder(new Resposta { Id = p.Id, Gravacoes = Listar() });
                    break;
                }

                case "catalogo":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Catalogo = Catalogo.Listar(ConfiguracoesDoApp.Carregar()),
                        Diarizadores =
                            [.. Motores.AoLadoDoExecutavel().ModelosDeDiarizacao()],
                    });
                    break;

                case "baixar-pacote":
                    await BaixarPacoteAsync(p);
                    break;

                case "atualizacao":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Atualizacao = await Atualizacao.ProcurarAsync(
                            ConfiguracoesDoApp.Carregar(), ct: CancellationToken.None),
                    });
                    break;

                // A conexão com o Claude Desktop: uma entrada no arquivo dele, que
                // o abre como PulseMeet.exe --mcp. Ver docs/INTEGRACAO-CLAUDE.md.
                case "claude":
                    Responder(new Resposta { Id = p.Id, Claude = EstadoDoClaude() });
                    break;

                case "conectar-claude":
                case "desconectar-claude":
                {
                    string arquivo = ConexaoComClaude.ArquivoDeConfiguracao()
                        ?? throw new InvalidOperationException(
                            "O Claude Desktop não está instalado nesta conta do Windows.");
                    if (p.Op == "conectar-claude")
                        ConexaoComClaude.Conectar(arquivo, Executavel());
                    else
                        ConexaoComClaude.Desconectar(arquivo);
                    Responder(new Resposta { Id = p.Id, Claude = EstadoDoClaude() });
                    break;
                }

                case "motor-de-ata":
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        MotorDeAta = PacoteDoMotorDeAta.Estado(),
                    });
                    break;

                case "baixar-motor-de-ata":
                    // 641 MB de duas releases do GitHub, extraídos em
                    // motores/ata/bin. Ver PacoteDoMotorDeAta.
                    await PacoteDoMotorDeAta.BaixarAsync(
                        (fracao, texto) => Responder(new Resposta
                        {
                            Id = p.Id,
                            Tipo = "progresso",
                            Etapa = "baixando",
                            Fracao = fracao,
                            Texto = texto,
                        }),
                        CancellationToken.None);
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        MotorDeAta = PacoteDoMotorDeAta.Estado(),
                    });
                    break;

                case "remover-pacote":
                    RemoverPacote(p.Modelo);
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Catalogo = Catalogo.Listar(ConfiguracoesDoApp.Carregar()),
                    });
                    break;

                case "vozes":
                    ResponderVozes(p.Id);
                    break;

                // As ops da tela de vozes levam o criada_em da amostra que a
                // tela mostrou; se o índice já é outra, nada muda e a tela
                // ouve por quê (Vozes.Achar).
                case "aprovar-voz":
                    ResponderVozes(p.Id, new Vozes().Aprovar(p.Pessoa ?? "", p.Indice ?? -1, p.CriadaEm));
                    break;

                case "esquecer-voz":
                    ResponderVozes(p.Id, new Vozes().Esquecer(p.Pessoa ?? "", p.Indice ?? -1, p.CriadaEm));
                    break;

                case "mover-voz":
                    ResponderVozes(p.Id, new Vozes().Mover(p.Pessoa ?? "", p.Indice ?? -1, p.Nome ?? "", p.CriadaEm));
                    break;

                case "apagar-voz":
                    ResponderVozes(p.Id, new Vozes().Apagar(p.Pessoa ?? "", p.Amostras),
                                   $"o perfil de {p.Pessoa} mudou desde que a tela o mostrou; nada foi apagado");
                    break;

                case "juntar-vozes":
                    // Duas grafias do mesmo nome viram dois perfis, e dois
                    // perfis reconhecem pior que um: o centroide de cada um é
                    // mais fraco. Ver Vozes.Juntar.
                    int juntadas = new Vozes().Juntar(p.Pessoa ?? "", p.Nome ?? "", p.Amostras);
                    ResponderVozes(p.Id, p.Amostras is null || juntadas > 0,
                                   $"o perfil de {p.Pessoa} mudou desde que a tela o mostrou; nada foi juntado");
                    break;

                case "salvar-config":
                    p.Config?.Salvar();
                    // **Desligar a chave devolve a placa na hora.** Sem isto, a
                    // pessoa desliga porque precisa da máquina para outra coisa
                    // e o processo de 3,2 GB continua lá até a gravação parar —
                    // que é o oposto do que ela pediu ao desligar.
                    if (ConfiguracoesDoApp.Carregar() is { ModeloQuente: false })
                    {
                        _motorQuente?.Dispose();
                        _motorQuente = null;
                    }
                    Responder(new Resposta { Id = p.Id, Config = ConfiguracoesDoApp.Carregar() });
                    break;

                case "exportar":
                {
                    var (arquivo, copia) = Exportar(p);
                    Responder(new Resposta { Id = p.Id, Arquivo = arquivo, Copia = copia });
                    break;
                }

                case "aprender-voz":
                    await AprenderVozAsync(p);
                    break;

                case "salvar-transcricao":
                    SalvarTranscricao(p.Gravacao, p.Conteudo);
                    Responder(new Resposta { Id = p.Id });
                    break;

                // Os três lugares que abrem uma reunião pedem isto, e só eles: é
                // a hora de anotar qual é "esta reunião" para o Claude
                // (Nucleo/Claude/ReuniaoAberta.cs).
                case "transcricao":
                {
                    string? texto = LerTranscricao(p.Gravacao);
                    if (texto is not null) ReuniaoAberta.Marcar(p.Gravacao!);
                    Responder(new Resposta { Id = p.Id, Transcricao = texto });
                    break;
                }

                // O que a legenda ao vivo deixou para ler. **Não é transcrição**
                // e não entra no lugar dela: serve para conferir, antes de
                // gastar a placa, se o que foi dito está lá.
                case "legenda-gravada":
                    // **Os trechos ganham dos turnos quando existem.** Eles
                    // carregam falante, e é isso que a separação produziu; os
                    // turnos são a vista antiga, de antes de haver falante.
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        LegendaFalantes = p.Gravacao is { Length: > 0 } gf
                            ? LegendaAoVivo.Ler(gf)?.FalantesProntos : null,
                        LegendaGravada = p.Gravacao is { Length: > 0 } g
                            ? FalasDaLegenda(LegendaAoVivo.Ler(g)) : null,
                    });
                    break;

                // Não espera o pipeline: responde "aceita" na hora, e o
                // andamento passa a fluir pelo canal de eventos. É o que faz a
                // transcrição sobreviver a trocar de tela — quem desenha a barra
                // deixa de ser o dono da promessa (FASE3.md §2).
                case "transcrever":
                    Transcrever(p);
                    break;

                case "transcricoes":
                    Responder(new Resposta { Id = p.Id, Transcricoes = Instantaneo() });
                    break;

                // Só pede para parar; quem tira do registro é a tarefa que
                // estava rodando, quando os motores de fato morrerem.
                case "cancelar-transcricao":
                    _transcricoes.Cancelar(p.Gravacao);
                    Responder(new Resposta { Id = p.Id, Transcricoes = Instantaneo() });
                    break;

                case "esquecer-transcricao":
                    _transcricoes.EsquecerUltimo();
                    Responder(new Resposta { Id = p.Id, Transcricoes = Instantaneo() });
                    break;

                // ─────────────────────────────────── gravador
                //
                // Todas devolvem o estado inteiro, e não um "ok": a tela desenha
                // do estado que recebeu, e uma resposta vazia a obrigaria a
                // adivinhar o que mudou — ou a pedir de novo logo em seguida.

                case "gravador":
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "gravar":
                    // A prévia NÃO é ligada aqui: quem avisa é o próprio
                    // gravador, pelo AoComecar. Gravar tem três portas — este
                    // botão, o ícone da bandeja e o menu dela — e pendurar-se
                    // numa delas é pendurar-se em nenhuma. Ver Gravador.AoComecar.
                    gravador.Iniciar();
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "parar-gravacao":
                    gravador.Parar();
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "aovivo":
                    // A tela pergunta ao montar, e recebe DUAS coisas: o motivo,
                    // quando a prévia não pode acontecer, e o que já aconteceu —
                    // porque o Gravador pode ser aberto no minuto 20, e os blocos
                    // de antes já passaram pelo canal de eventos.
                    // **E o modo**, porque a tela não pode adivinhá-lo. A dica
                    // do painel estava cravada em "blocos de 3 minutos" e mentia
                    // quando a legenda era o que rodava — visto em uso em
                    // 14/09/2026, com a legenda desligada e a tela prometendo
                    // blocos que também não vinham.
                    var cfgAv = ConfiguracoesDoApp.Carregar();
                    var motoresAv = Motores.AoLadoDoExecutavel();
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        AoVivoModo = cfgAv.LegendaAoVivo ? "legenda"
                                   : cfgAv.TranscricaoAoVivo ? "bloco" : "nada",
                        AoVivoImpedimento = cfgAv.LegendaAoVivo
                            ? LegendaAoVivo.OQueImpede(motoresAv, cfgAv)
                            : cfgAv.TranscricaoAoVivo
                                ? SessaoAoVivo.OQueImpede(motoresAv, cfgAv)
                                : "a legenda ao vivo está desligada em Ajustes › Gravador.",
                        AoVivoAte = [.. (_aoVivo?.Entregues ?? []).Select(Resumir)],
                        LegendaAte = HistoricoDaLegenda(),
                        PerguntarImpedimento = PerguntaDaReuniao.OQueImpede(
                            cfgAv, CaminhosDoMotorDeAta.AoLadoDoExecutavel(cfgAv.ModeloParaPergunta)),
                    });
                    break;

                case "mutar":
                    gravador.AlternarMudo();
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "dispositivos":
                    Responder(new Resposta { Id = p.Id, Dispositivos = Disponiveis(gravador) });
                    break;

                case "escolher-dispositivo":
                    gravador.EscolherDispositivo(p.Faixa ?? "mic",
                        p.Dispositivo is { Length: > 0 } ? p.Dispositivo : null);
                    Responder(new Resposta
                    {
                        Id = p.Id,
                        Gravador = Instantaneo(gravador),
                        Dispositivos = Disponiveis(gravador),
                    });
                    break;

                case "pasta-das-gravacoes":
                    DefinirPastaDasGravacoes(p.Pasta);
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "notificacoes":
                    if ((p.Ligado ?? true) != gravador.Estado.NotificacoesLigadas)
                        gravador.AlternarNotificacoes();
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                // O painel dos projetos: contagens do registro de cada projeto e a
                // próxima reunião da agenda nos 7 dias seguintes.
                case "painel-de-projetos":
                    Responder(await PainelDeProjetosAsync(p.Id));
                    break;

                case "agenda-proximas":
                    Responder(new Resposta { Id = p.Id, Proximas = await ProximasAsync() });
                    break;

                case "fixar-evento":
                    gravador.Fixar(p.Evento);
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "usar-agenda":
                    gravador.UsarAgenda(p.Ligado ?? true);
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "sincronizar-mute":
                    gravador.SincronizarMute(p.Ligado ?? false);
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "sincronizar-mute-navegador":
                    gravador.SincronizarMuteNoNavegador(p.Ligado ?? false);
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                // O Chrome pede a pasta num diálogo próprio ("Carregar sem
                // compactação"); abri-la no Explorer é o jeito de copiar o
                // caminho sem digitar.
                case "mostrar-extensao":
                    if (Directory.Exists(Bandeja.Gravador.PastaDaExtensao))
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                            "explorer.exe", $"\"{Bandeja.Gravador.PastaDaExtensao}\"") { UseShellExecute = true });
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "conectar-agenda":
                    // Abre o navegador e volta na hora: a autorização acontece
                    // fora do app, e travar a tela até o usuário terminar de
                    // clicar num site seria travá-la por minutos.
                    gravador.Autorizar();
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                case "desconectar-agenda":
                    MeetingRecorder.Agenda.ClienteDaAgenda.Desconectar();
                    Responder(new Resposta { Id = p.Id, Gravador = Instantaneo(gravador) });
                    break;

                default:
                    Responder(new Resposta { Id = p.Id, Erro = $"operação desconhecida: {p.Op}" });
                    break;
            }
        }
        catch (Exception e)
        {
            // A página precisa poder mostrar o erro; derrubar a janela por causa
            // de uma pasta ilegível seria pior que a falha original.
            Responder(new Resposta { Id = p.Id, Erro = e.Message });
        }
    }

    // ───────────────────────────────────────────────── quem estava (UI-12)

    /// <summary>
    /// Os convidados da gravação em curso, que ainda não têm <c>meta.json</c>;
    /// nulo para as outras, que o têm.
    /// </summary>
    private List<string>? ConvidadosEmCurso(string pasta) =>
        gravador.Estado.Gravando && gravador.PastaAtual is { } atual
        && string.Equals(Path.GetFullPath(atual), Path.GetFullPath(pasta), StringComparison.OrdinalIgnoreCase)
            ? gravador.Evento?.NomesDosParticipantes() ?? []
            : null;

    /// <summary>
    /// A imagem das notas que a página pediu, como caminho no disco.
    /// </summary>
    /// <remarks>
    /// Só imagens da reunião: o caminho vem da página, e a página não manda o
    /// motor ler, nem o Explorer abrir, arquivo fora de <c>capturas/</c>.
    /// </remarks>
    private static (string Gravacao, string Imagem) ImagemDasNotas(Pedido p)
    {
        if (p.Gravacao is not { Length: > 0 } onde)
            throw new InvalidOperationException("sem gravação");
        if (p.Texto is not { Length: > 0 } relativo
            || !relativo.StartsWith(Capturas.Pasta + "/", StringComparison.Ordinal)
            || relativo.Contains("..") || relativo.Contains('\\')
            || relativo.IndexOf('/', Capturas.Pasta.Length + 1) >= 0)
            throw new InvalidOperationException("essa imagem não é das notas desta reunião");

        string imagem = Path.Combine(onde, Capturas.Pasta, relativo[(Capturas.Pasta.Length + 1)..]);
        if (!File.Exists(imagem)) throw new InvalidOperationException("a imagem não está mais na pasta");
        return (onde, imagem);
    }

    /// <summary>
    /// Lê os nomes de uma imagem das notas. Dois minutos de prazo: subir o
    /// Python e ler um print leva uns 5 s, e um motor que não respondeu em dois
    /// minutos não vai responder.
    /// </summary>
    private async Task LerNomesAsync(Pedido p)
    {
        var (onde, imagem) = ImagemDasNotas(p);
        var convidados = ConvidadosEmCurso(onde) ?? ConvidadosDaAgenda.Ler(onde).Nomes;
        using var prazo = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        NomesDoPrint.Leitura leitura;
        try
        {
            leitura = await LeitorDeNomes.LerAsync(Motores.AoLadoDoExecutavel(), imagem, convidados, prazo.Token);
        }
        catch (OperationCanceledException)
        {
            throw new InvalidOperationException("o leitor de nomes não respondeu em dois minutos");
        }

        var guardados = Participantes.Ler(onde);
        Responder(new Resposta
        {
            Id = p.Id,
            PareceReuniao = leitura.PareceReuniao,
            NomesLidos = [.. leitura.Nomes.Select(n => new NomeLidoJson
            {
                Nome = n.Convidado ?? n.Nome,
                Original = n.Original,
                Convidado = n.Convidado,
                Guardado = guardados.Contains(n.Convidado ?? n.Nome, StringComparer.OrdinalIgnoreCase),
            })],
        });
    }

    // ───────────────────────────────────────────────────────── gravador

    /// <summary>
    /// O evento empurrado à página: o mesmo estado, com <c>id</c> zero.
    /// </summary>
    /// <remarks>
    /// Zero porque não responde a pedido nenhum, e a página casa pedidos e
    /// respostas pelo id — um id inventado casaria com uma promessa alheia. O
    /// <c>tipo</c> é o que a <c>ponte.js</c> usa para roteá-lo aos assinantes em
    /// vez de a uma promessa.
    /// </remarks>
    public static string EventoDoGravador(Bandeja.Gravador g) =>
        JsonSerializer.Serialize(
            new Resposta { Id = 0, Tipo = "gravador", Gravador = Instantaneo(g) },
            PonteJson.Default.Resposta);

    private static EstadoDoGravador Instantaneo(Bandeja.Gravador g)
    {
        var faixas = new List<FaixaAoVivo>();
        foreach (var c in g.Capturas)
            faixas.Add(new FaixaAoVivo
            {
                Nome = c.Stats.Nome,
                Dispositivo = c.NomeDispositivo,
                Nivel = c.Nivel,
                JaOuviu = c.Stats.JaOuviu,
                Mudo = c.Mudo,
                SilencioS = c.Stats.SilencioAtualS,
                Desconectado = c.Desconectado,
                Falha = c.FalhaDeEscrita ? c.MotivoDaFalha : null,
            });

        return new EstadoDoGravador
        {
            Gravando = g.Estado.Gravando,
            Mudo = g.Estado.Mudo,
            MudoHaS = g.Estado.MudoHaS(DateTime.UtcNow),
            Cor = g.Estado.Cor.ToString().ToLowerInvariant(),
            Status = g.Estado.TextoDeStatus(g.DuracaoAtual, null).Split('\n')[0],
            DuracaoS = g.DuracaoAtual,
            Pasta = g.PastaDeSaida,
            // Só enquanto grava: o PastaAtual guarda também a da última
            // gravação, e oferecer o bloco de notas depois de parar faria
            // escrever numa reunião que já acabou sem a tela dizer qual é.
            Gravacao = g.Estado.Gravando ? g.PastaAtual : null,
            Titulo = g.Evento?.Titulo,
            Participantes = g.Evento?.NomesDosParticipantes().ToList(),
            Fixado = g.Fixado?.Id,
            Notificacoes = g.Estado.NotificacoesLigadas,
            UsarAgenda = g.Cfg.UseCalendar,
            AgendaConfigurada = MeetingRecorder.Agenda.ClienteDaAgenda.EstaConfigurado(),
            Conta = MeetingRecorder.Agenda.ClienteDaAgenda.EstaAutorizado()
                ? MeetingRecorder.Agenda.ClienteDaAgenda.EmailDaConta() : null,
            SincronizarMute = g.Cfg.SincronizarMute,
            Teams = g.SituacaoDoTeams,
            SincronizarMuteNoNavegador = g.Cfg.SincronizarMuteNoNavegador,
            Navegador = g.SituacaoDoNavegador,
            NavegadorApp = g.AppNoNavegador,
            Extensao = Directory.Exists(Bandeja.Gravador.PastaDaExtensao)
                ? Bandeja.Gravador.PastaDaExtensao : null,
            Faixas = faixas,
            AtalhoDeCaptura = g.Estado.Gravando ? g.AtalhoDeCaptura : null,
            GravandoTela = g.GravandoTela,
        };
    }

    /// <summary>
    /// O print que entrou nas notas, empurrado à página — ou o motivo de não ter
    /// entrado.
    /// </summary>
    /// <remarks>
    /// Evento, e não resposta: o atalho é apertado com outra janela na frente, e
    /// ninguém na página pediu nada. O botão da tela usa o mesmo caminho, para
    /// haver um jeito só de a linha chegar ao campo das notas.
    /// </remarks>
    public static string EventoDaCaptura(CapturaJson? captura, string? erro) =>
        JsonSerializer.Serialize(
            new Resposta { Id = 0, Tipo = "captura", Captura = captura, Erro = erro },
            PonteJson.Default.Resposta);

    /// <summary>
    /// Pergunta as próximas reuniões ao Google e as traduz para a tela.
    /// </summary>
    /// <remarks>
    /// Nunca lança — o <see cref="MeetingRecorder.Agenda.ClienteDaAgenda"/> já
    /// converte falha em status, e a tela mostra o motivo no lugar da lista.
    /// </remarks>
    private async Task<ProximasReunioes> ProximasAsync()
    {
        var r = await gravador.ProximasAsync();
        return new ProximasReunioes
        {
            Status = r.Status.ToString().ToLowerInvariant(),
            Detalhe = r.Detalhe is { Length: > 0 } ? r.Detalhe : null,
            PreDefinido = r.PreDefinido,
            Eventos = [.. r.Eventos.Select(e => new ReuniaoDaAgenda
            {
                Id = e.Id,
                Titulo = e.Titulo,
                Inicio = e.Inicio?.ToString("yyyy-MM-ddTHH:mm:sszzz"),
                Fim = e.Fim?.ToString("yyyy-MM-ddTHH:mm:sszzz"),
                Participantes = e.NomesDosParticipantes().Count,
                Organizador = e.Organizador,
            })],
        };
    }

    /// <summary>
    /// Monta a resposta do painel dos projetos. Sem autorização da agenda não
    /// toca a rede ("desconectada"); falha da agenda — ou demora além de 3 s —
    /// vira "falhou" e nenhuma próxima reunião, e a resposta nunca carrega erro
    /// por causa dela.
    /// </summary>
    /// <remarks>
    /// Uma busca só cobre os 7 dias (<c>DoIntervaloAsync</c>). Entram os projetos
    /// do cadastro, os que só as gravações conhecem (renomeado, apagado com as
    /// reuniões ficando, posto pelo chip da reunião) e os que um evento aponta —
    /// e estes saem das gravações, então já estão entre aqueles.
    /// <para>
    /// <b>O acervo é lido uma vez</b> (<see cref="MeetingApp.Nucleo.Claude.Acervo.Listar"/>):
    /// as contagens de todos os projetos e o casamento da agenda correm sobre a
    /// mesma lista em memória. Uma leitura por projeto e uma varredura por evento
    /// custavam 268 s no acervo do dono, pelo WSL; uma leitura só, 17 s
    /// (<see cref="MeetingApp.Nucleo.Projeto.LeitorDoProjeto.PorProjeto"/>).
    /// </para>
    /// <para>
    /// A agenda tem orçamento próprio: as contagens são locais, e um Google
    /// pendurado (o <c>_http</c> espera 10 s) não pode segurar o painel. A
    /// leitura do disco corre em <c>Task.Run</c>, como nas outras ops pesadas,
    /// para não ocupar a thread da mensagem, e em paralelo com a agenda.
    /// </para>
    /// </remarks>
    private async Task<Resposta> PainelDeProjetosAsync(int id)
    {
        var hoje = DateOnly.FromDateTime(DateTime.Now);
        static (string, string) Chave(string c, string p) =>
            (MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(c), MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(p));

        // Primeiro dispara a agenda, para a espera dela e a leitura do disco se sobreporem.
        Task<MeetingRecorder.Agenda.Proximas>? busca = null;
        MeetingRecorder.Agenda.ClienteDaAgenda? agenda = null;
        CancellationTokenSource? orcamento = null;
        if (MeetingRecorder.Agenda.ClienteDaAgenda.EstaAutorizado())
        {
            agenda = new MeetingRecorder.Agenda.ClienteDaAgenda();
            orcamento = new CancellationTokenSource(TimeSpan.FromSeconds(3));
            var agora = DateTimeOffset.Now;
            busca = agenda.DoIntervaloAsync(agora, agora.AddDays(7), orcamento.Token);
        }

        var (reunioes, lidos) = await Task.Run(() =>
        {
            var lista = new MeetingApp.Nucleo.Claude.Acervo(pastaDasGravacoes).Listar();
            var cadastrados = new List<(string Cliente, string Projeto)>();
            foreach (string c in _projetos.ListarClientes())
                foreach (string pr in _projetos.ListarProjetos(c))
                    cadastrados.Add((c, pr));
            return (lista, MeetingApp.Nucleo.Projeto.LeitorDoProjeto.PorProjeto(pastaDasGravacoes, lista, cadastrados)
                .Select(x => (x.Cliente, x.Projeto, Resumo: MeetingApp.Nucleo.Projeto.ResumoDoProjeto.De(x.Registro, hoje)))
                .ToList());
        });

        string agendaStatus = "desconectada";
        Dictionary<(string, string), DateTimeOffset> proximas = [];
        var apontados = new Dictionary<(string, string), MeetingApp.Nucleo.Projeto.ProjetoDoEvento>();
        if (busca is not null)
        {
            try
            {
                var r = await busca;
                if (r.Status is MeetingRecorder.Agenda.StatusDaAgenda.Ok or MeetingRecorder.Agenda.StatusDaAgenda.SemEvento)
                {
                    agendaStatus = "ok";
                    var eventos = r.Eventos.Where(e => e.Inicio is not null)
                        .Select(e => new MeetingApp.Nucleo.Projeto.EventoParaOPainel(e.Id, e.Titulo, e.Inicio!.Value)).ToList();
                    // Sobre a lista já lida; o memo poupa a série da reunião achada,
                    // que é a única leitura do disco do casamento.
                    proximas = await Task.Run(() =>
                    {
                        var memo = new Dictionary<(string, string), MeetingApp.Nucleo.Projeto.ProjetoDoEvento?>();
                        return MeetingApp.Nucleo.Projeto.ResumoDoProjeto.ProximaPorProjeto(eventos, e =>
                        {
                            if (!memo.TryGetValue((e.Id, e.Titulo), out var achado))
                                memo[(e.Id, e.Titulo)] = achado =
                                    MeetingApp.Nucleo.Projeto.ProjetoDaAgenda.Achar(reunioes, e.Id, e.Titulo);
                            if (achado is not null) apontados[Chave(achado.Cliente, achado.Projeto)] = achado;
                            return achado;
                        });
                    });
                }
                else agendaStatus = "falhou";
            }
            catch (Exception)
            {
                agendaStatus = "falhou";
            }
            finally
            {
                orcamento!.Dispose();
                agenda!.Dispose();
            }
        }

        var projetos = new List<ProjetoDoPainel>();
        var vistos = new HashSet<(string, string)>();
        ProjetoDoPainel Montar(string c, string pr, MeetingApp.Nucleo.Projeto.ResumoDoProjeto resumo, (string, string) chave) => new()
        {
            Cliente = c, Projeto = pr,
            AbertasCliente = resumo.AbertasCliente, AbertasNossas = resumo.AbertasNossas, Vencidas = resumo.Vencidas,
            Proxima = proximas.TryGetValue(chave, out var quando)
                ? quando.ToString("yyyy-MM-ddTHH:mm:sszzz", System.Globalization.CultureInfo.InvariantCulture) : null,
        };
        foreach (var (c, pr, resumo) in lidos)
        {
            var chave = Chave(c, pr);
            vistos.Add(chave);
            projetos.Add(Montar(c, pr, resumo, chave));
        }
        // O projeto que um evento aponta sai de uma gravação, e o PorProjeto já o
        // trouxe; isto só guarda a promessa de que ele não some se um dia o
        // casamento achar projeto por outro caminho. Em memória: não relê o acervo.
        foreach (var (chave, achado) in apontados.Where(x => !vistos.Contains(x.Key)))
            projetos.Add(Montar(achado.Cliente, achado.Projeto, MeetingApp.Nucleo.Projeto.ResumoDoProjeto.De(
                MeetingApp.Nucleo.Projeto.LeitorDoProjeto.Ler(pastaDasGravacoes, reunioes, achado.Cliente, achado.Projeto), hoje), chave));
        return new Resposta { Id = id, Agenda = agendaStatus, Projetos = projetos };
    }

    private static DispositivosDisponiveis Disponiveis(Bandeja.Gravador g)
    {
        var cat = g.Dispositivos.Atual;
        static List<DispositivoResumo> Mapear(
            IReadOnlyList<MeetingRecorder.Capture.Dispositivo> lista) =>
            [.. lista.Select(d => new DispositivoResumo
            {
                Id = d.Id, Nome = d.Nome, Padrao = d.EhPadrao,
            })];

        return new DispositivosDisponiveis
        {
            Entradas = Mapear(cat.Entradas),
            Saidas = Mapear(cat.Saidas),
            MicId = g.Cfg.MicId,
            LoopbackId = g.Cfg.LoopbackId,
            // As janelas de reunião primeiro: são a escolha de quem grava
            // reunião, e os monitores são o caminho para todo o resto.
            Telas = [
                new DispositivoResumo
                {
                    Id = MeetingRecorder.Core.FonteAutomatica.Fonte,
                    Nome = "Automático: a reunião que estiver aberta",
                },
                new DispositivoResumo
                {
                    Id = MeetingRecorder.Core.JanelaDaReuniao.Fonte,
                    Nome = "A janela da reunião (Meet, Teams ou Zoom no navegador)",
                },
                new DispositivoResumo
                {
                    Id = MeetingRecorder.Core.ReuniaoDoZoom.Fonte,
                    Nome = "A janela da reunião (Zoom)",
                },
                .. Nativo.Monitores.Listar().Select((m, i) => new DispositivoResumo
                {
                    Id = m.Id, Nome = Nativo.Monitores.Nome(m, i), Padrao = m.Principal,
                }),
            ],
            TelaId = g.Cfg.MonitorDaTela,
        };
    }

    /// <summary>
    /// Troca a pasta onde o gravador salva — a mesma que o app lê.
    /// </summary>
    /// <remarks>
    /// Confere a escrita antes de aceitar, como o menu da bandeja: descobrir que
    /// a pasta é somente leitura no meio de uma reunião seria tarde demais. Uma
    /// pasta vazia restaura o padrão.
    /// </remarks>
    private void DefinirPastaDasGravacoes(string? pasta)
    {
        if (gravador.Estado.Gravando)
            throw new InvalidOperationException(
                "não dá para trocar a pasta durante uma gravação");

        if (gravador.PastaForcada is not null)
            throw new InvalidOperationException(
                "esta sessão foi aberta com --gravacoes; a pasta está fixa");

        if (pasta is { Length: > 0 } && !Bandeja.Bandeja.PodeEscrever(pasta, out string? erro))
            throw new InvalidOperationException($"não dá para escrever nessa pasta: {erro}");

        gravador.DefinirPastaDeSaida(pasta);
    }

    // ──────────────────────────────────────────────────── transcrições

    /// <summary>O registro como a página o vê.</summary>
    private EstadoDasTranscricoes Instantaneo() => new()
    {
        Atual = Resumir(_transcricoes.Atual),
        Ultimo = Resumir(_transcricoes.Ultimo),
    };

    private static TranscricaoResumo? Resumir(TrabalhoDeTranscricao? t) => t is null ? null : new()
    {
        Gravacao = t.Gravacao,
        Nome = t.Nome,
        Tarefa = t.Tarefa,
        Etapa = t.Etapa,
        Fracao = t.Fracao,
        Texto = t.Texto,
        ComecouEm = t.ComecouEm.ToString("o"),
        Terminou = t.Terminou,
        Erro = t.Erro,
        Cancelada = t.Cancelada,
    };

    /// <summary>
    /// Liga a prévia desta gravação, quando a chave permite.
    /// </summary>
    /// <remarks>
    /// <b>Nunca lança.</b> Ela é acionada no mesmo caminho que acabou de iniciar
    /// uma gravação: uma exceção aqui derrubaria o pedido e deixaria o usuário
    /// sem saber se está gravando. O pior desfecho aceitável é a prévia não
    /// acontecer — e ela ser um extra é exatamente o que permite tratá-la assim.
    /// </remarks>
    /// <summary>
    /// Passa a escutar o gravador. Chamado uma vez, na subida.
    /// </summary>
    /// <remarks>
    /// Assinar o gravador e não interceptar o botão: as três portas de gravar
    /// convergem nele, e uma quarta amanhã não exigiria lembrar deste arquivo.
    /// </remarks>
    public void AcompanharOGravador(Bandeja.Gravador gravador)
    {
        gravador.AoComecar += ComecarAPrevia;
        gravador.AoTerminar += EncerrarAPrevia;
    }

    private void ComecarAPrevia(string pasta)
    {
        _pastaAoVivo = pasta;
        lock (_legendaHistorico) _legendaHistorico.Clear();
        try
        {
            _aoVivo?.Dispose();
            _aoVivo = null;

            var cfg = ConfiguracoesDoApp.Carregar();
            var motores = Motores.AoLadoDoExecutavel();

            // **A legenda primeiro, e com guarda própria.** Ela ficou uma semana
            // sem ligar porque o `if (!cfg.TranscricaoAoVivo) return;` — que é
            // do caminho dos blocos — vinha antes dela: com a prévia em blocos
            // desligada, o método saía na segunda linha e a legenda nunca era
            // tentada. Cada modo tem a sua condição, e nenhuma delas fala pelo
            // outro.
            if (cfg.LegendaAoVivo)
            {
                if (LegendaAoVivo.OQueImpede(motores, cfg) is { } porque)
                {
                    Registro.Escrever("legenda", $"legenda não ligou: {porque}");
                    return;
                }

                // Os nomes ao vivo, em teste: um segundo sidecar ao lado da
                // legenda. Se não ligarem, a legenda segue como sempre foi.
                if (cfg.FalantesAoVivo)
                {
                    if (FalantesAoVivo.OQueImpede(motores, cfg) is { } semNomes)
                        Registro.Escrever("falantes-ao-vivo", $"não ligaram: {semNomes}");
                    else
                    {
                        _falantesAoVivo = new FalantesAoVivo(pasta, motores, Motores.Ambiente());
                        _falantesAoVivo.Comecar();
                    }
                }

                _legenda = new LegendaAoVivo(pasta, motores, Motores.Ambiente(),
                                             p => EmpurrarLegenda(pasta, p),
                                             falantes: _falantesAoVivo);
                _legenda.Comecar();
                return;
            }

            if (!cfg.TranscricaoAoVivo) return;

            if (SessaoAoVivo.OQueImpede(motores, cfg) is { } impede)
            {
                Registro.Escrever("aovivo", $"prévia não ligou: {impede}");
                return;
            }

            _aoVivo = new SessaoAoVivo(pasta, motores, Motores.Ambiente(),
                                       EmpurrarBlocoAoVivo,
                                       cfg.MotorDeTranscricao, cfg.ModeloPadrao);
            _aoVivo.Comecar();
        }
        catch (Exception e)
        {
            Registro.Escrever("aovivo", $"prévia não ligou: {e.Message}");
            _aoVivo = null;
        }
    }

    /// <summary>Descarta a prévia. Nunca lança, pela mesma razão.</summary>
    private void EncerrarAPrevia()
    {
        // **A pasta é capturada ANTES de zerar o campo**, e a ordem é o defeito
        // que a primeira reunião com o VIVO-2 encontrou: o `_pastaAoVivo = null`
        // vinha primeiro, a separação de falantes recebia nulo e nunca era
        // chamada — sem erro, sem linha no registro, e a tela prometendo
        // "separando falantes…" para sempre. Visto em 18/09/2026.
        string? pastaDaLegenda = _pastaAoVivo;
        _pastaAoVivo = null;

        // **A placa volta com a gravação.** Um motor de 3,2 GB órfão depois da
        // reunião é o pior desfecho desta chave, e é o que ninguém notaria.
        _motorQuente?.Dispose();
        _motorQuente = null;

        // **Fecha com graça, e em segundo plano.** O `finalize()` do motor é
        // quem devolve o texto quando nada firmou durante a reunião, e esperá-lo
        // aqui seguraria quem acabou de parar a gravação. O arquivo cai na pasta
        // um instante depois, que é cedo o bastante: ninguém lê a legenda
        // gravada antes de a tela de transcrever abrir.
        // **Antes da separação de falantes do fim**, que sobe outro diarizador:
        // o Nemotron ao vivo não pode estar segurando a placa quando ela começa.
        try { _falantesAoVivo?.Dispose(); }
        catch (Exception) { /* a gravação não pode parar por causa dos nomes */ }
        _falantesAoVivo = null;

        if (_legenda is { } legenda)
        {
            _legenda = null;
            _ = Task.Run(async () =>
            {
                try { await legenda.EncerrarAsync(TimeSpan.FromSeconds(30)); }
                catch (Exception e)
                {
                    Registro.Escrever("legenda", $"encerramento: {e.Message}");
                }

                // **Só depois do encerramento**, porque é ele que escreve o
                // legenda.json final — inclusive o texto que só o finalize()
                // solta quando nada firmou durante a reunião.
                if (pastaDaLegenda is { Length: > 0 }) SepararFalantes(pastaDaLegenda);
            });
        }

        try { _aoVivo?.Dispose(); }
        catch (Exception) { /* a gravação não pode parar por causa da prévia */ }
        _aoVivo = null;
    }

    /// <summary>
    /// Empurra um bloco da prévia ao vivo à página.
    /// </summary>
    /// <remarks>
    /// <b>Incremental por construção</b>, e isso é decisão de contrato e não
    /// otimização: os outros dois eventos empurrados — nível de áudio e registro
    /// de transcrições — mandam o estado inteiro a cada vez, e está certo, porque
    /// os dois cabem em centenas de bytes. <b>Uma transcrição não é pequena.</b>
    /// Mandar o transcrito inteiro a cada bloco é O(n²) ao longo da reunião, com
    /// o JSON.parse na thread que desenha — na tela do app que está gravando.
    /// Aqui vai só o bloco que chegou. Ver docs/FASE7-FRONTEND.md §F-12.
    /// </remarks>
    private void EmpurrarBlocoAoVivo(BlocoAoVivo b) =>
        Responder(new Resposta { Id = 0, Tipo = "aovivo", AoVivo = Resumir(b) });

    /// <summary>Empurra um pedaço da legenda. Mesmo canal do bloco, outro campo.</summary>
    private void EmpurrarLegenda(string pasta, PedacoDaLegenda p)
    {
        PedacoDaLegendaJson json;
        lock (_legendaHistorico)
        {
            json = new PedacoDaLegendaJson
            {
                Novo = p.Novo, Tentativo = p.Tentativo, Dono = p.Dono, Falante = p.Falante,
                AteS = p.AteS, Seq = ++_legendaSeq, Gravacao = pasta,
            };
            if (p.Novo.Trim().Length > 0)
                _legendaHistorico.Add(new PedacoDaLegendaJson
                {
                    Novo = p.Novo, Tentativo = "", Dono = p.Dono, Falante = p.Falante,
                    AteS = p.AteS, Seq = json.Seq, Gravacao = pasta,
                });
        }
        Responder(new Resposta { Id = 0, Tipo = "aovivo", Legenda = json });
    }

    /// <summary>Um bloco, como a tela o recebe. O mesmo no evento e na pergunta.</summary>
    private static BlocoDaPrevia Resumir(BlocoAoVivo b) => new()
    {
        Numero = b.Numero,
        InicioS = b.InicioS,
        FimS = b.FimS,
        Estado = b.Estado,
        Trechos = [.. b.Trechos.Select(t => new TrechoDaPrevia
        {
            Start = t.Start,
            End = t.End,
            Text = t.Text,
            Speaker = t.Speaker,
        })],
    };

    /// <summary>Empurra o registro à página, sem ela ter pedido.</summary>
    private void EmpurrarTranscricoes() =>
        Responder(new Resposta { Id = 0, Tipo = "transcricoes", Transcricoes = Instantaneo() });

    /// <summary>
    /// Aceita a transcrição e devolve o controle na hora.
    /// </summary>
    /// <remarks>
    /// <para>
    /// O pipeline roda solto: a resposta a este pedido diz apenas que foi
    /// aceito, e etapa, fração e fim chegam pelo canal de eventos. Foi assim que
    /// a transcrição deixou de morrer ao trocar de tela — antes, quem desenhava
    /// a barra era o dono da promessa, e trocar de tela jogava fora o DOM em que
    /// ela escrevia (FASE3.md §2).
    /// </para>
    /// <para>
    /// <c>Task.Run</c> porque o pipeline bloquearia a thread da UI, que é a
    /// mesma que desenha a janela <b>e</b> a que atende a bandeja: sem isto, a
    /// barra congelaria justamente enquanto há progresso a mostrar, e o menu da
    /// bandeja não abriria durante uma transcrição.
    /// </para>
    /// </remarks>
    private void Transcrever(Pedido p)
    {
        if (p.Gravacao is not { Length: > 0 } pasta)
        {
            Responder(new Resposta { Id = p.Id, Erro = "sem gravação" });
            return;
        }

        // O que a tela mandou tem precedência, mas o silêncio dela não apaga o
        // que já estava: retranscrever com os campos em branco apagava o cliente
        // e o projeto guardados, e essa era a metade invisível do defeito.
        var vinculo = DadosDaReuniao.Ler(pasta);
        string? cliente = p.Cliente is { Length: > 0 } ? p.Cliente : vinculo.Cliente;
        string? projeto = p.Projeto is { Length: > 0 } ? p.Projeto : vinculo.Projeto;
        if (cliente != vinculo.Cliente || projeto != vinculo.Projeto)
        {
            new DadosDaReuniao { Cliente = cliente, Projeto = projeto }.Salvar(pasta);
            CorrigirLegendaDeNovo(pasta);
        }

        // Lidas uma vez, aqui: dentro da tarefa elas seriam relidas do disco
        // enquanto o pipeline roda, e mudar a chave no meio de uma transcrição
        // não pode mudar o que aquela transcrição está fazendo.
        var cfgDaTranscricao = ConfiguracoesDoApp.Carregar();

        // Lança quando já há uma em curso, e a mensagem nomeia qual. O catch do
        // AtenderAsync a transforma na resposta de erro que a tela mostra.
        var trabalho = _transcricoes.Comecar(pasta, NomeDaGravacao(pasta));
        Responder(new Resposta { Id = p.Id, Transcricoes = Instantaneo() });
        EmpurrarTranscricoes();

        _ = Task.Run(async () =>
        {
            try
            {
                await _transcritor.ExecutarAsync(
                    pasta, p.Vocabulario, p.Idioma,
                    // A chave existe em Ajustes › Transcrição desde 14/08; até
                    // então o filtro só ligava por linha de comando, e a tela
                    // dizia isso num recado que ninguém podia agir.
                    filtrarSilencio: cfgDaTranscricao.FiltrarSilencio,
                    modelo: p.Modelo, cliente: cliente, projeto: projeto,
                    diarizar: p.Diarizar ?? true,
                    corrigirFonetica: cfgDaTranscricao.CorrecaoFonetica,
                    revisarComModelo: cfgDaTranscricao.RevisaoComModelo,
                    motorDeAta: CaminhosDoMotorDeAta.AoLadoDoExecutavel(cfgDaTranscricao.ModeloDeAta),
                    usarHotwords: cfgDaTranscricao.UsarHotwords,
                    // O projeto manda; sem preferência, o padrão do app. Os dois
                    // eram guardados e nunca lidos — ver Pedido.DiarModel.
                    modeloDeDiarizacao: p.DiarModel is { Length: > 0 } doProjeto
                        ? doProjeto : cfgDaTranscricao.DiarizacaoPadrao,
                    motorDeDiarizacao: cfgDaTranscricao.MotorDeDiarizacao,
                    progresso: e =>
                    {
                        _transcricoes.Progredir(pasta, e.Etapa, e.Fracao, e.Texto);
                        EmpurrarTranscricoes();
                    },
                    ct: trabalho.Token);
                _transcricoes.Terminar(pasta);
                Avisar($"Transcrição pronta: {trabalho.Nome}");
            }
            catch (OperationCanceledException)
            {
                // Parar a pedido não é falha: a tela não mostra alerta vermelho,
                // e a bandeja não avisa — quem clicou em parar sabe que parou.
                _transcricoes.Terminar(pasta, cancelada: true);
            }
            catch (Exception e)
            {
                // O erro vira estado, e não mensagem perdida: quem saiu da tela
                // no meio precisa poder descobrir, ao voltar, que falhou.
                _transcricoes.Terminar(pasta, e.Message);
                Avisar($"A transcrição de {trabalho.Nome} falhou.");
            }
            EmpurrarTranscricoes();
        });
    }

    /// <summary>
    /// Copia a ata para a pasta de atas, com um nome que se acha depois.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Pasta própria, separada da de transcrições</b> (pedido do dono do
    /// produto em 14/08/2026): os dois arquivos têm destino e finalidade
    /// diferentes. A transcrição é material de trabalho; a ata é o que se manda
    /// para fora — cliente, time, pasta do projeto.
    /// </para>
    /// <para>
    /// O nome carrega data, cliente e título porque a pasta de destino junta
    /// atas de reuniões diferentes: "ata.md" ali dentro seria inencontrável na
    /// segunda exportação, e sobrescreveria a primeira.
    /// </para>
    /// </remarks>
    private static string ExportarAta(Pedido p)
    {
        if (p.Gravacao is not { Length: > 0 } pasta)
            throw new InvalidOperationException("sem gravação");

        string origem = Path.Combine(pasta, "ata.md");
        if (!File.Exists(origem))
            throw new InvalidOperationException("esta reunião ainda não tem ata");

        var cfg = ConfiguracoesDoApp.Carregar();
        if (cfg.PastaDeAtas is not { Length: > 0 } destino)
            throw new InvalidOperationException(
                "escolha a pasta das atas em Ajustes › Geral antes de exportar");

        Directory.CreateDirectory(destino);

        var dados = DadosDaReuniao.Ler(pasta);
        string titulo = p.Nome is { Length: > 0 } ? p.Nome : Path.GetFileName(pasta);

        var partes = new[] { dados.Cliente, titulo }.Where(x => x is { Length: > 0 });
        string arquivo = Exportacao.NomeDeArquivo(
            string.Join(" - ", partes) + " - ata", "md", Transcritor.DataDaReuniao(pasta));

        // O .md continua indo junto: é o formato que se cola num chat ou num
        // Notion. O .docx é o que vai para o cliente (ATA-1), e é o caminho que a
        // tela mostra.
        string caminho = Path.Combine(destino, arquivo);
        File.Copy(origem, caminho, overwrite: true);

        string docx = Path.ChangeExtension(caminho, "docx");
        Exportacao.DocxDaAta(File.ReadAllText(origem), docx);
        return docx;
    }

    /// <summary>
    /// Aceita a ata e devolve o controle, como a transcrição faz.
    /// </summary>
    /// <remarks>
    /// Mesmo registro da transcrição, e não um segundo: os dois trabalhos
    /// disputam a mesma placa, e a trava de um por vez é o que garante que o
    /// modelo de ata só carregue com a VRAM do ASR liberada. A bolinha do trilho
    /// acende para os dois pelo mesmo caminho.
    /// </remarks>
    /// <summary>
    /// Separa os falantes da legenda, em segundo plano, depois da reunião.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>É o <c>VIVO-2</c>.</b> Entrega <i>quem falou</i> no rascunho enquanto
    /// a pessoa ainda decide se vai transcrever — a diarização custa 32× o tempo
    /// real, ~2 min numa reunião de uma hora, contra a passada inteira.
    /// </para>
    /// <para>
    /// <b>Sobre o <c>system.wav</c>, e não sobre o mix</b>, pela mesma razão do
    /// <c>Transcritor</c>: o dono já veio da faixa do microfone, com certeza, e
    /// não precisa de estimativa por cima.
    /// </para>
    /// <para>
    /// <b>Nunca levanta, e nunca bloqueia.</b> O pior desfecho é a legenda
    /// ficar sem falante — que é como ela era até hoje.
    /// </para>
    /// </remarks>
    private void SepararFalantes(string pasta)
    {
        LegendaGravada? legenda;
        try
        {
            legenda = LegendaAoVivo.Ler(pasta);
        }
        catch (Exception) { return; }

        // Sem trecho não há o que sobrepor: é legenda de antes do VIVO-1, ou
        // reunião em que nada firmou.
        if (legenda is not { FalantesProntos: false, Trechos.Count: > 0 }) return;

        string sistema = Path.Combine(pasta, "system.wav");
        if (!File.Exists(sistema)) return;

        // **O registro recusa duas tarefas ao mesmo tempo, e recusar é legítimo:**
        // as duas disputariam a placa. O que não pode é morrer em silêncio — este
        // método roda dentro de um Task.Run, e a exceção não teria quem a
        // observasse.
        TrabalhoDeTranscricao trabalho;
        try
        {
            trabalho = _transcricoes.Comecar(pasta, NomeDaGravacao(pasta), "falantes");
        }
        catch (InvalidOperationException e)
        {
            // Sem separação, e a legenda não fica prometendo: marca como feita,
            // sem falante. O registro diz por quê.
            LegendaAoVivo.Gravar(
                pasta, legenda.Turnos, CorrigirTermos(pasta, legenda.Trechos), prontos: true);
            Registro.Escrever("legenda", $"falantes não separados: {e.Message}");
            return;
        }
        EmpurrarTranscricoes();

        _ = Task.Run(async () =>
        {
            try
            {
                var cfg = ConfiguracoesDoApp.Carregar();
                var motores = Motores.AoLadoDoExecutavel();
                using var motor = await MotorSidecar.IniciarAsync(
                    motores.Python, [motores.ScriptDiarizacao],
                    trabalho.Token, Motores.Ambiente());
                // O SUP-1 pede que toda carga de GPU deixe rastro, e esta é a
                // terceira — depois do ASR e do reconhecimento de vozes.
                motor.AoRegistrar += l => Registro.Escrever("diarizacao", l);

                var diarizacao = await motor.DiarizarAsync(
                    sistema,
                    (f, t) =>
                    {
                        _transcricoes.Progredir(pasta, "falantes", f, t);
                        EmpurrarTranscricoes();
                    },
                    cfg.DiarizacaoPadrao, trabalho.Token,
                    motorDeDiarizacao: cfg.MotorDeDiarizacao);

                var comFalante = FalantesDaLegenda.Atribuir(legenda.Trechos, diarizacao);

                // **O mesmo banco de vozes da passada final**, e é o que torna
                // isto um pipeline só: os rótulos do pyannote são locais à
                // reunião, e quem os transforma em pessoa é o banco — que
                // melhora a cada reunião, porque é aí que ele ganha amostra.
                //
                // **Nunca derruba a separação.** Não reconhecer é o estado
                // normal de quem nunca foi apresentado, e um rótulo sem nome é
                // melhor que trecho nenhum.
                int nomeados = 0;
                try
                {
                    _transcricoes.Progredir(pasta, "falantes", 0.8,
                                            "procurando vozes conhecidas");
                    EmpurrarTranscricoes();

                    var faixas = Faixas.Ler(Path.Combine(pasta, "mic.wav"), sistema);
                    var conhecidos = await new AprendizadoDeVozes(motores, new Vozes())
                        .ReconhecerAsync(pasta, ComoSegmentos(diarizacao), faixas.Mic,
                                         trabalho.Token);

                    if (conhecidos.Count > 0)
                    {
                        comFalante = [.. comFalante.Select(t =>
                            t.Falante is { } r && conhecidos.TryGetValue(r, out string? nome)
                                ? t.ComFalante(nome)
                                : t)];
                        nomeados = conhecidos.Count;
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception e)
                {
                    Registro.Escrever("legenda", $"vozes conhecidas: {e.Message}");
                }

                // Depois do reconhecimento, e não antes: a fala é agrupada por
                // falante, e o falante com nome é o definitivo.
                comFalante = CorrigirTermos(pasta, comFalante);
                LegendaAoVivo.Gravar(pasta, legenda.Turnos, comFalante, prontos: true);

                _transcricoes.Terminar(pasta);
                Registro.Escrever("legenda",
                    $"falantes separados: {comFalante.Count} trechos, "
                    + $"{diarizacao.Count} segmentos de diarização, "
                    + $"{nomeados} reconhecidos pelo banco de vozes.");
            }
            catch (OperationCanceledException)
            {
                _transcricoes.Terminar(pasta, cancelada: true);
            }
            catch (Exception e)
            {
                // **A tela para de prometer.** Marcar como feita sem falante é
                // honesto — tentou-se e não saiu —, e deixar `false` faria o
                // aviso "separando falantes…" ficar para sempre, que é a tela
                // prometendo um resultado que não vem.
                try
                {
                    LegendaAoVivo.Gravar(
                        pasta, legenda.Turnos, CorrigirTermos(pasta, legenda.Trechos),
                        prontos: true);
                }
                catch (Exception) { /* disco: o aviso fica, e é o menor dos males */ }

                _transcricoes.Terminar(pasta, e.Message);
                Registro.Escrever("legenda", $"falantes não separados: {e.Message}");
            }
            EmpurrarTranscricoes();
        });
    }

    /// <summary>
    /// A correção de termos da passada final, sobre a legenda, com o
    /// vocabulário do projeto da reunião.
    /// </summary>
    /// <remarks>
    /// <b>Nunca levanta.</b> É acabamento: se falhar, a legenda sai como saía.
    /// Roda nos três desfechos da separação — feita, recusada e falha —,
    /// porque corrigir texto não usa placa e não depende de haver falante.
    /// </remarks>
    private List<TrechoDaLegenda> CorrigirTermos(string pasta, List<TrechoDaLegenda> trechos)
    {
        try
        {
            // O mesmo acesso que IniciarTranscricao usa para corrigirFonetica.
            var cfg = ConfiguracoesDoApp.Carregar();
            if (!cfg.CorrecaoFonetica) return trechos;

            var r = CorrecaoDaLegenda.CorrigirDaReuniao(pasta, trechos, _projetos);
            Registro.Escrever("legenda", r.Resumo());
            return r.Correcao.Trechos;
        }
        catch (Exception e)
        {
            Registro.Escrever("legenda", $"correção de termos ignorada: {e.Message}");
            return trechos;
        }
    }

    /// <summary>
    /// Corrige de novo a legenda já separada, porque o vínculo da reunião
    /// acabou de ser salvo.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>O vínculo chega, muitas vezes, depois da separação</b> — em 5 de 9
    /// reuniões medidas em 23/09/2026, e quase sempre quando ela foi recusada.
    /// A correção do fim da reunião rodou então sem vocabulário, e como
    /// <c>falantes_prontos</c> já é <c>true</c>, nada a rodaria de novo.
    /// </para>
    /// <para>
    /// <b>Só com a separação terminada.</b> Com ela em curso, é ela que lê o
    /// vínculo quando termina. Rodar de novo é seguro: a segunda passada não
    /// acha o que trocar, e aí nem se reescreve o arquivo. O <c>lock</c> é para
    /// dois salvamentos seguidos, em que o mais velho gravaria por cima do novo.
    /// </para>
    /// <para>
    /// <b>Nunca levanta</b>, e roda fora da thread da UI: é acabamento.
    /// </para>
    /// </remarks>
    private void CorrigirLegendaDeNovo(string pasta)
    {
        _ = Task.Run(() =>
        {
            lock (_correcaoDaLegenda)
            {
                try
                {
                    if (LegendaAoVivo.Ler(pasta)
                        is not { FalantesProntos: true, Trechos.Count: > 0 } legenda)
                        return;

                    Registro.Escrever("legenda", "vínculo salvo: corrigindo os termos de novo");
                    var corrigidos = CorrigirTermos(pasta, legenda.Trechos);

                    // O Corrigir devolve o mesmo objeto para o trecho sem troca.
                    if (corrigidos.SequenceEqual(legenda.Trechos, ReferenceEqualityComparer.Instance))
                        return;
                    LegendaAoVivo.Gravar(pasta, legenda.Turnos, corrigidos, prontos: true);
                }
                catch (Exception e)
                {
                    Registro.Escrever("legenda",
                        $"correção de termos ao salvar o vínculo ignorada: {e.Message}");
                }
            }
        });
    }

    /// <summary>
    /// A legenda gravada como a tela a desenha: falas agrupadas.
    /// </summary>
    /// <remarks>
    /// <b>Agrupa por falante quando ele existe, e por dono quando não.</b> Sem
    /// isto a tela mostraria 91 linhas de um segundo cada — a granularidade do
    /// trecho é a do commit do motor, e serve à diarização, não aos olhos.
    /// <para>
    /// Os turnos crus ficam de reserva para a legenda gravada antes do
    /// <c>VIVO-1</c>, que não tem trecho nenhum.
    /// </para>
    /// </remarks>
    private static List<TurnoJson>? FalasDaLegenda(LegendaGravada? legenda)
    {
        if (legenda is null) return null;
        if (legenda.Trechos.Count == 0)
            return [.. legenda.Turnos.Select(t => new TurnoJson
            {
                Dono = t.Dono, Texto = t.Texto,
            })];

        var falas = new List<TurnoJson>();
        foreach (var t in legenda.Trechos)
        {
            // Quebra quando muda quem fala. Sem falante, o dono é o critério —
            // que é exatamente o que o turno sempre foi.
            bool mesmo = falas.Count > 0
                         && falas[^1].Falante == t.Falante
                         && falas[^1].Dono == t.Dono;
            if (mesmo)
                falas[^1] = new TurnoJson
                {
                    Dono = t.Dono, Falante = t.Falante,
                    // **Sem espaço quando a palavra continua.** Os trechos são
                    // fatias de um fluxo só, e o motor parte no meio da palavra
                    // — juntar com espaço mostraria "a Palo ma tem".
                    Texto = falas[^1].Texto + (t.Colado ? "" : " ") + t.Texto,
                };
            else
                falas.Add(new TurnoJson { Dono = t.Dono, Falante = t.Falante, Texto = t.Texto });
        }
        return falas;
    }

    /// <summary>
    /// A diarização como o reconhecimento de vozes a espera.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A diarização, e não os blocos da legenda.</b> Os blocos são a unidade
    /// da transcrição ao vivo — na reunião medida, 4,2 s em média e até 90,3 s
    /// — e um bloco desses pode conter os dois falantes: os três primeiros
    /// blocos do rótulo "SPEAKER_00" daquela reunião mediam 89,8 s, 90,3 s e
    /// 43,7 s, e a maioria dentro de cada um discordava (75/25, depois 69/31,
    /// depois 84/16 — nem consistente entre si). O <c>TrechosDe</c> já
    /// descarta um trecho sujo pelos <b>vizinhos</b>
    /// (<c>antesSujo</c>/<c>depoisSujo</c>); com um bloco desse tamanho a
    /// contaminação está <b>dentro</b> dele, onde aquela guarda não enxerga. O
    /// resultado medido foi zero reconhecimentos em duas reuniões, uma antes e
    /// uma depois de uma troca de motor não relacionada — não era regressão,
    /// era o vetor de ambos sendo construído da voz de ninguém.
    /// </para>
    /// <para>
    /// Os segmentos de diarização são um falante só por construção — é
    /// exatamente o que a passada final faz ao cortar segmentos mistos antes
    /// de extrair (ver o log "tinham mais de um falante dentro e foram
    /// cortados"). Aqui não há o que cortar: o pyannote já entrega o segmento
    /// no tamanho certo.
    /// </para>
    /// <para>
    /// <b>Mesmo espaço de rótulo que os blocos.</b> O <see cref="TrechoDaLegenda.Falante"/>
    /// de quem não é o dono vem de <see cref="Montagem.DonoDoIntervalo"/> sobre
    /// estes mesmos segmentos (ver <see cref="FalantesDaLegenda.Atribuir"/>), e
    /// o dicionário devolvido por <c>ReconhecerAsync</c> é aplicado depois
    /// casando por <c>Falante</c> — por isso os rótulos crus do pyannote têm
    /// que ser os mesmos dos dois lados, e são: nenhum aqui vale
    /// <c>DonoDoMicrofone</c> ("You") ou "Unknown", que é como o dono chega
    /// pela faixa do microfone e não pelo pyannote.
    /// </para>
    /// <para>
    /// <b>Sem texto</b>: <c>TrechosDe</c> só lê <c>Speaker</c>, <c>Start</c> e
    /// <c>End</c> — o texto de cada trecho não influencia qual amostra vira
    /// vetor, e inventar um aqui seria custo sem uso.
    /// </para>
    /// </remarks>
    private static List<SegmentoFinal> ComoSegmentos(IEnumerable<SegmentoDeFalante> diarizacao) =>
        [.. diarizacao.Select(s => new SegmentoFinal
        {
            Start = s.Inicio,
            End = s.Fim,
            Text = "",
            Speaker = s.Falante,
        })];

    /// <summary>
    /// Pergunta ao modelo o que já aconteceu na reunião.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>É a única operação que sobe um modelo enquanto se grava</b>, e por
    /// isso ela nasce curta: sobe, pergunta, morre. O motor quente a reunião
    /// inteira é o terceiro contexto CUDA que derrubou a legenda de 2,46× para
    /// 0,45× em 11/09/2026 (docs/FASE7-ROTA.md §4) — ver
    /// <see cref="PerguntaDaReuniao"/>.
    /// </para>
    /// <para>
    /// <b>O <c>gravacao</c> é opcional, e é o banco de ensaio</b>: apontando
    /// para uma pasta do acervo, a mesma pergunta roda sobre o
    /// <c>legenda.json</c> dela sem precisar de reunião acontecendo. É como as
    /// instruções do <see cref="PromptDeReuniao"/> se ajustam.
    /// </para>
    /// </remarks>
    private async Task PerguntarAoVivoAsync(Pedido p)
    {
        if (p.Pergunta is not { Length: > 0 } pergunta)
        {
            Responder(new Resposta { Id = p.Id, Erro = "sem pergunta" });
            return;
        }

        // O motor de ata não vem no instalador, e "não está lá" é o estado
        // normal de quem acabou de instalar. A frase do OQueFalta já diz onde
        // baixar — e dizê-la **antes** de montar o prompt evita a espera inútil.
        var cfg = ConfiguracoesDoApp.Carregar();
        var caminhos = CaminhosDoMotorDeAta.AoLadoDoExecutavel(cfg.ModeloParaPergunta);
        if (PerguntaDaReuniao.OQueImpede(cfg, caminhos) is { } falta)
        {
            Responder(new Resposta { Id = p.Id, Erro = falta });
            return;
        }

        string? pasta = p.Gravacao is { Length: > 0 } g ? g : _pastaAoVivo;
        if (pasta is null)
        {
            Responder(new Resposta
            {
                Id = p.Id,
                Erro = "não há reunião acontecendo — comece a gravar, ou escolha uma "
                     + "gravação já feita.",
            });
            return;
        }

        int limite = PerguntaDaReuniao.LimiteDeCaracteres(MetadadosDoGguf.Ler(caminhos.Modelo));
        var texto = LerAReuniaoAteAgora(pasta, limite);

        if (texto.Texto.Length == 0)
        {
            Responder(new Resposta
            {
                Id = p.Id,
                Erro = "ainda não há nada transcrito desta reunião. A legenda ao vivo "
                     + "precisa estar ligada em Ajustes › Gravador, "
                     + "e leva alguns segundos até a primeira fala firmar.",
            });
            return;
        }

        // **O botão e a caixa livre pedem coisas diferentes.** A instrução vai
        // depois da transcrição, que foi o ajuste que fez o modelo acertar o
        // assunto do fim (docs/ESTUDO-RESUMO-AO-VIVO.md §8).
        bool resumo = p.Resumo == true;
        string pedido = resumo
            ? PerguntaDaReuniao.Instrucao(resumo: true)
            : $"{pergunta}\n\n{PerguntaDaReuniao.Instrucao(resumo: false)}";

        // Um progresso só, e fixo. Não há o que medir: o modelo leva de 6 a 9
        // segundos para carregar e depois escreve de uma vez. Inventar uma
        // barra que anda sozinha seria mentir sobre o que está acontecendo.
        Responder(new Resposta
        {
            Id = p.Id, Tipo = "progresso", Etapa = "modelo", Fracao = 0.1,
            Texto = cfg.ModeloQuente && _motorQuente?.Aberto == true
                ? "lendo a reunião…" : "carregando o modelo e lendo a reunião…",
        });

        string resposta = cfg.ModeloQuente
            ? await PerguntarQuenteAsync(cfg, pedido, texto)
            : await _pergunta.ResponderAsync(pedido, texto, CancellationToken.None);

        Responder(new Resposta
        {
            Id = p.Id, RespostaDoModelo = resposta, Cortado = texto.Cortado,
        });
    }

    /// <summary>
    /// Pergunta ao motor que fica de pé, subindo-o na primeira vez.
    /// </summary>
    /// <remarks>
    /// <b>O contexto é pedido pelo pior caso da janela</b>, e não pelo tamanho
    /// da transcrição de agora: a sessão não sabe que pergunta virá, e subir de
    /// novo a cada minuto de reunião anularia o motivo de ela existir.
    /// </remarks>
    private async Task<string> PerguntarQuenteAsync(
        ConfiguracoesDoApp cfg, string pedido, TextoDaReuniao texto)
    {
        _motorQuente ??= new MotorQuente(ct =>
        {
            var motor = new MotorDeAta(
                CaminhosDoMotorDeAta.AoLadoDoExecutavel(cfg.ModeloParaPergunta));
            return motor.AbrirSessaoAsync(
                PromptDeReuniao.Sistema, nomeDoEsquema: "", esquema: "",
                PerguntaDaReuniao.JanelaMaximaCaracteres, PerguntaDaReuniao.TokensDeSaida, ct);
        }, MotorQuente.OciosoPadrao);

        // A ociosidade é conferida na própria pergunta: é o único momento em que
        // se sabe que há alguém olhando, e evita um relógio a mais no processo.
        _motorQuente.FecharSeOcioso(DateTime.UtcNow);

        return await _motorQuente.PerguntarAsync(
            PerguntaDaReuniao.Montar(texto, pedido), CancellationToken.None);
    }

    /// <summary>
    /// A reunião até agora, na melhor fonte que existir.
    /// </summary>
    /// <remarks>
    /// <b>A legenda primeiro, e o disco é a fonte</b> — não a instância viva.
    /// O <c>legenda.json</c> é reescrito a cada trecho que firma, então ele é
    /// tão fresco quanto a memória, e o mesmo caminho serve à gravação já
    /// encerrada do banco de ensaio.
    /// <para>
    /// <b>A repetição não é paranoia.</b> O <c>Gravar()</c> da legenda usa
    /// <c>File.WriteAllText</c>, que <b>trunca antes de escrever</b>; uma leitura
    /// no instante errado pega o arquivo pela metade, e o <c>Ler</c> devolve
    /// <c>null</c> para qualquer erro. Sem repetir, a pergunta feita no momento
    /// de um commit responderia "ainda não há nada transcrito" numa reunião
    /// cheia de texto.
    /// </para>
    /// </remarks>
    private TextoDaReuniao LerAReuniaoAteAgora(string pasta, int limite)
    {
        for (int tentativa = 0; tentativa < 3; tentativa++)
        {
            if (LegendaAoVivo.Ler(pasta) is { Turnos.Count: > 0 } legenda)
                return PerguntaDaReuniao.DaLegenda(legenda.Turnos, limite);

            if (!File.Exists(Path.Combine(pasta, LegendaAoVivo.Arquivo))) break;
            Thread.Sleep(50);
        }

        return PerguntaDaReuniao.DosBlocos(_aoVivo?.Entregues ?? [], limite);
    }

    /// <summary>
    /// Leva o prompt ao <c>llama-server</c> e devolve o texto da resposta.
    /// </summary>
    /// <remarks>
    /// Reusa o <c>ResponderAsync</c> do motor de ata, que já sobe, pergunta e
    /// mata — nenhum código de processo novo. O esquema de um campo só existe
    /// pela razão medida em 25/08: sem ele, um modelo de raciocínio delibera
    /// até estourar o limite sem emitir nada.
    /// </remarks>
    private static async Task<string> PerguntarAoMotorAsync(string prompt, CancellationToken ct)
    {
        var cfg = ConfiguracoesDoApp.Carregar();
        var motor = new MotorDeAta(
            CaminhosDoMotorDeAta.AoLadoDoExecutavel(cfg.ModeloParaPergunta));

        // **Sem esquema, e com as regras no sistema.** O esquema tem medição por
        // trás: ele custou quatro dos seis modelos comparados
        // (docs/ESTUDO-RESUMO-AO-VIVO.md §2). As regras, idem — cada linha delas
        // saiu de um defeito visto rodando.
        var respostas = await motor.ResponderAsync(
            PromptDeReuniao.Sistema, [prompt], nomeDoEsquema: "", esquema: "",
            PerguntaDaReuniao.TokensDeSaida, progresso: null, ct);

        return respostas[0] is { Length: > 0 } texto
            ? texto
            : "o modelo devolveu uma resposta vazia.";
    }

    private static List<TipoDeAtaResumo> TiposDeAta() =>
        [.. ModelosDeAta.Todos().Select(m => new TipoDeAtaResumo
        {
            Id = m.Id, Nome = m.Nome, DoUsuario = m.DoUsuario, DoApp = ModelosDeAta.EhDoApp(m.Id),
        })];

    private void GerarAta(Pedido p)
    {
        if (p.Gravacao is not { Length: > 0 } pasta)
        {
            Responder(new Resposta { Id = p.Id, Erro = "sem gravação" });
            return;
        }

        var tipo = ModelosDeAta.Buscar(p.Modelo)
            ?? throw new InvalidOperationException($"tipo de ata desconhecido: {p.Modelo}");

        string json = LerTranscricao(pasta)
            ?? throw new InvalidOperationException("esta reunião ainda não foi transcrita");
        var dados = ResultadoDaTranscricao.DeJson(json)
            ?? throw new InvalidOperationException("transcrição ilegível");

        var trabalho = _transcricoes.Comecar(pasta, NomeDaGravacao(pasta), "ata");
        Responder(new Resposta { Id = p.Id, Transcricoes = Instantaneo() });
        EmpurrarTranscricoes();

        _ = Task.Run(async () =>
        {
            try
            {
                var cfg = ConfiguracoesDoApp.Carregar();
                var ctx = GeracaoDeAta.Contexto(pasta, dados, cfg.DominiosDaCasa, _projetos, cfg.NomeDaCasa());
                var motor = new MotorDeAta(
                    CaminhosDoMotorDeAta.AoLadoDoExecutavel(cfg.ModeloDeAta));

                await GeracaoDeAta.GerarAsync(pasta, tipo, dados, ctx, motor.GerarAsync, e =>
                {
                    _transcricoes.Progredir(pasta, e.Etapa, e.Fracao, e.Texto);
                    EmpurrarTranscricoes();
                }, trabalho.Token, cfg.Formato, motor.AbrirSessaoAsync, cfg.ModeloDeAta);

                // A ata nova contra o que já está aberto no projeto: ligações
                // sugeridas, sempre por confirmar na conferência.
                if (tipo.Id == AtaDeFormalizacao.Id)
                    MeetingApp.Nucleo.Projeto.LigacoesDoProjeto.SugerirNaPasta(pastaDasGravacoes, pasta);
                AtualizarOPainelDa(pasta);

                _transcricoes.Terminar(pasta);
                Avisar($"Ata pronta: {trabalho.Nome}");
            }
            catch (OperationCanceledException)
            {
                _transcricoes.Terminar(pasta, cancelada: true);
            }
            catch (Exception e)
            {
                _transcricoes.Terminar(pasta, e.Message);
                Avisar($"A ata de {trabalho.Nome} falhou.");
            }
            EmpurrarTranscricoes();
        });
    }

    /// <summary>
    /// Os convidados que a agenda gravou, com os e-mails quando existirem.
    /// </summary>
    /// <remarks>
    /// <c>attendee_emails</c> é chave nova (14/08/2026): as gravações anteriores
    /// só têm os nomes, e nelas a organização de cada um fica desconhecida — o
    /// que é melhor que fingir saber.
    /// </remarks>

    /// <summary>
    /// Como chamar a reunião numa frase: o título da agenda, ou a pasta.
    /// </summary>
    /// <remarks>
    /// O mesmo nome que a lista mostra, para o aviso de "já estou transcrevendo
    /// X" citar o que a pessoa vê na tela, e não um caminho de disco.
    /// </remarks>
    private string NomeDaGravacao(string pasta)
    {
        string nome = Path.GetFileName(pasta.TrimEnd(Path.DirectorySeparatorChar));
        foreach (var g in Listar())
            if (g.Caminho == pasta) return g.Titulo is { Length: > 0 } t ? t : g.Nome;
        return nome;
    }

    private Dictionary<string, List<string>> MapaDeClientes()
    {
        var mapa = new Dictionary<string, List<string>>();
        foreach (string c in _projetos.ListarClientes()) mapa[c] = _projetos.ListarProjetos(c);
        return mapa;
    }

    /// <summary>A frase que a tela mostra depois de renomear; nenhuma quando nenhuma reunião foi junto.</summary>
    private static string? ReunioesQueForamJunto(int movidas) => movidas switch
    {
        0 => null,
        1 => "1 reunião foi junto para o nome novo.",
        _ => $"{movidas} reuniões foram junto para o nome novo.",
    };

    /// <summary>
    /// Escreve a transcrição no formato pedido, ao lado da gravação.
    /// </summary>
    /// <remarks>
    /// Ao lado da gravação, e não em Downloads: o arquivo pertence àquela
    /// reunião, e quem procurar por ele daqui a um mês vai procurar na pasta
    /// dela. O caminho volta para a UI poder mostrar onde ficou.
    /// </remarks>
    private static (string Arquivo, string? Copia) Exportar(Pedido p)
    {
        if (p.Gravacao is not { Length: > 0 } pasta)
            throw new InvalidOperationException("sem gravação");

        string json = LerTranscricao(pasta)
            ?? throw new InvalidOperationException("esta gravação ainda não foi transcrita");
        var dados = ResultadoDaTranscricao.DeJson(json)
            ?? throw new InvalidOperationException("transcrição ilegível");

        bool comFalantes = p.ComFalantes ?? true;
        string titulo = p.Nome is { Length: > 0 } ? p.Nome : Path.GetFileName(pasta);
        string formato = p.Formato ?? "txt";

        // O que a tela mandou tem precedência: ela mostra o que estava
        // guardado e deixa corrigir, então o valor que chega aqui é o que a
        // pessoa acabou de confirmar. E o que ela preencher volta para o
        // arquivo, senão precisaria digitar de novo na próxima exportação.
        string? cliente = p.Cliente is { Length: > 0 } ? p.Cliente : dados.Client;
        string? projeto = p.Projeto is { Length: > 0 } ? p.Projeto : dados.Project;
        string? data = dados.Date ?? Transcritor.DataDaReuniao(pasta);

        if (cliente != dados.Client || projeto != dados.Project || data != dados.Date)
        {
            dados.Client = cliente;
            dados.Project = projeto;
            dados.Date = data;
            SalvarTranscricao(pasta, dados.ParaJson());
        }

        var cabecalho = Cabecalho.De(dados, titulo, cliente, projeto, data);

        string destino = Path.Combine(pasta,
            Exportacao.NomeDeArquivo(titulo, formato, cabecalho.Data));

        switch (formato)
        {
            case "txt": File.WriteAllText(destino, Exportacao.Txt(dados, comFalantes, cabecalho)); break;
            case "srt": File.WriteAllText(destino, Exportacao.Srt(dados, comFalantes, cabecalho)); break;
            case "vtt": File.WriteAllText(destino, Exportacao.Vtt(dados, comFalantes, cabecalho)); break;
            case "docx": Exportacao.Docx(dados, destino, titulo, comFalantes, cabecalho); break;
            default: throw new InvalidOperationException($"formato desconhecido: {formato}");
        }

        // A cópia é secundária de propósito: o original fica sempre junto da
        // gravação, e a pasta escolhida é para levar o arquivo a outro lugar —
        // rede, nuvem, Downloads. Se a cópia falhar, a exportação já aconteceu.
        string? copia = null;
        if (p.Copiar == true)
        {
            var cfg = ConfiguracoesDoApp.Carregar();
            string? escolhida = cfg.PastaDeExportacao;

            if (escolhida is not { Length: > 0 } || !Directory.Exists(escolhida))
                escolhida = SeletorDePasta.Escolher(IntPtr.Zero,
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Onde salvar a cópia");

            if (escolhida is { Length: > 0 })
            {
                copia = Path.Combine(escolhida, Path.GetFileName(destino));
                File.Copy(destino, copia, overwrite: true);

                // Lembrar a escolha: quem exporta uma vez para a pasta do
                // cliente costuma exportar as próximas para lá também.
                cfg.PastaDeExportacao = escolhida;
                cfg.Salvar();
            }
        }
        return (destino, copia);
    }

    /// <summary>
    /// Aprende a voz de um falante recém-nomeado.
    /// </summary>
    /// <remarks>
    /// Roda fora da thread da UI e nunca lança para fora: o nome já foi
    /// aplicado à transcrição, e falhar em aprender a voz não pode desfazer
    /// isso nem travar a janela.
    /// </remarks>
    private async Task AprenderVozAsync(Pedido p)
    {
        if (p.Gravacao is not { Length: > 0 } pasta
            || p.Falante is not { Length: > 0 } falante
            || p.Nome is not { Length: > 0 } nome)
        {
            Responder(new Resposta { Id = p.Id, Voz = "" });
            return;
        }

        string? json = LerTranscricao(pasta);
        if (json is null)
        {
            Responder(new Resposta { Id = p.Id, Voz = "" });
            return;
        }

        var dados = ResultadoDaTranscricao.DeJson(json);
        if (dados is null)
        {
            Responder(new Resposta { Id = p.Id, Voz = "" });
            return;
        }

        // O microfone vai junto, e é lido aqui e não no núcleo: inscrever uma
        // voz é a decisão que persiste entre reuniões, e um bloco em que o dono
        // estava falando envenena o perfil em silêncio. LerUma e não Ler — só a
        // energia do microfone interessa, e a outra faixa seria uma cópia de
        // centenas de MB para nada. Ver AprendizadoDeVozes.TrechosDe.
        var amostra = await Task.Run(() =>
        {
            string caminhoDoMic = Path.Combine(pasta, "mic.wav");
            float[]? mic = File.Exists(caminhoDoMic) ? Faixas.LerUma(caminhoDoMic) : null;
            return new AprendizadoDeVozes(Motores.AoLadoDoExecutavel(), new Vozes())
                // O motor vai junto: nomear um falante de uma transcrição do
                // MOSS grava um vetor de identidade COSTURADA, e a costura pode
                // ter fundido duas pessoas (docs/FASE7-RESULTADOS.md §11.4). A
                // origem não impede a inscrição — permite desfazê-la em bloco.
                .AprenderAsync(pasta, dados.Segments, falante, nome, mic,
                               motor: dados.Engine);
        });

        Responder(new Resposta
        {
            Id = p.Id,
            Voz = amostra is null ? "pouca fala limpa para aprender a voz"
                : amostra.Quarentena ? $"voz de {nome} guardada, aguardando revisão"
                : $"voz de {nome} aprendida",
        });
    }

    /// <summary>Abre o diálogo de pasta do Windows e devolve o que foi escolhido.</summary>
    /// <remarks>
    /// Digitar caminho à mão é onde os erros moram — barra invertida trocada,
    /// espaço no fim, pasta que não existe. O diálogo do sistema não erra
    /// nenhum dos três, e é o mesmo que a exportação já usava.
    /// </remarks>
    private static string? EscolherPasta(string? inicial)
    {
        string ponto = inicial is { Length: > 0 } && Directory.Exists(inicial)
            ? inicial
            : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

        return SeletorDePasta.Escolher(IntPtr.Zero, ponto, "Escolher pasta");
    }

    /// <summary>
    /// Apaga uma gravação inteira: os WAVs, o meta e a transcrição.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A pasta é conferida contra a raiz das gravações antes de qualquer coisa.
    /// A página manda um caminho, e caminho vindo da tela que chega direto a um
    /// <c>Directory.Delete(recursive)</c> é um apagador de disco controlado pelo
    /// HTML — basta um <c>..\..\</c> para virar outra coisa.
    /// </para>
    /// <para>
    /// É a operação mais destrutiva do app: leva junto o áudio original, que não
    /// se refaz. Quem chama é responsável por confirmar antes.
    /// </para>
    /// </remarks>
    private void ApagarGravacao(string? pasta)
    {
        if (pasta is not { Length: > 0 })
            throw new InvalidOperationException("sem gravação");

        string alvo = Path.GetFullPath(pasta);
        string raiz = Path.GetFullPath(pastaDasGravacoes);

        // O separador no fim impede que "…/gravacoes-antigas" passe por estar
        // sob "…/gravacoes" por prefixo de texto.
        if (!alvo.StartsWith(raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException(
                "esta pasta não está na pasta das gravações");

        if (alvo.TrimEnd(Path.DirectorySeparatorChar)
                .Equals(raiz.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("isso apagaria todas as gravações");

        if (!Directory.Exists(alvo))
            throw new InvalidOperationException("a gravação não está mais lá");

        Directory.Delete(alvo, recursive: true);
    }

    /// <summary>
    /// Baixa um pacote de modelo, relatando andamento à tela.
    /// </summary>
    /// <remarks>
    /// O motor de modelos sobe e cai por download: diferente do ASR e da
    /// diarização, não há nada quente para preservar entre chamadas, e um
    /// processo Python parado à toa é memória sem contrapartida.
    /// </remarks>
    private async Task BaixarPacoteAsync(Pedido p)
    {
        var pacote = Catalogo.Pacotes.FirstOrDefault(x => x.Id == p.Modelo)
            ?? throw new InvalidOperationException($"não conheço o pacote {p.Modelo}");

        var motores = Motores.AoLadoDoExecutavel();
        if (!File.Exists(motores.ScriptModelos))
            throw new MotorException(
                $"o motor de modelos não está em {motores.ScriptModelos}");

        // Cabe no disco? A margem de 10% cobre o que o cache do HuggingFace
        // gasta além do peso do modelo — blobs mais links, mais o arredondamento
        // do sistema de arquivos. Sem esta pergunta, o pior desfecho é acabar o
        // espaço no meio de 3 GB: fica um pacote parcial, e a falha aparece na
        // próxima transcrição, longe de onde foi causada.
        long livre = Catalogo.LivreNoDestino(pacote);
        long preciso = (long)(pacote.TamanhoEsperadoBytes * 1.1);
        if (livre >= 0 && livre < preciso)
            throw new InvalidOperationException(
                $"não cabe: {pacote.Nome} precisa de {preciso / 1_000_000_000.0:0.#} GB "
                + $"e há {livre / 1_000_000_000.0:0.#} GB livres no disco de destino.");

        using (var motor = await MotorSidecar.IniciarAsync(
                   motores.Python, [motores.ScriptModelos], CancellationToken.None,
                   Motores.Ambiente()))
        {
            await motor.BaixarAsync(
                pacote.Repositorio,
                // **Onde o GGUF avulso cai, e o erro que isto já cometeu.** Nas
                // famílias de arquivo único o destino é o ARQUIVO, e não a pasta
                // de cache: quem o abre é o llama.cpp (ata) ou o transcribe.cpp
                // (moss), os dois por caminho.
                //
                // Esta linha dizia `Familia == "ata"` e ficou para trás quando a
                // família "moss" chegou, em 04/09/2026. O download funcionou —
                // 0,70 GB, íntegros — e gravou o modelo NO LUGAR da pasta:
                // `motores/moss/modelos` virou um arquivo de 700 MB, o motor
                // procurou `modelos/MOSS-...gguf`, não achou, e a tela continuou
                // dizendo "ausente" sobre um download que deu certo.
                //
                // O `Catalogo.EhArquivoAvulso` é o lugar único dessa pergunta;
                // repeti-la aqui foi o que permitiu as duas discordarem.
                Catalogo.EhArquivoAvulso(pacote)
                    ? Catalogo.ArquivoDoPacote(pacote) : Catalogo.PastaDoPacote(pacote),
                pacote.TamanhoEsperadoBytes,
                (pct, texto) =>
                Responder(new Resposta
                {
                    Id = p.Id,
                    Tipo = "progresso",
                    Etapa = "baixando",
                    Fracao = pct,
                    Texto = texto,
                }),
                arquivo: pacote.Arquivo);
        }

        // O catálogo relê o disco: a tela nunca acredita no que o download
        // disse ter feito, só no que está lá.
        Responder(new Resposta
        {
            Id = p.Id,
            Catalogo = Catalogo.Listar(ConfiguracoesDoApp.Carregar()),
        });
    }

    /// <summary>Apaga um pacote do cache.</summary>
    /// <remarks>
    /// Só apaga pasta de pacote que está no catálogo, e o caminho é montado
    /// aqui a partir do repositório conhecido — nunca vem da página. Um
    /// caminho vindo da tela seria um apagador recursivo controlado pelo HTML.
    /// </remarks>
    private static void RemoverPacote(string? id)
    {
        var pacote = Catalogo.Pacotes.FirstOrDefault(x => x.Id == id)
            ?? throw new InvalidOperationException($"não conheço o pacote {id}");

        // **No arquivo avulso apaga-se o arquivo, e não a pasta.** A pasta é
        // compartilhada — `motores/ata/modelos` guarda todos os GGUF de ata, e
        // `motores/asr/modelos` os de ASR do transcribe.cpp —, e apagá-la para
        // remover um modelo levaria os vizinhos junto, inclusive o que está em
        // uso. Foi assim até 27/10/2026.
        if (Catalogo.EhArquivoAvulso(pacote))
        {
            string arquivo = Catalogo.ArquivoDoPacote(pacote);
            if (File.Exists(arquivo)) File.Delete(arquivo);
            return;
        }

        string pasta = Catalogo.PastaDoPacote(pacote);
        if (Directory.Exists(pasta)) Directory.Delete(pasta, recursive: true);
    }

    /// <summary>
    /// A biblioteca de vozes achatada para a tela.
    /// </summary>
    /// <remarks>
    /// A quarentena aparece <b>junto</b> das demais amostras da pessoa, e não
    /// numa lista à parte: quem decide se a amostra estranha é contaminação ou
    /// uma condição nova legítima precisa ver as outras amostras da mesma pessoa
    /// ao lado. Separar em duas telas obrigaria a decidir sem a comparação, que
    /// é justamente o que a decisão exige.
    /// </remarks>
    private void ResponderVozes(int id, bool fez = true,
                                string motivo = "a biblioteca de vozes mudou; a tela foi atualizada")
    {
        var (vozes, parecidos) = VozesConhecidas();
        Responder(new Resposta
        {
            Id = id, Vozes = vozes, Parecidos = parecidos,
            Erro = fez ? null : motivo,
        });
    }

    private static (List<PessoaResumo>, List<ParDeVozes>) VozesConhecidas()
    {
        var vozes = new Vozes();
        var lista = new List<PessoaResumo>();

        foreach (string pessoa in vozes.Pessoas())
        {
            var perfil = vozes.Perfil(pessoa);
            if (perfil is null) continue;

            var resumo = new PessoaResumo { Nome = pessoa };
            for (int i = 0; i < perfil.Amostras.Count; i++)
            {
                var a = perfil.Amostras[i];
                resumo.Amostras.Add(new AmostraResumo
                {
                    Indice = i,
                    Semelhanca = vozes.SemelhancaNoPerfil(pessoa, i) is double s
                                     ? Math.Round(s, 2) : null,
                    CriadaEm = a.CriadaEm,
                    DuracaoS = a.DuracaoS,
                    Gravacao = a.Origem.Gravacao,
                    Faixa = a.Origem.Faixa,
                    T0 = a.Origem.T0,
                    T1 = a.Origem.T1,
                    Dispositivo = a.Origem.Dispositivo,
                    Quarentena = a.Quarentena,
                    OutroModelo = Vozes.ModeloDe(a) != Vozes.ModeloDeVozPadrao,
                    RegrasAntigas = Vozes.RegrasDe(a) != Vozes.RegrasAtuais,
                    // Conferir que o arquivo existe, e não só que o campo está
                    // preenchido: amostra antiga pode apontar para um recorte
                    // que foi apagado, e a tela precisa desabilitar o play em
                    // vez de oferecer um som que não vem.
                    Trecho = a.Trecho is { Length: > 0 }
                             && File.Exists(vozes.CaminhoDoTrecho(a.Trecho))
                                 ? a.Trecho.Replace('\\', '/') : null,
                });
            }
            lista.Add(resumo);
        }
        var parecidos = vozes.Parecidos()
            .Select(par => new ParDeVozes { A = par.A, B = par.B, Semelhanca = Math.Round(par.Semelhanca, 2) })
            .ToList();
        return (lista, parecidos);
    }

    /// <summary>
    /// Grava a transcrição editada por cima da que estava lá.
    /// </summary>
    /// <remarks>
    /// Escrita atômica pelo mesmo motivo do resto do projeto: a alternativa é
    /// um desligamento no meio deixar o arquivo pela metade, e aqui isso
    /// custaria a revisão inteira de uma reunião.
    /// </remarks>
    private static void SalvarTranscricao(string? pasta, string? conteudo)
    {
        if (pasta is not { Length: > 0 } || conteudo is not { Length: > 0 })
            throw new InvalidOperationException("nada para salvar");

        // Conferir que é JSON antes de gravar: escrever lixo aqui apagaria a
        // transcrição, e o erro só apareceria na próxima abertura.
        using (JsonDocument.Parse(conteudo)) { }

        string destino = Path.Combine(pasta, "transcricao.json");
        string tmp = destino + ".tmp";
        File.WriteAllText(tmp, conteudo);
        File.Move(tmp, destino, overwrite: true);
    }

    private static string? LerTranscricao(string? pasta)
    {
        if (pasta is not { Length: > 0 }) return null;
        string caminho = Path.Combine(pasta, "transcricao.json");
        return File.Exists(caminho) ? File.ReadAllText(caminho) : null;
    }

    private static EstadoDoClaude EstadoDoClaude()
    {
        var e = ConexaoComClaude.Estado(ConexaoComClaude.ArquivoDeConfiguracao(), Executavel());
        return new EstadoDoClaude
        {
            Encontrado = e.ClaudeEncontrado, Conectado = e.Conectado,
            NesteExecutavel = e.NesteExecutavel, Arquivo = e.Arquivo, Erro = e.Erro,
        };
    }

    /// <summary>Este executável — o que o Claude Desktop vai abrir com <c>--mcp</c>.</summary>
    private static string Executavel() =>
        Environment.ProcessPath ?? throw new InvalidOperationException("não sei onde o PulseMeet.exe está");

    private void Responder(Resposta r) =>
        responder(JsonSerializer.Serialize(r, PonteJson.Default.Resposta));

    /// <summary>
    /// A janela do app voltou a ter foco. A aba Ata procura a proposta do
    /// Claude nessa hora — é o que acontece quando a pessoa sai do Claude
    /// Desktop e volta. O app não vigia o disco.
    /// </summary>
    public void JanelaAtivada() => Responder(new Resposta { Id = 0, Tipo = "janela" });

    /// <summary>
    /// O que a op <c>ata</c> devolve, e as da conferência também: a ata, o
    /// registro e a proposta que espera um gesto.
    /// </summary>
    private static Resposta RespostaDaAta(int id, string pasta)
    {
        string caminho = Path.Combine(pasta, "ata.md");
        var proposta = Conferencia.LerProposta(pasta);
        var conferencia = Conferencia.Ler(pasta);
        var nomes = conferencia is null ? null : Nomes(pasta);
        return new Resposta
        {
            Id = id,
            Ata = File.Exists(caminho) ? File.ReadAllText(caminho) : null,
            // Ata mais velha que a transcrição significa que alguém corrigiu o
            // texto depois — e a ata ficou desatualizada sem ninguém avisar.
            AtaVelha = EstadoDaAta.EstaVelha(pasta),
            Observacoes = GeracaoDeAta.LerObservacoes(pasta),
            Conferencia = conferencia,
            Nomes = nomes is null ? null : new NomesResumo { Cliente = nomes.Cliente, Casa = nomes.Casa },
            Proposta = proposta is null ? null
                : new PropostaResumo { Itens = proposta.Itens.Count, CriadaEm = proposta.CriadaEm },
        };
    }

    /// <summary>O painel do projeto, com o estado que o Claude propôs, quando há.</summary>
    private Resposta RespostaDoProjeto(int id, string cliente, string projeto) => new()
    {
        Id = id,
        Painel = MeetingApp.Nucleo.Projeto.ProjetoParaTela.De(
            MeetingApp.Nucleo.Projeto.LeitorDoProjeto.Ler(pastaDasGravacoes, cliente, projeto),
            DateOnly.FromDateTime(DateTime.Now)),
        EstadoProposto = MeetingApp.Nucleo.Projeto.EstadoPropostoDoProjeto.Ler(pastaDasGravacoes, cliente, projeto),
    };

    /// <summary>Como a ata chama cada lado quando o pendente não tem nome.</summary>
    /// <summary>Uma escrita do painel por vez: duas ao mesmo tempo disputariam o mesmo <c>.tmp</c>.</summary>
    private static readonly object TravaDoPainel = new();

    /// <summary>
    /// Reescreve o painel compartilhado do projeto, fora do caminho da resposta.
    /// </summary>
    /// <remarks>
    /// Não faz nada sem a pasta dos painéis (Ajustes › Geral) ou sem o projeto
    /// marcado para compartilhar. <b>Nada daqui chega à pessoa</b>: a ação dela
    /// já terminou bem, e o painel que não se escreveu fica para a próxima
    /// atualização (desenho do envio, §5.1).
    /// </remarks>
    private void AtualizarOPainel(string? cliente, string? projeto)
    {
        try
        {
            if (cliente is not { Length: > 0 } c || projeto is not { Length: > 0 } pr) return;
            var cfg = ConfiguracoesDoApp.Carregar();
            if (cfg.PastaDosPaineis is not { Length: > 0 } destino) return;
            if (_projetos.Preferencias(c, pr)?.CompartilharPainel != true) return;
            string raiz = pastaDasGravacoes;
            var nomes = new NomesDosLados(c, cfg.NomeDaCasa());
            _ = Task.Run(() =>
            {
                try
                {
                    lock (TravaDoPainel)
                        MeetingApp.Nucleo.Envio.PainelCompartilhado.Atualizar(raiz, c, pr, destino, nomes, DateTimeOffset.Now);
                }
                catch (Exception) { /* fica para a próxima */ }
            });
        }
        catch (Exception) { /* idem: a ação da pessoa não depende do painel */ }
    }

    private void AtualizarOPainelDa(string pasta)
    {
        var v = DadosDaReuniao.Ler(pasta);
        AtualizarOPainel(v.Cliente, v.Projeto);
    }

    private static NomesDosLados Nomes(string pasta) =>
        new(DadosDaReuniao.Ler(pasta).Cliente, ConfiguracoesDoApp.Carregar().NomeDaCasa());

    /// <summary>
    /// Um balão da bandeja, e nunca uma exceção que suba.
    /// </summary>
    /// <remarks>
    /// O aviso é conveniência; a transcrição já terminou quando ele sai. Deixar
    /// uma falha de Shell_NotifyIcon derrubar a tarefa perderia o
    /// <c>EmpurrarTranscricoes</c> que vem depois — e aí a tela ficaria com a
    /// barra parada para sempre, que é justamente o defeito que esta fase
    /// conserta.
    /// </remarks>
    // ───────────────────────────────────────────── o lembrete do briefing

    private System.Threading.Timer? _relogioDoBriefing;
    private int _rodandoBriefing;
    private BriefingPendente? _briefingPendente;

    /// <summary>
    /// Liga o relógio do lembrete: a primeira rodada um minuto depois de o app
    /// subir, e depois a cada 30 minutos. Ver <see cref="RodadaDoBriefingAsync"/>.
    /// </summary>
    public void ComecarOLembreteDoBriefing() =>
        _relogioDoBriefing ??= new System.Threading.Timer(_ => _ = RodadaDoBriefingAsync(), null,
            TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(30));

    /// <summary>
    /// Uma rodada do lembrete da véspera (desenho do briefing, §7): os eventos de
    /// hoje e de amanhã que pertencem a um projeto com o lembrete ligado e com
    /// algo a dizer viram um balão na bandeja, uma vez por evento.
    /// </summary>
    /// <remarks>
    /// Sem projeto com o lembrete ligado, ou sem agenda autorizada, volta sem
    /// tocar na rede. Tudo num <c>try</c> que engole, e uma rodada não começa
    /// enquanto a anterior roda: nada disto pode chegar ao gravador.
    /// </remarks>
    private async Task RodadaDoBriefingAsync()
    {
        if (Interlocked.Exchange(ref _rodandoBriefing, 1) == 1) return;
        try
        {
            var ligados = new HashSet<string>();
            foreach (string c in _projetos.ListarClientes())
                foreach (string pr in _projetos.ListarProjetos(c))
                    if (_projetos.Preferencias(c, pr)?.LembrarBriefing == true)
                        ligados.Add(MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(c) + "--" + MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(pr));
            if (ligados.Count == 0 || !MeetingRecorder.Agenda.ClienteDaAgenda.EstaAutorizado()) return;

            using var agenda = new MeetingRecorder.Agenda.ClienteDaAgenda();
            var hoje = DateOnly.FromDateTime(DateTime.Now);
            var deHoje = await agenda.DoDiaAsync(hoje);
            var deAmanha = await agenda.DoDiaAsync(hoje.AddDays(1));
            bool Bom(MeetingRecorder.Agenda.Proximas x) => x.Status is MeetingRecorder.Agenda.StatusDaAgenda.Ok or MeetingRecorder.Agenda.StatusDaAgenda.SemEvento;
            if (!Bom(deHoje) || !Bom(deAmanha)) return;

            var series = new Dictionary<string, string?>();
            var contagens = new Dictionary<string, MeetingApp.Nucleo.Projeto.ContagensDoBriefing>();
            List<MeetingApp.Nucleo.Projeto.EventoDoProjeto> Ligar(MeetingRecorder.Agenda.Proximas x)
            {
                var lista = new List<MeetingApp.Nucleo.Projeto.EventoDoProjeto>();
                foreach (var e in x.Eventos)
                {
                    if (e.Inicio is not { } inicio) continue;
                    if (MeetingApp.Nucleo.Projeto.ProjetoDaAgenda.Achar(pastaDasGravacoes, e.Id, e.Titulo) is not { } p) continue;
                    string chave = MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(p.Cliente) + "--" + MeetingApp.Nucleo.Projeto.ArquivoDoProjeto.Chave(p.Projeto);
                    if (!ligados.Contains(chave)) continue;
                    var registro = MeetingApp.Nucleo.Projeto.LeitorDoProjeto.Ler(pastaDasGravacoes, p.Cliente, p.Projeto);
                    var b = MeetingApp.Nucleo.Projeto.Briefing.Montar(registro, p.Projeto, NomesDosLados.Nenhum, hoje, p.Serie);
                    if (!b.TemOQueDizer) continue;
                    series[e.Id] = p.Serie;
                    contagens[e.Id] = MeetingApp.Nucleo.Projeto.ContagensDoBriefing.De(registro, hoje);
                    lista.Add(new MeetingApp.Nucleo.Projeto.EventoDoProjeto(e.Id, e.Titulo, inicio, p.Cliente, p.Projeto));
                }
                return lista;
            }

            var avisados = MeetingApp.Nucleo.Projeto.LembreteDeBriefing.LerAvisados();
            var avisos = MeetingApp.Nucleo.Projeto.LembreteDeBriefing.Decidir(DateTimeOffset.Now, Ligar(deHoje), Ligar(deAmanha), avisados);
            foreach (var a in avisos)
            {
                Avisar(a.Texto);
                _briefingPendente = new BriefingPendente
                {
                    Cliente = a.Cliente, Projeto = a.Projeto, Titulo = a.Titulo,
                    Inicio = a.Inicio.ToString("o", System.Globalization.CultureInfo.InvariantCulture), Texto = a.Texto,
                    Serie = series.GetValueOrDefault(a.Chave.Split('@')[0]),
                    ClienteNome = a.Cliente,
                    Contagens = contagens.TryGetValue(a.Chave.Split('@')[0], out var ct)
                        ? new ContagensDoBriefingJson
                        {
                            VencidasCliente = ct.VencidasDoCliente, AbertasCliente = ct.AbertasDoCliente,
                            AbertasNossas = ct.AbertasNossas, UltimaConferida = ct.UltimaConferida,
                        }
                        : null,
                };
                Responder(new Resposta { Id = 0, Tipo = "briefing", BriefingPendente = _briefingPendente });
            }
            if (avisos.Count > 0)
                MeetingApp.Nucleo.Projeto.LembreteDeBriefing.GuardarAvisados(avisados.Concat(avisos.Select(a => a.Chave)));
        }
        catch (Exception)
        {
            // O lembrete é um conforto: a rodada seguinte tenta de novo.
        }
        finally
        {
            Interlocked.Exchange(ref _rodandoBriefing, 0);
        }
    }

    private void Avisar(string texto)
    {
        try { avisar(texto); }
        catch { /* a bandeja pode estar indo embora; o estado já foi registrado */ }
    }

    /// <summary>As gravações que o gravador deixou, mais recentes primeiro.</summary>
    private List<GravacaoResumo> Listar()
    {
        if (!Directory.Exists(pastaDasGravacoes)) return [];

        // As pendências da formalização conferida são do projeto: a que uma
        // reunião posterior fechou deixa de contar na de origem. Uma leitura por
        // listagem, e não por linha. Ver Nucleo/Projeto/LeitorDoProjeto.cs.
        var abertas = MeetingApp.Nucleo.Projeto.LeitorDoProjeto.AbertasPorReuniao(pastaDasGravacoes);

        var lista = new List<GravacaoResumo>();
        foreach (string pasta in Directory.EnumerateDirectories(pastaDasGravacoes))
        {
            string meta = Path.Combine(pasta, "meta.json");
            if (!File.Exists(meta)) continue;

            try
            {
                lista.Add(LerResumo(pasta, meta, abertas));
            }
            catch (Exception)
            {
                // Uma gravação ilegível não pode esconder as outras da lista.
            }
        }
        return [.. lista.OrderByDescending(g => g.Nome)];
    }

    private static GravacaoResumo LerResumo(string pasta, string caminhoMeta,
                                            IReadOnlyDictionary<string, int>? abertas = null)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(caminhoMeta));
        var raiz = doc.RootElement;

        double duracao = raiz.TryGetProperty("duration_s", out var d) ? d.GetDouble() : 0;
        var avisos = new List<string>();

        if (raiz.TryGetProperty("tracks", out var faixas))
        {
            foreach (var faixa in faixas.EnumerateObject())
            {
                string nome = faixa.Name == "mic" ? "microfone" : "áudio do sistema";
                var t = faixa.Value;

                if (t.TryGetProperty("no_audio", out var sem) && sem.GetBoolean())
                    avisos.Add($"O {nome} não teve áudio nenhum.");
                else if (t.TryGetProperty("usable_pct", out var util) && util.GetDouble() < 20)
                    avisos.Add($"O {nome} tem só {util.GetDouble():F0}% de conteúdo útil.");

                // Campo novo do gravador nativo, que até agora ninguém lia.
                if (t.TryGetProperty("disconnected", out var caiu) && caiu.GetBoolean())
                    avisos.Add($"O dispositivo do {nome} caiu durante a gravação.");
            }
        }

        string? titulo = null;
        int convidados = 0;
        var nomes = new List<string>();
        if (raiz.TryGetProperty("meeting", out var reuniao))
        {
            if (reuniao.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String)
                titulo = t.GetString();
            if (reuniao.TryGetProperty("attendees", out var a) && a.ValueKind == JsonValueKind.Array)
            {
                convidados = a.GetArrayLength();
                foreach (var n in a.EnumerateArray())
                    if (n.ValueKind == JsonValueKind.String && n.GetString() is { Length: > 0 } nome)
                        nomes.Add(nome);
            }
        }

        // O vínculo com cliente/projeto vem junto na lista, e não por pedido
        // separado: são dois campos por gravação, e um pedido por cartão faria a
        // lista piscar preenchendo-se aos poucos.
        var dados = DadosDaReuniao.Ler(pasta);

        // Um parcial é texto de verdade — e é meia transcrição. A gravação conta
        // como transcrita porque a reunião está lá para ler, mas quem abrir
        // precisa saber por que ninguém tem nome. Ver Nucleo/Retomada.cs.
        if (Retomada.EstaPendente(pasta))
            avisos.Add("A transcrição foi interrompida antes de separar os falantes. "
                       + "Transcreva de novo para completá-la — o texto já pronto é aproveitado.");

        // Na lista, e não num pedido por linha: são poucos campos por gravação,
        // e um pedido por linha faria a lista piscar preenchendo-se aos poucos —
        // o mesmo argumento do vínculo, logo acima.
        var ata = EstadoDaAta.Ler(pasta);

        return new GravacaoResumo
        {
            Nome = Path.GetFileName(pasta),
            Caminho = pasta,
            DuracaoS = duracao,
            Titulo = titulo,
            Convidados = convidados,
            Transcrita = File.Exists(Path.Combine(pasta, "transcricao.json")),
            Cliente = dados.Cliente,
            Projeto = dados.Projeto,
            TipoDeReuniao = dados.Tipo,
            ComNotas = Notas.Existem(pasta),
            Avisos = avisos,
            Nomes = nomes,
            TemAta = ata.Existe,
            AtaVelha = ata.Velha,
            AtaEstado = ata.Conferencia,
            Pendencias = abertas is not null && abertas.TryGetValue(Path.GetFileName(pasta), out int doProjeto)
                ? doProjeto : ata.Pendencias,
            PendenciasInicio = [.. ata.PrimeirasPendencias],
            Resumo = ata.Resumo,
            NotasInicio = Notas.Inicio(pasta),
            VideoInicioS = VideoDaTela.Ler(pasta)?.InicioS,
        };
    }
}
