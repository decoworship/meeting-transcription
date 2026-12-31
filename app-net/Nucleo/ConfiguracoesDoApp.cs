using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeetingApp.Nucleo;

/// <summary>
/// As preferências do aplicativo, persistidas entre execuções.
/// </summary>
/// <remarks>
/// <para>
/// Arquivo próprio, e não o <c>config.json</c> do app Python: as chaves são
/// outras, e escrever no arquivo dele arriscaria confundir a ferramenta que
/// ainda está em produção. Fica ao lado dos demais dados, em
/// <c>~/.meeting-transcription/</c>.
/// </para>
/// <para>
/// O que é <b>por projeto</b> — modelo, idioma, vocabulário — mora no
/// <see cref="Projetos"/>. Aqui fica só o que vale para o app inteiro.
/// </para>
/// </remarks>
public sealed class ConfiguracoesDoApp
{
    /// <summary>Onde procurar as gravações. Vazio significa a pasta do gravador.</summary>
    [JsonPropertyName("pasta_das_gravacoes")] public string? PastaDasGravacoes { get; set; }

    /// <summary>Para onde a cópia da exportação vai, quando pedida.</summary>
    [JsonPropertyName("pasta_de_exportacao")] public string? PastaDeExportacao { get; set; }

    /// <summary>
    /// Onde as atas exportadas vão parar.
    /// </summary>
    /// <remarks>
    /// Separada da pasta de transcrições porque os dois arquivos têm destino e
    /// finalidade diferentes: a transcrição é material de trabalho, que se
    /// consulta e se corrige; a ata é o que se manda para fora — para o cliente,
    /// para o time, para a pasta do projeto. Misturá-las obrigaria a escolher a
    /// pasta na hora de exportar, toda vez.
    /// </remarks>
    [JsonPropertyName("pasta_de_atas")] public string? PastaDeAtas { get; set; }

    /// <summary>
    /// Onde o app escreve o painel de pendências de cada projeto marcado para
    /// compartilhar — uma pasta do OneDrive ou do Google Drive, cujo link a
    /// pessoa compartilha uma vez. Vazio, nenhum painel é escrito.
    /// </summary>
    [JsonPropertyName("pasta_dos_paineis")] public string? PastaDosPaineis { get; set; }

    /// <summary>
    /// Mostrar o botão de transcrever de novo numa reunião já transcrita.
    /// </summary>
    /// <remarks>
    /// Desligado por padrão, a pedido do dono do produto: refazer sobrescreve o
    /// que foi revisado — nomes de falante, texto corrigido — e uma reunião de
    /// duas horas custa meia hora de GPU. É uma ação de exceção, e um botão
    /// permanente a transformaria numa ação de rotina, ao alcance de um clique
    /// distraído.
    /// </remarks>
    [JsonPropertyName("permitir_retranscrever")] public bool PermitirRetranscrever { get; set; }

    /// <summary>Modelo de ASR usado quando o projeto não diz outro.</summary>
    [JsonPropertyName("modelo_padrao")] public string ModeloPadrao { get; set; } = ModeloDeFabrica;

    /// <summary>
    /// O padrão de fábrica. No Mac é o Parakeet Ultra: o faster-whisper não tem
    /// caminho para o Metal e o large-v3 rodaria na CPU.
    /// </summary>
    public static string ModeloDeFabrica =>
        OperatingSystem.IsMacOS() ? "parakeet-ultra" : "large-v3";

    [JsonPropertyName("diarizacao_padrao")] public string DiarizacaoPadrao { get; set; } = DiarizacaoDeFabrica;

    /// <summary>
    /// O separador de falantes de fábrica. No Mac ele roda no processador, e
    /// 24 s de conversa levaram 50,6 s com o community-1 e 3,3 s com o
    /// nemotron-3 (M1 virtual do GitHub, 30/12/2026).
    /// </summary>
    public static string DiarizacaoDeFabrica =>
        OperatingSystem.IsMacOS() ? "nemotron-3" : "community-1";

    /// <summary>
    /// Qual motor produz texto e falante: <c>"classico"</c> ou <c>"moss"</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>O padrão é o clássico, e ele não se troca sozinho.</b> O
    /// <c>"classico"</c> é o pipeline de dois motores que roda desde a Fase 2 —
    /// faster-whisper para o texto, pyannote para o falante, cruzados por
    /// sobreposição temporal. O <c>"moss"</c> é o
    /// <c>MOSS-Transcribe-Diarize</c>, que faz os dois numa passada, e que a
    /// Fase 7 mediu ganhando no texto e no falante
    /// (<c>docs/FASE7-RESULTADOS.md</c> §7.4).
    /// </para>
    /// <para>
    /// <b>Ganhar na régua não é motivo para virar padrão</b>, e a chave existe
    /// justamente para isso: a gravação fica salva, então dá para transcrever a
    /// mesma reunião nos dois motores e comparar, e voltar atrás a qualquer
    /// momento. O que ainda não foi medido: a estrutura da ata saída do MOSS
    /// (<c>docs/FASE7-BACKEND.md</c> D2) e o que ele faz com a gravação
    /// enquanto disputa a placa (D1).
    /// </para>
    /// <para>
    /// <b>O vocabulário funciona diferente nos dois</b>, e quem trocar precisa
    /// saber: nenhum runtime ggml expõe o <c>hotwords</c> do MOSS — não é
    /// configuração, é ausência (§12.1) —, então nele o vocabulário só age
    /// depois, pela <see cref="CorrecaoFonetica"/> e pela
    /// <c>RevisaoDeTermos</c>. Termo que o modelo não ouviu não volta por
    /// pós-processamento.
    /// </para>
    /// <para>
    /// Valor desconhecido cai no clássico, e não levanta erro: esta chave é
    /// editável à mão num arquivo, e um <c>app.json</c> com um typo não pode
    /// impedir alguém de transcrever.
    /// </para>
    /// </remarks>
    [JsonPropertyName("motor_de_transcricao")]
    public string MotorDeTranscricao { get; set; } = Vozes.MotorClassico;

    /// <summary>
    /// Qual motor separa falantes. <b>Um valor só desde 22/09/2026:</b>
    /// <c>"onnx"</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>A chave nasceu com dois valores e ficou com um.</b> O <c>torch</c>
    /// era o pyannote como sempre foi, desde a Fase 2; o <c>onnx</c> é o porte
    /// de 18/09/2026 (<c>docs/DIARIZACAO-ONNX.md</c>) para ONNX Runtime +
    /// numpy. As réguas fecharam com as decisões de falante idênticas ao torch
    /// (acordo 1,0000 na gravação de referência e nas quatro do acervo) e mais
    /// rápido: 7,91x o tempo real na GPU contra 5,17x do torch, e roda também
    /// sem GPU nenhuma.
    /// </para>
    /// <para>
    /// <b>O que fechou a questão foi o tamanho.</b> Com a voz também portada,
    /// nada mais no app importava torch — e carregar 3,6 GB para não usá-los
    /// não se defende. O torch saiu do <c>tools/empacotar_motores.sh</c>, e com
    /// ele o ramo <c>torch</c> deixou de ter como rodar.
    /// </para>
    /// <para>
    /// Valor desconhecido cai no <c>onnx</c>, e não levanta erro — e isso
    /// inclui um <c>"torch"</c> deixado para trás por quem testou o porte.
    /// Esta chave é editável à mão num arquivo, e um <c>app.json</c> com um
    /// valor que já existiu não pode impedir alguém de separar falantes numa
    /// reunião que já aconteceu. A mesma decisão do
    /// <see cref="MotorDeTranscricao"/> quando o MOSS saiu — só que aqui quem
    /// confere é o próprio motor Python (<c>escolher_motor</c> em
    /// <c>motores/diarizacao/motor.py</c>), e não este lado.
    /// </para>
    /// </remarks>
    [JsonPropertyName("motor_de_diarizacao")]
    public string MotorDeDiarizacao { get; set; } = "onnx";

    /// <summary>
    /// Mostrar a transcrição na tela durante a própria reunião.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Nasce desligada, e não é distração de segurança.</b> Enquanto o
    /// <c>SUP-2</c> do <c>docs/BACKLOG.md</c> estiver aberto — a máquina do
    /// segundo usuário desliga sozinha sob carga de GPU — ligar qualquer coisa
    /// ao vivo naquela máquina custaria a reunião, e não uma transcrição que a
    /// retomada devolve. Quem liga está aceitando a troca na própria máquina.
    /// </para>
    /// <para>
    /// <b>Não é tempo real.</b> São blocos de 3 minutos: uma frase dita no
    /// minuto 10 aparece entre o 12 e o 13. A tela chama isto de "consciência da
    /// reunião" de propósito — a palavra "tempo real" promete três segundos.
    /// </para>
    /// <para>
    /// Hoje só funciona com o <see cref="MotorDeTranscricao"/> em <c>"moss"</c>:
    /// ele devolve texto e falante numa passada, a ~10× o tempo real. Ver
    /// <see cref="SessaoAoVivo.OQueImpede"/>.
    /// </para>
    /// </remarks>
    [JsonPropertyName("transcricao_ao_vivo")] public bool TranscricaoAoVivo { get; set; }

    /// <summary>
    /// A legenda ao vivo — texto sub-segundo durante a reunião.
    /// </summary>
    /// <remarks>
    /// <b>Nasce desligada</b>, como tudo o que roda durante a gravação: o
    /// <c>SUP-2</c> segue aberto, e ao vivo um desligamento custa a reunião, não
    /// uma transcrição. **E ela não convive com a
    /// <see cref="TranscricaoAoVivo"/>** — as duas juntas derrubam a legenda de
    /// 2,46x para 0,45x na 2060 (docs/FASE7-ROTA.md §4).
    /// </remarks>
    [JsonPropertyName("legenda_ao_vivo")] public bool LegendaAoVivo { get; set; }

    /// <summary>
    /// O nome de quem fala direto na legenda, durante a reunião (30/09/2026, em
    /// teste).
    /// </summary>
    /// <remarks>
    /// <b>Nasce desligada</b> e só vale com a <see cref="LegendaAoVivo"/>: roda o
    /// Nemotron-3 ao lado dela, em outro sidecar, e isso custa ~1,5 GB de placa
    /// a mais (docs/NEMOTRON-DIARIZACAO.md §4b). Ver <see cref="Nucleo.FalantesAoVivo"/>.
    /// </remarks>
    [JsonPropertyName("falantes_ao_vivo")] public bool FalantesAoVivo { get; set; }

    /// <summary>
    /// Perguntar ao modelo o que já aconteceu, durante a própria reunião.
    /// </summary>
    /// <remarks>
    /// <b>Nasce desligada</b>, como tudo o que sobe modelo durante a gravação.
    /// E ela tem um motivo próprio para ter chave, dito pelo dono do produto em
    /// 16/09/2026: é para poder <b>desligar</b> quando a máquina estiver sendo
    /// usada para outra coisa. O motor de ata sobe por pergunta e devolve a
    /// placa, mas enquanto ele responde a legenda engasga.
    /// <para>
    /// Ao contrário da <see cref="LegendaAoVivo"/> e da
    /// <see cref="TranscricaoAoVivo"/>, <b>esta convive com as duas</b>: ela não
    /// fica residente, e quem paga a conta é a janela de uma hora
    /// (<c>PerguntaDaReuniao.JanelaMaximaMinutos</c>).
    /// </para>
    /// </remarks>
    [JsonPropertyName("perguntar_ao_vivo")] public bool PerguntarAoVivo { get; set; }

    /// <summary>
    /// Deixar o modelo de pé entre perguntas, para perguntar em sequência.
    /// </summary>
    /// <remarks>
    /// <b>Nasce desligada, e o motivo é medido.</b> Ligada, ela transforma o
    /// motor no <b>terceiro contexto CUDA residente</b> — que é exatamente a
    /// carga que derrubou a legenda de 2,46x para 0,45x em 11/09/2026
    /// (docs/FASE7-ROTA.md §4). Desligada, o motor sobe por pergunta e devolve
    /// a placa em ~20 s.
    /// <para>
    /// O que ela compra: a primeira pergunta paga a carga, as seguintes só o
    /// tempo de gerar. É para quem vai perguntar várias coisas seguidas.
    /// </para>
    /// <para>
    /// <b>Ela não é permissão para o processo viver para sempre.</b> O motor
    /// morre ao parar a gravação, depois de
    /// <c>MotorQuente.OciosoPadrao</c> sem pergunta, e ao desligar a chave.
    /// </para>
    /// </remarks>
    [JsonPropertyName("modelo_quente")] public bool ModeloQuente { get; set; }

    /// <summary>A chave conferida contra os dois valores que existem.</summary>
    /// <remarks>
    /// Portão único, como o <see cref="TemaAceito"/>: quem lê a chave lê por
    /// aqui, e o que sai daqui é uma das duas constantes deste repositório.
    /// </remarks>
    /// <remarks>
    /// <b>Desde 17/09/2026 só há um motor</b>, e a função sobrevive por isso: um
    /// <c>app.json</c> com <c>"moss"</c> escrito lá — e eles existem, de quem
    /// experimentou — precisa voltar ao clássico em silêncio, e não recusar a
    /// transcrição. Ver docs/CONVERGENCIA.md, "O MOSS é o primeiro a sair".
    /// </remarks>
    public static string MotorAceito(string? motor) => Vozes.MotorClassico;

    /// <summary>
    /// Corrigir a grafia dos termos do projeto no texto transcrito.
    /// </summary>
    /// <remarks>
    /// Ligada por padrão, ao contrário do filtro de silêncio: ela <b>troca</b>
    /// palavra por palavra do vocabulário que o usuário mesmo escreveu, e cada
    /// troca fica marcada na revisão e é reversível num clique. O erro que ela
    /// corrige — "Dimi" virando "Jimmy" — aparece em toda reunião; o erro que
    /// ela pode cometer aparece marcado.
    /// </remarks>
    [JsonPropertyName("correcao_fonetica")] public bool CorrecaoFonetica { get; set; } = true;

    /// <summary>
    /// Usar o modelo para achar trocas que a regra não alcança.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Desligada por padrão, e não por desconfiança.</b> A revisão de termos
    /// acontece de qualquer jeito pela regra determinística
    /// (<see cref="RevisaoDeTermos"/>), sem download e sem GPU. Esta chave
    /// acrescenta um segundo propositor, e ele custa 640 MB baixados e uma
    /// passada a mais na placa — custo que só se justifica para quem sente
    /// falta dos casos que a regra não pega.
    /// </para>
    /// <para>
    /// <b>O que ela muda, medido em 25/08 sobre dez erros reais:</b> a regra
    /// acerta 3, o Gemma acerta 8. A diferença são os que precisam de contexto
    /// — "Cláudio" por "Claude", "sexta" por "cesta" —, que distância de edição
    /// não alcança porque as duas palavras são português correto.
    /// </para>
    /// <para>
    /// O modelo <b>propõe</b>; quem decide continua sendo a mesma validação
    /// determinística, e toda troca fica marcada e reversível. Ver
    /// <see cref="PropositorDeModelo"/>.
    /// </para>
    /// </remarks>
    [JsonPropertyName("revisao_com_modelo")] public bool RevisaoComModelo { get; set; }

    /// <summary>
    /// Descartar os trechos que o ASR inventou sobre silêncio digital.
    /// </summary>
    /// <remarks>
    /// Desligado por padrão: o filtro remove texto, e remover texto por engano
    /// é o erro caro dos dois. Quem liga está trocando ~5% de invenção
    /// (FASE0 6-A) pelo risco de perder uma fala baixa mal gravada. Ver
    /// <see cref="FiltroDeSilencio"/>.
    /// </remarks>
    [JsonPropertyName("filtrar_silencio")] public bool FiltrarSilencio { get; set; }

    /// <summary>
    /// Mandar o vocabulário do projeto ao ASR como <c>hotwords</c>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Desligado por padrão</b>, e a chave existe mais para poder medir do
    /// que para escolher. O vocabulário tem dois usos que sempre andaram
    /// juntos: enviesar o modelo enquanto ele transcreve, e corrigir a grafia
    /// depois (<see cref="CorrecaoFonetica"/>). A Fase 0 mediu que os dois
    /// recuperam nomes na mesma medida — 36 contra 36 — e concluiu que o
    /// primeiro era dispensável. A correção foi escrita; o hotwords ficou
    /// ligado por esquecimento.
    /// </para>
    /// <para>
    /// O que ele cobrava, medido em duas gravações: <b>207 segmentos contra
    /// 787</b> no mesmo áudio, 84,1% de cobertura da fala contra 89,8%, e 1514 s
    /// de decodificação contra 331 s. Segmento longo é falante errado, porque a
    /// atribuição é um rótulo por segmento. Ver docs/FASE6.md §4.1.
    /// </para>
    /// <para>
    /// Ligar continua sendo possível porque a régua da §5 pede exatamente esta
    /// comparação — o mesmo app, no mesmo áudio, com e sem — e porque quem
    /// tiver vocabulário muito fora do comum pode querer os dois.
    /// </para>
    /// </remarks>
    [JsonPropertyName("usar_hotwords")] public bool UsarHotwords { get; set; }

    /// <summary>O GGUF que escreve as atas, dentro de motores/ata/modelos.</summary>
    /// <remarks>
    /// Nome de arquivo, e não caminho: o motor sabe onde a pasta fica, e guardar
    /// caminho absoluto quebraria no dia em que o app mudasse de lugar.
    /// </remarks>
    [JsonPropertyName("modelo_de_ata")] public string ModeloDeAta { get; set; }
        = "qwen3-4b-instruct-q4km.gguf";

    /// <summary>
    /// Qual modelo responde às perguntas durante a reunião.
    /// </summary>
    /// <remarks>
    /// <b>Separado do <see cref="ModeloDeAta"/> por decisão de 16/09/2026</b>, e
    /// a razão é que as duas tarefas rodam em mundos diferentes: a ata roda com
    /// a reunião encerrada e a placa livre, e pode pagar um modelo grande; a
    /// pergunta divide a placa com a legenda e tem vinte segundos para
    /// responder. O estudo escolheu modelos diferentes para cada uma
    /// (docs/ESTUDO-RESUMO-AO-VIVO.md §10).
    /// <para>
    /// <b>Vazio significa "o mesmo da ata"</b>, e não um modelo escolhido por
    /// nós: uma instalação que já existe não pode mudar de comportamento porque
    /// uma chave nova apareceu, nem apontar para um GGUF que talvez nem esteja
    /// em disco. Ver <see cref="ModeloParaPergunta"/>.
    /// </para>
    /// </remarks>
    [JsonPropertyName("modelo_da_pergunta")] public string ModeloDaPergunta { get; set; } = "";

    /// <summary>O modelo que a pergunta ao vivo usa de verdade.</summary>
    [JsonIgnore]
    public string ModeloParaPergunta =>
        ModeloDaPergunta is { Length: > 0 } dele ? dele : ModeloDeAta;

    /// <summary>
    /// Os domínios de e-mail da nossa organização.
    /// </summary>
    /// <remarks>
    /// Só os nossos: quem não é da casa é cliente, e essa regra não precisa de
    /// manutenção quando aparece um cliente novo. É o que permite a ata separar
    /// as pendências por lado sem o modelo deduzir organização pelo assunto da
    /// conversa — dedução que já pôs alguém da equipe como sendo do cliente.
    /// </remarks>
    /// <summary>
    /// O nome do dono da máquina, que substitui o "You" no fim da transcrição.
    /// </summary>
    /// <remarks>
    /// Vazio é o comportamento de sempre. Os sinais ao vivo e o aprendizado de
    /// vozes continuam lendo o "You" — a troca acontece só no
    /// <c>transcricao.json</c>, como quando a pessoa renomeia na revisão.
    /// </remarks>
    [JsonPropertyName("nome_do_dono")] public string NomeDoDono { get; set; } = "";

    [JsonPropertyName("dominios_da_casa")] public List<string> DominiosDaCasa { get; set; } = [];

    /// <summary>
    /// Como a ata chama a casa quando um pendente nosso não tem nome.
    /// </summary>
    /// <remarks>
    /// O app só sabia os domínios da casa. Vazio, vale o primeiro deles — ver
    /// <see cref="NomeDaCasa"/>.
    /// </remarks>
    [JsonPropertyName("nome_da_empresa")] public string NomeDaEmpresa { get; set; } = "";

    /// <summary>
    /// <see cref="NomeDaEmpresa"/>, ou o primeiro domínio da casa até o primeiro
    /// ponto, com a inicial maiúscula (<c>casa.com.br</c> → <c>Casa</c>), ou vazio.
    /// </summary>
    public string NomeDaCasa()
    {
        if (NomeDaEmpresa.Trim() is { Length: > 0 } nome) return nome;
        string dominio = DominiosDaCasa.FirstOrDefault(d => d.Trim().Length > 0)?.Trim().TrimStart('@') ?? "";
        string raiz = dominio.Split('.')[0];
        return raiz.Length == 0 ? "" : char.ToUpperInvariant(raiz[0]) + raiz[1..];
    }

    /// <summary>O tipo de ata sugerido quando o projeto não tem preferência.</summary>
    [JsonPropertyName("tipo_de_ata_padrao")] public string TipoDeAtaPadrao { get; set; }
        = "cliente-update";

    /// <summary>"por-tema" (padrão) ou "classico" — ver Nucleo/Atas/FormatoDaAta.cs.</summary>
    [JsonPropertyName("formato_da_ata")] public string FormatoDaAta { get; set; }
        = Atas.FormatosDaAta.Padrao;

    [JsonIgnore] public Atas.FormatoDaAta Formato => Atas.FormatosDaAta.Ler(FormatoDaAta);

    /// <summary>Transcrever mesmo quando a placa não estiver disponível.</summary>
    /// <remarks>
    /// <para>
    /// Desligado por padrão, e não é excesso de zelo: em 18/08/2026 a
    /// transcrição de um usuário caiu para CPU numa máquina <b>com</b> RTX 4050,
    /// e o <c>large-v3</c> em CPU consumiu RAM por horas até **derrubar o
    /// Windows**. Um app que grava reunião não pode ter esse modo de falha
    /// ligado por acidente.
    /// </para>
    /// <para>
    /// Quem de fato não tem placa liga isto e aceita o custo — a tela diz qual
    /// é. O que a chave impede é o caso em que a placa existe e o motor não a
    /// enxerga: aí rodar em CPU não é escolha, é defeito disfarçado de
    /// lentidão.
    /// </para>
    /// </remarks>
    [JsonPropertyName("permitir_cpu")] public bool PermitirCpu { get; set; }

    /// <summary>Conferir, de vez em quando, se saiu versão nova.</summary>
    /// <remarks>
    /// <para>
    /// Ligado por padrão, e desligável. É a <b>única</b> conexão que o app abre
    /// por conta própria — a promessa de que a reunião não sai da máquina
    /// continua inteira, porque o que vai nessa conexão é um GET sem parâmetro
    /// nenhum: nada de identificador, nada de versão instalada, nada de
    /// telemetria. Quem hospeda vê um download de um arquivo público, como
    /// qualquer visita a uma página.
    /// </para>
    /// <para>
    /// Existe porque o app passou a ser instalado na máquina de outras pessoas
    /// (Fase 4), e sem isto elas só ficam sabendo de uma correção se alguém
    /// contar. Ver <see cref="Atualizacao"/>.
    /// </para>
    /// </remarks>
    [JsonPropertyName("avisar_de_atualizacao")]
    public bool AvisarDeAtualizacao { get; set; } = true;

    /// <summary>Claro, escuro, ou o que o Windows estiver usando.</summary>
    /// <remarks>
    /// <para>
    /// O tema escuro estava pronto no design system desde o começo — sessenta
    /// linhas de tokens semânticos redefinidos — e não havia como chegar nele:
    /// o <c>data-tema</c> do <c>index.html</c> era fixo em <c>claro</c>. Esta
    /// chave é o caminho que faltava.
    /// </para>
    /// <para>
    /// O padrão é <c>claro</c>, e não <c>auto</c>, de propósito: quem já usa o
    /// app instalado não deve ver a interface trocar de cor porque atualizou.
    /// Quem quer o escuro pede.
    /// </para>
    /// <para>
    /// Os três valores são fechados. O valor sai daqui para dentro de um
    /// atributo do HTML — ver <c>Conteudo.Buscar</c> —, então qualquer coisa
    /// que não seja um dos três vira <c>claro</c> em vez de ser escrita na
    /// página. Um <c>app.json</c> editado à mão não injeta marcação.
    /// </para>
    /// </remarks>
    [JsonPropertyName("tema")] public string Tema { get; set; } = TemaPadrao;

    public const string TemaPadrao = "claro";

    /// <summary>
    /// Um tema qualquer reduzido a um dos três aceitos.
    /// </summary>
    /// <remarks>
    /// A única definição do que é um tema válido, porque o valor atravessa a
    /// ponte, o <c>app.json</c> e um atributo do HTML — e três lugares com a
    /// mesma regra escrita à mão é como uma delas fica para trás.
    /// </remarks>
    public static string TemaAceito(string? tema) =>
        tema is "escuro" or "auto" ? tema : TemaPadrao;

    public static string CaminhoPadrao => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        ".meeting-transcription", "app.json");

    public static ConfiguracoesDoApp Carregar(string? caminho = null)
    {
        caminho ??= CaminhoPadrao;
        try
        {
            if (File.Exists(caminho))
                return JsonSerializer.Deserialize(File.ReadAllText(caminho),
                           ConfigDoAppJson.Default.ConfiguracoesDoApp) ?? new ConfiguracoesDoApp();
        }
        catch (Exception)
        {
            // Configuração ilegível não pode impedir o app de abrir: cai nos
            // padrões, como o gravador faz com o settings.json dele.
        }
        return new ConfiguracoesDoApp();
    }

    public void Salvar(string? caminho = null)
    {
        caminho ??= CaminhoPadrao;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(caminho))!);

        string tmp = caminho + ".tmp";
        File.WriteAllText(tmp,
            JsonSerializer.Serialize(this, ConfigDoAppJson.Default.ConfiguracoesDoApp));
        File.Move(tmp, caminho, overwrite: true);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(ConfiguracoesDoApp))]
internal sealed partial class ConfigDoAppJson : JsonSerializerContext;
