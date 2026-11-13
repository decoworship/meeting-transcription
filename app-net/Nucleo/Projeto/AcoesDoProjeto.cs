using System.Globalization;
using System.Text.Json.Serialization;
using MeetingApp.Nucleo.Atas;

namespace MeetingApp.Nucleo.Projeto;

/// <summary>Uma ação da pessoa na página do projeto, como a ponte a recebe.</summary>
/// <remarks>
/// <see cref="Acao"/> é <c>concluir</c>, <c>cancelar</c>, <c>reabrir</c>,
/// <c>prazo</c>, <c>responsavel</c>, <c>nota</c> ou <c>adicionar</c>.
/// </remarks>
public sealed class MudancaDoProjeto
{
    [JsonPropertyName("acao")] public string? Acao { get; set; }

    /// <summary>O <see cref="ItemDoProjeto.Ref"/> do item.</summary>
    [JsonPropertyName("ref")] public string? Ref { get; set; }
    [JsonPropertyName("tipo")] public string? Tipo { get; set; }
    [JsonPropertyName("tema")] public string? Tema { get; set; }
    [JsonPropertyName("texto")] public string? Texto { get; set; }
    [JsonPropertyName("lado")] public string? Lado { get; set; }
    [JsonPropertyName("responsavel")] public string? Responsavel { get; set; }
    [JsonPropertyName("prazo")] public string? Prazo { get; set; }
    [JsonPropertyName("prazo_em")] public string? PrazoEm { get; set; }
}

/// <summary>
/// O que a pessoa faz com as pendências <b>fora de reunião</b>: concluir numa
/// terça qualquer, mudar o prazo, anotar, acrescentar o que não saiu de ata.
/// </summary>
/// <remarks>
/// Cada ação vira um acontecimento no arquivo do projeto, e o registro é
/// derivado de novo — nada muda nas atas. Todo erro é
/// <see cref="InvalidOperationException"/> com a frase que a tela mostra.
/// </remarks>
public static class AcoesDoProjeto
{
    public static void Aplicar(ArquivoDoProjeto arquivo, RegistroDoProjeto registro, MudancaDoProjeto m,
                               DateTimeOffset agora)
    {
        string acao = m.Acao ?? "";
        if (acao == "adicionar")
        {
            Adicionar(arquivo, m, agora);
            return;
        }

        var item = registro.Achar(m.Ref ?? "")
                   ?? throw new InvalidOperationException("este item não existe mais no projeto");
        var acontecimento = new AcontecimentoDoProjeto
        {
            Em = agora.ToString("o", CultureInfo.InvariantCulture), Reuniao = item.Reuniao, Item = item.Item,
        };

        switch (acao)
        {
            case "concluir" or "cancelar":
                if (item.Tipo != ItemDoProjeto.Pendencia)
                    throw new InvalidOperationException("uma decisão não se conclui nem se cancela: ela é revista por outra");
                if (item.Estado != "aberta")
                    throw new InvalidOperationException("esta pendência já está fechada");
                acontecimento.Tipo = acao == "concluir" ? "concluida" : "cancelada";
                break;
            case "reabrir":
                if (item.Estado is not ("concluida" or "cancelada"))
                    throw new InvalidOperationException("só uma pendência concluída ou cancelada se reabre");
                acontecimento.Tipo = "reaberta";
                break;
            case "prazo":
                if (m.Prazo is null && m.PrazoEm is null)
                    throw new InvalidOperationException("diga o prazo");
                if (m.PrazoEm is { Length: > 0 } data
                    && !DateOnly.TryParseExact(data.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    throw new InvalidOperationException("a data do prazo é AAAA-MM-DD");
                acontecimento.Tipo = "prazo";
                acontecimento.Prazo = m.Prazo?.Trim();
                acontecimento.PrazoEm = m.PrazoEm?.Trim();
                break;
            case "responsavel":
                if (m.Lado is { } lado && lado.Trim() is not ("nosso" or "cliente" or ""))
                    throw new InvalidOperationException("o lado é nosso ou do cliente");
                acontecimento.Tipo = "responsavel";
                acontecimento.Responsavel = m.Responsavel?.Trim();
                acontecimento.Lado = m.Lado?.Trim();
                break;
            case "nota":
                // A nota interna: fica só no arquivo do projeto, e nunca sai do app.
                if ((m.Texto ?? "").Trim().Length == 0)
                    throw new InvalidOperationException("a nota precisa de texto");
                acontecimento.Tipo = "nota";
                acontecimento.Texto = m.Texto!.Trim();
                break;
            default:
                throw new InvalidOperationException($"ação desconhecida: {acao}");
        }
        arquivo.Acontecimentos.Add(acontecimento);
    }

    private static void Adicionar(ArquivoDoProjeto arquivo, MudancaDoProjeto m, DateTimeOffset agora)
    {
        string tipo = m.Tipo ?? "";
        if (tipo is not (ItemDaConferencia.Pendente or ItemDaConferencia.Resolvido))
            throw new InvalidOperationException("o item só pode ser pendente ou resolvido");
        if ((m.Texto ?? "").Trim().Length == 0)
            throw new InvalidOperationException("o item precisa de texto");
        string lado = (m.Lado ?? "").Trim();
        if (tipo == ItemDaConferencia.Pendente && lado is not ("nosso" or "cliente"))
            throw new InvalidOperationException("diga de que lado é a pendência");

        int maior = arquivo.Itens.Select(i => i.Id.StartsWith('m') && int.TryParse(i.Id.AsSpan(1), out int n) ? n : 0)
            .DefaultIfEmpty(0).Max();
        arquivo.Itens.Add(new ItemManual
        {
            Id = "m" + (maior + 1), Tipo = tipo, Tema = (m.Tema ?? "").Trim(), Texto = m.Texto!.Trim(), Lado = lado,
            Responsavel = (m.Responsavel ?? "").Trim(), Prazo = (m.Prazo ?? "").Trim(),
            PrazoEm = m.PrazoEm?.Trim() is { Length: > 0 } d ? d : null,
            CriadoEm = agora.ToString("o", CultureInfo.InvariantCulture),
        });
    }

    /// <summary>Lê o projeto, aplica, salva o arquivo e devolve o registro relido.</summary>
    public static RegistroDoProjeto AplicarNoDisco(string raiz, string cliente, string projeto,
                                                   MudancaDoProjeto m, DateTimeOffset agora)
    {
        var arquivo = ArquivoDoProjeto.Ler(raiz, cliente, projeto);
        Aplicar(arquivo, LeitorDoProjeto.Ler(raiz, cliente, projeto), m, agora);
        arquivo.Salvar(raiz);
        return LeitorDoProjeto.Ler(raiz, cliente, projeto);
    }
}
