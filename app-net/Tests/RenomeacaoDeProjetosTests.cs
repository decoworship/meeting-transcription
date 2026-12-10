using MeetingApp.Nucleo;
using MeetingApp.Nucleo.Projeto;
using Xunit;

namespace MeetingApp.Tests;

/// <summary>
/// Renomear cliente ou projeto religa as reuniões (UI-10, pedido do dono em
/// 10/12/2026): o vínculo de cada reunião, o arquivo do projeto em
/// <c>_projetos/</c> e a proposta do Claude vão para o nome novo junto com o
/// cadastro.
/// </summary>
public sealed class RenomeacaoDeProjetosTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("renomeacao").FullName;
    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private Projetos Cadastro(params (string Cliente, string Projeto)[] pares)
    {
        var cadastro = new Projetos(Path.Combine(_raiz, "projects.json"));
        foreach (var (c, p) in pares) cadastro.Salvar(c, p, new PreferenciasDoProjeto { InitialPrompt = $"{c} {p}" });
        return cadastro;
    }

    private static (string?, string?, string?) Vinculo(string pasta)
    {
        var v = DadosDaReuniao.Ler(pasta);
        return (v.Cliente, v.Projeto, v.Tipo);
    }

    [Fact]
    public void RenomearProjetoReligaAsReunioesDeleESoDele()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"), ("Vivo", "Kenan"), ("Algar", "Sherlock"));
        string a = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Diária", cliente: "Vivo", projeto: "Sherlock");
        string b = AcervoTests.Gravar(_raiz, "2026-10-15_10-00-00", "Semanal", cliente: "Vivo", projeto: "Sherlock");
        new DadosDaReuniao { Cliente = "Vivo", Projeto = "Sherlock", Tipo = "Semanal" }.Salvar(b);
        string outroProjeto = AcervoTests.Gravar(_raiz, "2026-10-16_10-00-00", "Kenan", cliente: "Vivo", projeto: "Kenan");
        string outroCliente = AcervoTests.Gravar(_raiz, "2026-10-17_10-00-00", "Algar", cliente: "Algar", projeto: "Sherlock");

        int movidas = RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "Sherlock B2B");

        Assert.Equal(2, movidas);
        Assert.Equal(("Vivo", "Sherlock B2B", null), Vinculo(a));
        Assert.Equal(("Vivo", "Sherlock B2B", "Semanal"), Vinculo(b));      // o tipo vai junto
        Assert.Equal(("Vivo", "Kenan", null), Vinculo(outroProjeto));        // outro projeto do mesmo cliente
        Assert.Equal(("Algar", "Sherlock", null), Vinculo(outroCliente));    // mesmo nome, outro cliente
        Assert.Equal(["Kenan", "Sherlock B2B"], cadastro.ListarProjetos("Vivo"));
        Assert.Equal("Vivo Sherlock", cadastro.Preferencias("Vivo", "Sherlock B2B")!.InitialPrompt);
    }

    [Fact]
    public void ReuniaoQueSoTinhaOVinculoNaTranscricaoGanhaOReuniaoJsonESemMexerNaTranscricao()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        string pasta = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Antiga",
                                          segmentos: [AcervoTests.S(0, "Ana", "bom dia")]);
        string transcricao = Path.Combine(pasta, "transcricao.json");
        var antiga = ResultadoDaTranscricao.DeJson(File.ReadAllText(transcricao))!;
        antiga.Client = "Vivo";
        antiga.Project = "Sherlock";
        File.WriteAllText(transcricao, antiga.ParaJson());
        string bytesDaTranscricao = File.ReadAllText(transcricao);
        File.WriteAllText(Path.Combine(pasta, "ata.md"), "# Ata da Vivo › Sherlock");

        Assert.Equal(1, RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "Sherlock B2B"));

        Assert.Equal(("Vivo", "Sherlock B2B", null), Vinculo(pasta));
        Assert.Equal(bytesDaTranscricao, File.ReadAllText(transcricao));
        Assert.Equal("# Ata da Vivo › Sherlock", File.ReadAllText(Path.Combine(pasta, "ata.md")));
    }

    [Fact]
    public void RenomearProjetoLevaOArquivoDoProjetoEAProposta()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock");
        arquivo.Itens.Add(new() { Id = "m3", Tipo = "pendente", Texto = "Mandar a base", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        arquivo.Acontecimentos.Add(new() { Em = "2026-10-02T09:00:00-03:00", Reuniao = "", Item = "m3", Tipo = "nota", Texto = "pedida" });
        arquivo.Salvar(_raiz);
        new EstadoPropostoDoProjeto { Cliente = "Vivo", Projeto = "Sherlock", Itens = [new() { Texto = "Proposto" }] }.Salvar(_raiz);

        RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "Sherlock B2B");

        var levado = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock B2B");
        Assert.Equal(("Vivo", "Sherlock B2B"), (levado.Cliente, levado.Projeto));
        Assert.Equal(["m3"], levado.Itens.Select(i => i.Id));                 // o id não muda: só o nome mudou
        Assert.Equal("m3", levado.Acontecimentos.Single().Item);
        Assert.False(File.Exists(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Sherlock")));

        var proposta = EstadoPropostoDoProjeto.Ler(_raiz, "Vivo", "Sherlock B2B");
        Assert.Equal(("Vivo", "Sherlock B2B", "Proposto"), (proposta!.Cliente, proposta.Projeto, proposta.Itens.Single().Texto));
        Assert.Null(EstadoPropostoDoProjeto.Ler(_raiz, "Vivo", "Sherlock"));
    }

    [Fact]
    public void ArquivoDoProjetoQueNaoSeConsegueLerVaiComoEsta()
    {
        // Ler e regravar trocaria o que não se sabe ler por um arquivo vazio.
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        string velho = ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Sherlock");
        Directory.CreateDirectory(Path.GetDirectoryName(velho)!);
        File.WriteAllText(velho, "{ \"versao\": 9, \"itens\": [ quebrado");

        RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "B2B");

        Assert.False(File.Exists(velho));
        Assert.Equal("{ \"versao\": 9, \"itens\": [ quebrado",
                     File.ReadAllText(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "B2B")));
    }

    [Fact]
    public void ArquivoQueSobrouDeUmProjetoApagadoComONomeNovoSomaEmVezDeSerSobrescrito()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        var orfao = ArquivoDoProjeto.Ler(_raiz, "Vivo", "B2B");
        orfao.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Do B2B apagado", Lado = "nosso", CriadoEm = "2026-09-01T09:00:00-03:00" });
        orfao.Salvar(_raiz);
        var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock");
        arquivo.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Do Sherlock", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        arquivo.Salvar(_raiz);

        RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "B2B");

        var junto = ArquivoDoProjeto.Ler(_raiz, "Vivo", "B2B");
        Assert.Equal(["Do B2B apagado", "Do Sherlock"], junto.Itens.Select(i => i.Texto));
        Assert.Equal(["m1", "m2"], junto.Itens.Select(i => i.Id));
        Assert.False(File.Exists(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Sherlock")));
    }

    [Fact]
    public void RenomearClienteReligaTodasAsReunioesDeleELevaOsArquivosDeCadaProjeto()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"), ("Vivo", "Kenan"), ("Algar", "Agentes"));
        string a = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Sherlock", cliente: "Vivo", projeto: "Sherlock");
        string b = AcervoTests.Gravar(_raiz, "2026-10-15_10-00-00", "Kenan", cliente: "Vivo", projeto: "Kenan");
        new DadosDaReuniao { Cliente = "Vivo", Projeto = "Kenan", Tipo = "Comitê" }.Salvar(b);
        // Um projeto que só existe nas reuniões (saiu do cadastro): é do cliente, e vai junto.
        string c = AcervoTests.Gravar(_raiz, "2026-10-16_10-00-00", "Antigo", cliente: "Vivo", projeto: "Antigo");
        string outro = AcervoTests.Gravar(_raiz, "2026-10-17_10-00-00", "Algar", cliente: "Algar", projeto: "Agentes");
        foreach (string p in new[] { "Sherlock", "Antigo" })
        {
            var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", p);
            arquivo.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = $"Do {p}", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
            arquivo.Salvar(_raiz);
        }
        new EstadoPropostoDoProjeto { Cliente = "Vivo", Projeto = "Kenan", Itens = [new() { Texto = "Proposto" }] }.Salvar(_raiz);

        int movidas = RenomeacaoDeProjetos.RenomearCliente(_raiz, cadastro, "Vivo", "Vivo Empresas");

        Assert.Equal(3, movidas);
        Assert.Equal(("Vivo Empresas", "Sherlock", null), Vinculo(a));
        Assert.Equal(("Vivo Empresas", "Kenan", "Comitê"), Vinculo(b));
        Assert.Equal(("Vivo Empresas", "Antigo", null), Vinculo(c));
        Assert.Equal(("Algar", "Agentes", null), Vinculo(outro));
        Assert.Equal("Do Sherlock", ArquivoDoProjeto.Ler(_raiz, "Vivo Empresas", "Sherlock").Itens.Single().Texto);
        Assert.Equal("Do Antigo", ArquivoDoProjeto.Ler(_raiz, "Vivo Empresas", "Antigo").Itens.Single().Texto);
        Assert.Equal("Vivo Empresas", ArquivoDoProjeto.Ler(_raiz, "Vivo Empresas", "Antigo").Cliente);
        Assert.NotNull(EstadoPropostoDoProjeto.Ler(_raiz, "Vivo Empresas", "Kenan"));
        Assert.Empty(Directory.EnumerateFiles(Path.Combine(_raiz, ArquivoDoProjeto.Pasta), "Vivo--*"));
        Assert.Equal(["Algar", "Vivo Empresas"], cadastro.ListarClientes());
    }

    [Fact]
    public void NomeEmUsoNaoMudaNadaNoDisco()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"), ("Vivo", "Kenan"), ("Algar", "Agentes"));
        string a = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Sherlock", cliente: "Vivo", projeto: "Sherlock");
        var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock");
        arquivo.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Fica", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        arquivo.Salvar(_raiz);
        var antes = Fotografia();

        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "Kenan"));
        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearCliente(_raiz, cadastro, "Vivo", "Algar"));
        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Fantasma", "Outro"));
        // As recusas que eram só do cadastro: ele agora é escrito por último, e
        // elas têm de vir antes do disco.
        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "   "));
        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "Sherlock"));
        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearCliente(_raiz, cadastro, "Vivo", ""));
        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearCliente(_raiz, cadastro, "Fantasma", "Outro"));

        Assert.Equal(antes, Fotografia());
        Assert.Equal(("Vivo", "Sherlock", null), Vinculo(a));
    }

    [Fact]
    public void NomeQueSoDifereDeOutroEmCaixaOuAcentoERecusadoSemMexerNoDisco()
    {
        // Os dois dividiriam o mesmo arquivo em _projetos/ e as mesmas reuniões:
        // seria uma junção escondida atrás de um renomear.
        var cadastro = Cadastro(("Vivo", "Sherlock"), ("Vivo", "Kenan"), ("Algar", "Agentes"));
        AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Sherlock", cliente: "Vivo", projeto: "Sherlock");
        var antes = Fotografia();

        var e = Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "kênan"));
        Assert.Contains("Kenan", e.Message);
        Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearCliente(_raiz, cadastro, "Vivo", "ALGAR"));

        Assert.Equal(antes, Fotografia());
    }

    [Fact]
    public void TrocarSoACaixaOuOAcentoDoProprioNomeFunciona()
    {
        var cadastro = Cadastro(("Vivo", "Ponte"));
        string a = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "Ponte", cliente: "Vivo", projeto: "Ponte");
        var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Ponte");
        arquivo.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Fica", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        arquivo.Salvar(_raiz);

        Assert.Equal(1, RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Ponte", "ponte"));
        Assert.Equal(("Vivo", "ponte", null), Vinculo(a));
        Assert.Equal(("ponte", "Fica"), (ArquivoDoProjeto.Ler(_raiz, "Vivo", "ponte").Projeto,
                                         ArquivoDoProjeto.Ler(_raiz, "Vivo", "ponte").Itens.Single().Texto));

        Assert.Equal(1, RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "ponte", "Pônte"));
        Assert.Equal(("Vivo", "Pônte", null), Vinculo(a));
        Assert.Equal("Fica", ArquivoDoProjeto.Ler(_raiz, "Vivo", "Pônte").Itens.Single().Texto);
        Assert.Single(Directory.EnumerateFiles(Path.Combine(_raiz, ArquivoDoProjeto.Pasta)));
        Assert.Equal(["Pônte"], cadastro.ListarProjetos("Vivo"));
    }

    [Fact]
    public void ArquivoPresoNoMeioDeixaOCadastroNoNomeAntigoERenomearDeNovoTermina()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        string[] pastas =
        [
            AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "A", cliente: "Vivo", projeto: "Sherlock"),
            AcervoTests.Gravar(_raiz, "2026-10-15_10-00-00", "B", cliente: "Vivo", projeto: "Sherlock"),
            AcervoTests.Gravar(_raiz, "2026-10-16_10-00-00", "C", cliente: "Vivo", projeto: "Sherlock"),
        ];
        var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock");
        arquivo.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Fica um só", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        arquivo.Salvar(_raiz);
        // O do meio preso, como o OneDrive o deixa enquanto sincroniza.
        string preso = Path.Combine(pastas[1], DadosDaReuniao.NomeDoArquivo);
        File.SetAttributes(preso, FileAttributes.ReadOnly);

        var e = Assert.Throws<InvalidOperationException>(() =>
            RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "Sherlock B2B"));

        Assert.Equal(RenomeacaoDeProjetos.ArquivoEmUso, e.Message);
        Assert.Equal(["Sherlock"], cadastro.ListarProjetos("Vivo"));      // dá para tentar de novo
        Assert.Equal("Sherlock", DadosDaReuniao.Ler(pastas[1]).Projeto);

        File.SetAttributes(preso, FileAttributes.Normal);
        RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "Sherlock B2B");

        Assert.All(pastas, p => Assert.Equal(("Vivo", "Sherlock B2B", null), Vinculo(p)));
        Assert.Equal(["Sherlock B2B"], cadastro.ListarProjetos("Vivo"));
        Assert.Equal(["Fica um só"], ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock B2B").Itens.Select(i => i.Texto));
        Assert.False(File.Exists(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Sherlock")));
    }

    [Fact]
    public void TrocarSoACaixaDoClienteFunciona()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        string a = AcervoTests.Gravar(_raiz, "2026-10-14_10-00-00", "A", cliente: "Vivo", projeto: "Sherlock");
        var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock");
        arquivo.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Fica", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        arquivo.Salvar(_raiz);

        Assert.Equal(1, RenomeacaoDeProjetos.RenomearCliente(_raiz, cadastro, "Vivo", "vivo"));

        Assert.Equal(("vivo", "Sherlock", null), Vinculo(a));
        var levado = ArquivoDoProjeto.Ler(_raiz, "vivo", "Sherlock");
        Assert.Equal(("vivo", "Fica"), (levado.Cliente, levado.Itens.Single().Texto));
        Assert.Single(Directory.EnumerateFiles(Path.Combine(_raiz, ArquivoDoProjeto.Pasta)));
        Assert.Equal(["vivo"], cadastro.ListarClientes());
    }

    [Fact]
    public void ArquivoAntigoIlegivelComONomeNovoJaOcupadoFicaDeLadoEmVezDeApagado()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        var orfao = ArquivoDoProjeto.Ler(_raiz, "Vivo", "B2B");
        orfao.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Do B2B apagado", Lado = "nosso", CriadoEm = "2026-09-01T09:00:00-03:00" });
        orfao.Salvar(_raiz);
        string velho = ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Sherlock");
        File.WriteAllText(velho, "{ \"versao\": 9, quebrado");

        RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "B2B");

        Assert.False(File.Exists(velho));
        string deLado = Assert.Single(Directory.EnumerateFiles(Path.Combine(_raiz, ArquivoDoProjeto.Pasta), Path.GetFileNameWithoutExtension(velho) + ".nao-lido-*.json"));
        Assert.Equal("{ \"versao\": 9, quebrado", File.ReadAllText(deLado));
        Assert.Equal(["Do B2B apagado"], ArquivoDoProjeto.Ler(_raiz, "Vivo", "B2B").Itens.Select(i => i.Texto));
    }

    [Fact]
    public void ArquivoDoProjetoPresoNoRenomearDaMensagemEmPortugues()
    {
        var cadastro = Cadastro(("Vivo", "Sherlock"));
        // Com o nome novo já ocupado por um arquivo, o renomear tem de ler o antigo para somá-los.
        var velho = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock");
        velho.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Do velho", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        velho.Salvar(_raiz);
        var orfao = ArquivoDoProjeto.Ler(_raiz, "Vivo", "B2B");
        orfao.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Do órfão", Lado = "nosso", CriadoEm = "2026-09-01T09:00:00-03:00" });
        orfao.Salvar(_raiz);

        using (new FileStream(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Sherlock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            var e = Assert.Throws<InvalidOperationException>(() =>
                RenomeacaoDeProjetos.RenomearProjeto(_raiz, cadastro, "Vivo", "Sherlock", "B2B"));
            Assert.Equal(RenomeacaoDeProjetos.ArquivoEmUso, e.Message);
        }
        Assert.Equal(["Sherlock"], cadastro.ListarProjetos("Vivo"));
    }

    [Fact]
    public void SomarUmArquivoNeleMesmoNaoMexeEmNada()
    {
        // "Pónte" e "Ponte" dão o mesmo caminho: a chave é minúscula e sem acento.
        var arquivo = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Ponte");
        arquivo.Itens.Add(new() { Id = "m1", Tipo = "pendente", Texto = "Fica", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        arquivo.Salvar(_raiz);
        string antes = File.ReadAllText(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Ponte"));

        JuncaoDeProjetos.SomarArquivoDoProjeto(_raiz, ("Vivo", "Pónte"), ("Vivo", "Ponte"));

        Assert.Equal(antes, File.ReadAllText(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Ponte")));
    }

    [Fact]
    public void SomarDeNovoDepoisDeUmApagarQueFalhouNaoDuplicaOsItens()
    {
        // O destino já foi gravado com os itens da origem, e o apagar da origem
        // não aconteceu: repetir não pode pô-los de novo.
        var item = new ItemManual { Id = "m1", Tipo = "pendente", Texto = "Um só", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" };
        var origem = ArquivoDoProjeto.Ler(_raiz, "Vivo", "Sherlock");
        origem.Itens.Add(item);
        origem.Acontecimentos.Add(new() { Em = "2026-10-02T09:00:00-03:00", Reuniao = "", Item = "m1", Tipo = "nota", Texto = "uma nota" });
        origem.Salvar(_raiz);
        var destino = ArquivoDoProjeto.Ler(_raiz, "Vivo", "B2B");
        destino.Itens.Add(new ItemManual { Id = "m4", Tipo = "pendente", Texto = "Um só", Lado = "nosso", CriadoEm = "2026-10-01T09:00:00-03:00" });
        destino.Acontecimentos.Add(new() { Em = "2026-10-02T09:00:00-03:00", Reuniao = "", Item = "m4", Tipo = "nota", Texto = "uma nota" });
        destino.Salvar(_raiz);

        JuncaoDeProjetos.SomarArquivoDoProjeto(_raiz, ("Vivo", "Sherlock"), ("Vivo", "B2B"));

        var junto = ArquivoDoProjeto.Ler(_raiz, "Vivo", "B2B");
        Assert.Equal(["m4"], junto.Itens.Select(i => i.Id));
        Assert.Single(junto.Acontecimentos);
        Assert.False(File.Exists(ArquivoDoProjeto.Caminho(_raiz, "Vivo", "Sherlock")));
    }

    /// <summary>Cada arquivo do acervo e o que ele tem — para conferir que nada mudou.</summary>
    private SortedDictionary<string, string> Fotografia() =>
        new(Directory.EnumerateFiles(_raiz, "*", SearchOption.AllDirectories)
            .ToDictionary(f => Path.GetRelativePath(_raiz, f), File.ReadAllText), StringComparer.Ordinal);
}
