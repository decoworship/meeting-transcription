using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text;
using System.Text.Json.Nodes;
using MeetingApp.Nucleo;

namespace MeetingApp.Mac;

/// <summary>
/// O canal com a casca em Swift: quadros binários por stdin/stdout.
/// </summary>
/// <remarks>
/// <para>
/// Um quadro é <c>[tipo: 1 byte][tamanho: uint32 LE][conteúdo]</c>. Os tipos:
/// </para>
/// <list type="bullet">
/// <item><c>P</c>, nos dois sentidos — JSON da <c>ponte.js</c>, sem tocar;</item>
/// <item><c>C</c>, nos dois sentidos — um comando JSON, com <c>cmd</c>;</item>
/// <item><c>A</c>, da casca — áudio: 1 byte de faixa (0 = mic, 1 = system) e
/// float32 LE mono a 48 kHz;</item>
/// <item><c>R</c>, para a casca — um recurso da página:
/// <c>[id u32][status u16][tamanho do tipo u16][tipo][bytes]</c>.</item>
/// </list>
/// <para>
/// Binário, e não uma linha de JSON como os motores, por causa do áudio: em
/// base64 seriam dois fluxos contínuos de texto a decodificar durante a reunião
/// inteira. O espelho disto é <c>mac/Sources/PulseMeet/Nucleo.swift</c>.
/// </para>
/// </remarks>
internal sealed class Hospedeiro(Stream entrada, Stream saida)
{
    public const byte Pagina = (byte)'P', Comando = (byte)'C', Audio = (byte)'A', Recurso = (byte)'R';

    /// <summary>Nenhum quadro legítimo chega perto: uma imagem colada tem poucos MB.</summary>
    private const int TamanhoMaximo = 256 * 1024 * 1024;

    private readonly object _trava = new();

    public void Enviar(byte tipo, ReadOnlySpan<byte> conteudo)
    {
        Span<byte> cabeca = stackalloc byte[5];
        cabeca[0] = tipo;
        BinaryPrimitives.WriteUInt32LittleEndian(cabeca[1..], (uint)conteudo.Length);
        lock (_trava)
        {
            try
            {
                saida.Write(cabeca);
                saida.Write(conteudo);
                saida.Flush();
            }
            catch (IOException)
            {
                // A casca morreu. Quem encerra é o fim da entrada, que fecha a
                // gravação antes de sair.
            }
        }
    }

    public void EnviarPagina(string json) => Enviar(Pagina, Encoding.UTF8.GetBytes(json));

    public void EnviarComando(string cmd, JsonObject? campos = null)
    {
        campos ??= new JsonObject();
        campos["cmd"] = cmd;
        Enviar(Comando, Encoding.UTF8.GetBytes(campos.ToJsonString()));
    }

    public void EnviarRecurso(uint id, ushort status, string tipo, byte[] bytes)
    {
        byte[] t = Encoding.UTF8.GetBytes(tipo);
        var q = new byte[8 + t.Length + bytes.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(q, id);
        BinaryPrimitives.WriteUInt16LittleEndian(q.AsSpan(4), status);
        BinaryPrimitives.WriteUInt16LittleEndian(q.AsSpan(6), (ushort)t.Length);
        t.CopyTo(q, 8);
        bytes.CopyTo(q, 8 + t.Length);
        Enviar(Recurso, q);
    }

    /// <summary>Lê até a casca fechar o canal. Bloqueia a thread que chama.</summary>
    public void Ler(Action<byte, byte[]> aoReceber)
    {
        var cabeca = new byte[5];
        while (entrada.ReadAtLeast(cabeca, 5, throwOnEndOfStream: false) == 5)
        {
            uint n = BinaryPrimitives.ReadUInt32LittleEndian(cabeca.AsSpan(1));
            if (n > TamanhoMaximo) throw new InvalidDataException($"quadro de {n} bytes");
            var conteudo = new byte[n];
            entrada.ReadExactly(conteudo);
            try
            {
                aoReceber(cabeca[0], conteudo);
            }
            catch (Exception e)
            {
                // Um pedido ruim não pode custar o canal: por ele passa o áudio.
                Registro.Escrever("mac", $"quadro {(char)cabeca[0]} falhou: {e.Message}");
            }
        }
    }
}

/// <summary>
/// A thread em que o estado do gravador vive — o papel do laço de mensagens.
/// </summary>
internal sealed class Laco
{
    private readonly BlockingCollection<Action> _acoes = [];
    private int _thread;

    public void Executar(Action a)
    {
        try { _acoes.Add(a); }
        catch (InvalidOperationException) { /* saindo */ }
    }

    public void Rodar()
    {
        _thread = Environment.CurrentManagedThreadId;
        foreach (var a in _acoes.GetConsumingEnumerable()) Uma(a);
    }

    public void Encerrar() => _acoes.CompleteAdding();

    /// <summary>
    /// Espera um resultado sem parar o laço, como um diálogo modal do Windows.
    /// </summary>
    public T Esperar<T>(Task<T> tarefa)
    {
        if (Environment.CurrentManagedThreadId == _thread)
            while (!tarefa.IsCompleted && !_acoes.IsCompleted)
                if (_acoes.TryTake(out var a, 50)) Uma(a);
        return tarefa.GetAwaiter().GetResult();
    }

    private static void Uma(Action a)
    {
        try { a(); }
        catch (Exception e) { Registro.Escrever("mac", $"ação falhou: {e}"); }
    }
}
