using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using MeetingApp.App;
using MeetingApp.App.Bandeja;
using MeetingApp.App.Nativo;
using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Claude;
using MeetingRecorder.Capture;
using MeetingRecorder.Core;

namespace MeetingApp.Mac;

/// <summary>
/// O núcleo do PulseMeet no Mac: o papel da <c>Aplicacao</c> do Windows, com a
/// janela e o áudio do outro lado de um pipe.
/// </summary>
/// <remarks>
/// <b>Fim da entrada é sair, e sair fecha a gravação.</b> Se a casca travar ou
/// for morta no meio da reunião, o pipe fecha, e o que já foi gravado ganha o
/// <c>meta.json</c> e o cabeçalho certo do WAV antes de o processo terminar.
/// </remarks>
internal static class Programa
{
    public static Hospedeiro Casca { get; private set; } = null!;
    public static Laco Laco { get; } = new();

    private static Gravador _gravador = null!;
    private static Ponte _ponte = null!;
    private static bool _visivel = true;

    private static int Main(string[] args)
    {
        string? Opcao(string nome)
        {
            int i = Array.IndexOf(args, nome);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        if (args.Contains("--mcp")) return ServirAoClaude(Opcao("--gravacoes"));

        // O stdout é o canal. Um Console.WriteLine perdido no meio dele
        // corromperia o quadro, então ele vai para o stderr.
        Casca = new Hospedeiro(Console.OpenStandardInput(), Console.OpenStandardOutput());
        Console.SetOut(Console.Error);

        Conteudo.PastaDeDesenvolvimento = Opcao("--web");
        string? forcada = Opcao("--gravacoes");

        _gravador = new Gravador(Laco.Executar) { PastaForcada = forcada };
        _gravador.Estado.NotificacoesLigadas = _gravador.Cfg.Notifications;
        string pasta = PastaDasGravacoes.Resolver(_gravador.Cfg, forcada);
        if (!PastaDasGravacoes.Garantir(pasta))
            Registro.Escrever("mac", $"pasta das gravações inacessível: {pasta}");
        Directory.CreateDirectory(Vozes.PastaPadrao);

        _gravador.AoMudar += EmpurrarEstado;
        _gravador.AoAvisar += (texto, _, sempre) => Notificar(texto, sempre);
        _gravador.AoPedirCaptura += () => Casca.EnviarComando("print");
        _ponte = new Ponte(pasta, Casca.EnviarPagina, _gravador, texto => Notificar(texto, sempre: false));
        _ponte.AcompanharOGravador(_gravador);
        _ponte.ComecarOLembreteDoBriefing();
        _gravador.AplicarSincronia(Diagnostico.VersaoDoApp());

        Casca.EnviarComando("pronto", new JsonObject
        {
            ["versao"] = Diagnostico.VersaoDoApp(),
            ["gravacoes"] = pasta,
            ["vozes"] = Vozes.PastaPadrao,
        });
        Registro.Escrever("mac", $"núcleo {Diagnostico.VersaoDoApp()} de pé, gravações em {pasta}");

        using var segundo = new Timer(_ => Laco.Executar(_gravador.Atualizar), null, 1000, 1000);
        using var niveis = new Timer(_ => Laco.Executar(() =>
        {
            if (_visivel && _gravador.Estado.Gravando) Casca.EnviarPagina(Ponte.EventoDoGravador(_gravador));
        }), null, 200, 200);

        var leitor = new Thread(() =>
        {
            try { Casca.Ler(AoReceber); }
            catch (Exception e) { Registro.Escrever("mac", $"o canal com a casca caiu: {e.Message}"); }
            Laco.Executar(Laco.Encerrar);
        }) { IsBackground = true, Name = "casca" };
        leitor.Start();

        Laco.Rodar();

        _gravador.AoMudar -= EmpurrarEstado;
        _gravador.Dispose();
        return 0;
    }

    private static void AoReceber(byte tipo, byte[] q)
    {
        switch (tipo)
        {
            case Hospedeiro.Audio when q.Length > 1:
                // Direto na faixa, sem passar pelo laço: ela tem thread própria.
                _gravador.Faixa(q[0] == 0 ? "mic" : "system")
                    ?.Receber(MemoryMarshal.Cast<byte, float>(q.AsSpan(1, (q.Length - 1) / 4 * 4)).ToArray());
                break;

            case Hospedeiro.Pagina:
                string pedido = Encoding.UTF8.GetString(q);
                Laco.Executar(() => _ = _ponte.AtenderAsync(pedido));
                break;

            case Hospedeiro.Comando:
                if (JsonNode.Parse(q) is not JsonObject c) return;
                // A resposta do diálogo de pasta não pode entrar na fila de quem
                // está esperando por ela.
                if (Texto(c, "cmd") == "pasta-escolhida") SeletorDePasta.Responder(Texto(c, "caminho"));
                else if (Texto(c, "cmd") == "recurso") Servir(c);
                else Laco.Executar(() => Comando(c));
                break;
        }
    }

    private static string? Texto(JsonObject c, string campo) =>
        c[campo] is JsonValue v && v.TryGetValue(out string? s) ? s : null;

    private static bool Sim(JsonNode? n) => n is JsonValue v && v.TryGetValue(out bool b) && b;

    private static void Servir(JsonObject c)
    {
        uint id = c["id"]!.GetValue<uint>();
        if (Conteudo.Buscar(Texto(c, "caminho") ?? "") is { } r) Casca.EnviarRecurso(id, 200, r.Tipo, r.Bytes);
        else Casca.EnviarRecurso(id, 404, "text/plain", []);
    }

    private static void Comando(JsonObject c)
    {
        switch (Texto(c, "cmd"))
        {
            case "clicar": _gravador.AoClicar(); break;
            case "parar": _gravador.Parar(); break;
            case "visivel":
                _visivel = Sim(c["valor"]);
                if (_visivel) EmpurrarEstado();
                break;
            case "ativada": _ponte.JanelaAtivada(); break;

            case "dispositivos":
                _gravador.Dispositivos.Atual = new CatalogoInstantaneo(
                    [.. (c["entradas"] as JsonArray ?? []).OfType<JsonObject>().Select(d =>
                        new Dispositivo(Texto(d, "id") ?? "", Texto(d, "nome") ?? "?", Sim(d["padrao"])))],
                    []);
                break;

            case "captura-falhou":
                string faixa = Texto(c, "faixa") ?? "";
                string motivo = Texto(c, "motivo") ?? "motivo desconhecido";
                Registro.Escrever("mac", $"captura de {faixa} falhou: {motivo}");
                if (_gravador.Faixa(faixa) is { } f)
                {
                    f.Desconectar(motivo);
                    Notificar($"Sem {(faixa == "mic" ? "microfone" : "áudio do sistema")}: {motivo}", sempre: true);
                    _gravador.Atualizar();
                }
                break;

            case "print-pronto": GuardarPrint(Texto(c, "arquivo"), Texto(c, "erro")); break;
        }
    }

    /// <summary>O print que a casca tirou vai para as notas, como no Windows.</summary>
    private static void GuardarPrint(string? arquivo, string? erro)
    {
        try
        {
            if (erro is not null || arquivo is null) throw new InvalidOperationException(erro ?? "sem imagem");
            if (!_gravador.Estado.Gravando || _gravador.PastaAtual is not { Length: > 0 } pasta) return;

            double s = _gravador.DuracaoAtual;
            string caminho = Capturas.Guardar(pasta, File.ReadAllBytes(arquivo), Capturas.NomeNoMomento("tela", s));
            string linha = Capturas.LinhaDaNota(caminho, s);
            Capturas.AnexarANotas(pasta, linha);
            Casca.EnviarPagina(Ponte.EventoDaCaptura(
                new CapturaJson { Gravacao = pasta, Caminho = caminho, Linha = linha }, null));
        }
        catch (Exception e)
        {
            Registro.Escrever("captura", $"o print falhou: {e.Message}");
            Casca.EnviarPagina(Ponte.EventoDaCaptura(null, $"O print não foi salvo: {e.Message}"));
        }
        finally
        {
            try { if (arquivo is not null) File.Delete(arquivo); } catch (IOException) { }
        }
    }

    private static void EmpurrarEstado()
    {
        var e = _gravador.Estado;
        Casca.EnviarComando("estado", new JsonObject
        {
            ["gravando"] = e.Gravando,
            ["mudo"] = e.Mudo,
            ["cor"] = e.Cor.ToString().ToLowerInvariant(),
            ["status"] = e.TextoDeStatus(_gravador.DuracaoAtual, null),
            ["titulo"] = (_gravador.Evento ?? _gravador.Fixado)?.Titulo,
            ["pasta"] = _gravador.PastaAtual ?? _gravador.PastaDeSaida,
        });
        if (_visivel) Casca.EnviarPagina(Ponte.EventoDoGravador(_gravador));
    }

    private static void Notificar(string texto, bool sempre)
    {
        if (!sempre && !_gravador.Estado.NotificacoesLigadas) return;
        Casca.EnviarComando("notificar", new JsonObject { ["texto"] = texto });
    }

    /// <summary>O acervo para o Claude Desktop. O mesmo do Windows (UI-13).</summary>
    private static int ServirAoClaude(string? pastaDoArgumento)
    {
        try
        {
            string pasta = PastaDasGravacoes.Resolver(Configuracoes.Carregar(), pastaDoArgumento);
            var servidor = new ServidorMcp(new Acervo(pasta), Diagnostico.VersaoDoApp());
            var utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            using var entrada = new StreamReader(Console.OpenStandardInput(), utf8);
            using var saida = new StreamWriter(Console.OpenStandardOutput(), utf8);
            servidor.RodarAsync(entrada, saida).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"[mcp] {e}");
            return 1;
        }
    }
}
