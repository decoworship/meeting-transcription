namespace MeetingApp.Nucleo;

/// <summary>
/// O ASR que já rodou nesta gravação, recuperado do disco.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por que existe.</b> O ASR é a etapa cara do pipeline e a diarização é a
/// que derruba a máquina do segundo usuário (<c>docs/FASE6.md</c> §3.0). Até a
/// 0.3.0, uma queda na diarização jogava fora o texto que já estava pronto — e
/// a tentativa seguinte pagava o modelo inteiro de novo só para chegar ao mesmo
/// ponto e morrer ali. Duas vezes a mesma conta pelo mesmo resultado.
/// </para>
/// <para>
/// <b>O parcial é o texto cru do ASR</b>, e não o texto já tratado: filtro de
/// silêncio e correção fonética custam segundos de CPU e são refeitos na
/// retomada. Guardar o cru é o que impede o caso que estraga em silêncio —
/// retomar um arquivo já corrigido e corrigi-lo de novo.
/// </para>
/// <para>
/// A única exceção é o dono. <see cref="Montagem.AtribuirDono"/> não depende da
/// diarização, sai das duas faixas e é o que faz o parcial já valer alguma
/// coisa na tela: quem abrir vê o que é seu. Ele roda outra vez na retomada,
/// depois dos falantes, para manter a precedência de sempre.
/// </para>
/// </remarks>
/// <param name="Segmentos">Os segmentos como o ASR os produziu.</param>
public sealed record Retomada(List<SegmentoFinal> Segmentos, string? Idioma, double? Duracao)
{
    /// <summary>A única etapa que hoje se retoma.</summary>
    public const string Diarizacao = "diarizacao";

    /// <summary>
    /// O parcial desta gravação, quando ele serve para o que se vai pedir agora.
    /// </summary>
    /// <remarks>
    /// Devolve <c>null</c> — e o ASR roda de novo — em todo caso duvidoso. Um
    /// parcial recusado custa alguns minutos de GPU; um parcial aceito por
    /// engano devolve o texto de outro modelo sem dizer nada, e o usuário não
    /// tem como perceber.
    /// </remarks>
    public static Retomada? Ler(string pastaDaGravacao, string modelo,
                                string? idioma, string? vocabulario,
                                string? motor = null)
    {
        try
        {
            string caminho = Path.Combine(pastaDaGravacao, "transcricao.json");
            if (!File.Exists(caminho)) return null;

            // Mais novo que as faixas. Regravar por cima da mesma pasta é o que
            // torna o parcial mentira, e a data é o jeito barato de perceber.
            var quando = File.GetLastWriteTimeUtc(caminho);
            foreach (string f in new[] { "mic.wav", "system.wav" })
            {
                string faixa = Path.Combine(pastaDaGravacao, f);
                if (File.Exists(faixa) && File.GetLastWriteTimeUtc(faixa) > quando) return null;
            }

            if (ResultadoDaTranscricao.DeJson(File.ReadAllText(caminho)) is not { } lido)
                return null;
            if (lido.Pending is not { } falta) return null;               // já está pronto
            if (!falta.Steps.Contains(Diarizacao)) return null;
            if (lido.Segments.Count == 0) return null;

            // **O motor primeiro.** Os três de baixo decidem a saída do ASR
            // clássico e o MOSS não usa nenhum deles — um parcial dele bateria
            // nos três e seria reaproveitado numa rodada clássica, que pularia o
            // ASR e devolveria o texto do outro motor em silêncio. Ver
            // Pendencia.Engine.
            if (!Igual(MotorOuClassico(falta.Engine), MotorOuClassico(motor))) return null;

            // Os três que decidem a saída do ASR. Ver Pendencia.
            if (!Igual(falta.Model, modelo)) return null;
            if (!Igual(falta.Language, idioma)) return null;
            if (!Igual(falta.Vocabulary, vocabulario)) return null;

            return new Retomada(lido.Segments, lido.Language, lido.Duration);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
                                       or System.Text.Json.JsonException)
        {
            // Parcial ilegível é parcial que não existe: transcreve do começo.
            return null;
        }
    }

    /// <summary>
    /// Grava o texto do ASR antes de a diarização começar.
    /// </summary>
    /// <remarks>
    /// <b>Nunca levanta exceção.</b> Este arquivo é uma rede, e uma rede que
    /// derruba a transcrição bem-sucedida que ela deveria proteger é pior que
    /// rede nenhuma. Mesma regra do <see cref="Registro"/>.
    /// </remarks>
    public static void Escrever(string pastaDaGravacao, ResultadoDaTranscricao parcial,
                                string modelo, string? idioma, string? vocabulario,
                                string? motor = null)
    {
        try
        {
            parcial.Pending = new Pendencia
            {
                Steps = [Diarizacao],
                Model = modelo,
                Language = idioma,
                Vocabulary = vocabulario,
                Engine = MotorOuClassico(motor),
            };
            File.WriteAllText(
                Path.Combine(pastaDaGravacao, "transcricao.json"), parcial.ParaJson());
            Registro.Escrever("pipeline",
                $"texto do ASR salvo ({parcial.Segments.Count} segmentos) — falta diarizar");
        }
        catch (Exception)
        {
            Registro.Escrever("pipeline", "não deu para salvar o texto do ASR antes de diarizar");
        }
        finally
        {
            // O objeto segue para o resto do pipeline, que vai completá-lo e
            // regravá-lo. Deixar a pendência colada nele faria o arquivo final
            // sair marcado como parcial.
            parcial.Pending = null;
        }
    }

    /// <summary>
    /// Se esta gravação tem um parcial esperando a diarização.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Serve à lista de gravações, que precisa dizer por que a transcrição não
    /// tem falantes — e não pode pagar a leitura dos parâmetros do ASR por
    /// cartão. Só a pergunta, sem a validação que <see cref="Ler"/> faz.
    /// </para>
    /// <para>
    /// <b>Sem desserializar o arquivo.</b> A lista é pedida a cada troca de
    /// tela, e desserializar todas as transcrições eram 20 MB de JSON no acervo
    /// do dono (11/12/2026, 249 reuniões) — boa parte dos 3 a 5 s que cada tela
    /// levava. A varredura procura <c>pending.steps</c> na raiz, e a resposta
    /// fica guardada pela data e pelo tamanho do arquivo. Quando ela acha uma
    /// etapa, o caminho de sempre confirma: o sim continua sendo o da
    /// desserialização, e os parciais são raros.
    /// </para>
    /// </remarks>
    public static bool EstaPendente(string pastaDaGravacao)
    {
        try
        {
            var arquivo = new FileInfo(Path.Combine(pastaDaGravacao, "transcricao.json"));
            if (!arquivo.Exists) return false;
            var marca = (arquivo.LastWriteTimeUtc, arquivo.Length);
            if (_jaVistas.TryGetValue(arquivo.FullName, out var visto) && visto.Marca == marca)
                return visto.Pendente;

            byte[] bytes = File.ReadAllBytes(arquivo.FullName);
            ReadOnlySpan<byte> json = bytes;
            if (json.StartsWith(Bom)) json = json[Bom.Length..];
            bool pendente = TemEtapaNaRaiz(json)
                            && System.Text.Json.JsonSerializer.Deserialize(
                                   json, TranscricaoJson.Default.ResultadoDaTranscricao)
                               is { Pending.Steps.Count: > 0 };
            _jaVistas[arquivo.FullName] = (marca, pendente);
            return pendente;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException
                                       or System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private static ReadOnlySpan<byte> Bom => [0xEF, 0xBB, 0xBF];

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<
        string, ((DateTime, long) Marca, bool Pendente)> _jaVistas = new();

    /// <summary>Se a raiz tem <c>pending.steps</c> com ao menos um item.</summary>
    private static bool TemEtapaNaRaiz(ReadOnlySpan<byte> json)
    {
        var leitor = new System.Text.Json.Utf8JsonReader(json);
        if (!leitor.Read() || leitor.TokenType != System.Text.Json.JsonTokenType.StartObject) return false;
        while (leitor.Read() && leitor.TokenType == System.Text.Json.JsonTokenType.PropertyName)
        {
            bool ehPending = leitor.ValueTextEquals("pending"u8);
            leitor.Read();
            if (!ehPending) { leitor.Skip(); continue; }
            if (leitor.TokenType != System.Text.Json.JsonTokenType.StartObject) return false;
            while (leitor.Read() && leitor.TokenType == System.Text.Json.JsonTokenType.PropertyName)
            {
                bool ehSteps = leitor.ValueTextEquals("steps"u8);
                leitor.Read();
                if (!ehSteps) { leitor.Skip(); continue; }
                return leitor.TokenType == System.Text.Json.JsonTokenType.StartArray
                       && leitor.Read() && leitor.TokenType != System.Text.Json.JsonTokenType.EndArray;
            }
            return false;
        }
        return false;
    }

    /// <summary>O motor de um parcial; ausente e vazio são o clássico.</summary>
    /// <remarks>
    /// Escrito de um lado e lido do outro pela mesma função, de propósito: se o
    /// <c>Escrever</c> omitisse a marca e o <c>Ler</c> a exigisse, todo parcial
    /// seria recusado e a retomada deixaria de existir sem que nada falhasse.
    /// </remarks>
    private static string MotorOuClassico(string? motor) =>
        string.IsNullOrWhiteSpace(motor) ? Vozes.MotorClassico : motor.Trim();

    /// <summary>Nulo e vazio são a mesma coisa aqui: "não foi pedido".</summary>
    private static bool Igual(string? a, string? b) =>
        string.Equals(
            string.IsNullOrWhiteSpace(a) ? null : a.Trim(),
            string.IsNullOrWhiteSpace(b) ? null : b.Trim(),
            StringComparison.Ordinal);
}
