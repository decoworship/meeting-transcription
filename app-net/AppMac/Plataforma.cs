using System.Diagnostics;
using System.Text.Json.Nodes;
using MeetingApp.Mac;
using MeetingRecorder.Capture;

// Os mesmos nomes de App/Nativo e App/Bandeja, para o Ponte.cs e o Gravador.cs
// compilarem aqui sem saber em que sistema estão.
namespace MeetingApp.App.Nativo
{
    internal static class Plataforma
    {
        /// <summary>Abre o Finder com o arquivo selecionado.</summary>
        public static void MostrarArquivo(string caminho) => Abrir("-R", caminho);

        public static void AbrirPasta(string pasta) => Abrir(pasta);

        private static void Abrir(params string[] argumentos) =>
            Process.Start(new ProcessStartInfo("/usr/bin/open", argumentos))?.Dispose();

        /// <summary>Vazio: o vídeo da tela ainda não existe no Mac (docs/MAC.md).</summary>
        public static List<DispositivoResumo> Telas() => [];

        /// <summary>Confere que dá para escrever, antes de aceitar a pasta.</summary>
        public static bool PodeEscrever(string pasta, out string? erro)
        {
            try
            {
                Directory.CreateDirectory(pasta);
                string teste = Path.Combine(pasta, ".gravador-teste");
                File.WriteAllText(teste, "ok");
                File.Delete(teste);
                erro = null;
                return true;
            }
            catch (Exception e)
            {
                erro = e.Message;
                return false;
            }
        }
    }

    /// <summary>O diálogo de pasta, que quem abre é a casca.</summary>
    internal static class SeletorDePasta
    {
        private static TaskCompletionSource<string?>? _espera;

        public static string? Escolher(IntPtr dono, string pastaInicial, string titulo)
        {
            if (_espera is { Task.IsCompleted: false }) return null;   // já há um aberto
            var espera = _espera = new(TaskCreationOptions.RunContinuationsAsynchronously);
            Programa.Casca.EnviarComando("escolher-pasta",
                new JsonObject { ["inicial"] = pastaInicial, ["titulo"] = titulo });
            return Programa.Laco.Esperar(espera.Task);
        }

        public static void Responder(string? caminho) => _espera?.TrySetResult(caminho);
    }
}

namespace MeetingApp.App.Bandeja
{
    /// <summary>
    /// A metade do gravador que só existe no Mac: as faixas vêm da casca.
    /// </summary>
    internal sealed partial class Gravador
    {
        private void AbrirFaixas(string pasta)
        {
            var mic = Dispositivos.Atual.Entradas.FirstOrDefault(d => d.Id == Cfg.MicId)
                      ?? Dispositivos.Atual.Entradas.FirstOrDefault(d => d.EhPadrao);
            _capturas.Add(new FaixaCapturada(Path.Combine(pasta, "system.wav"), "system", "Áudio do sistema"));
            _capturas.Add(new FaixaCapturada(Path.Combine(pasta, "mic.wav"), "mic", mic?.Nome ?? "Microfone padrão"));
        }

        /// <remarks>Com o motivo: no Mac costuma ser uma permissão que a pessoa resolve.</remarks>
        private static string AvisoDeQueda(FaixaCapturada c) =>
            $"Sem {(c.Stats.Nome == "mic" ? "microfone" : "áudio do sistema")}: {c.MotivoDaFalha}";

        /// <summary>Sempre falso: o vídeo da tela ainda não existe no Mac.</summary>
        public bool GravandoTela => false;

        private bool QuerAExtensao => Cfg.SincronizarMuteNoNavegador;

        /// <remarks>
        /// É a hora em que o <c>Iniciar</c> comum já tem as faixas prontas para
        /// receber, e é aqui que a casca é mandada capturar.
        /// </remarks>
        private void IniciarTela(long origem) =>
            Programa.Casca.EnviarComando("capturar", new JsonObject { ["mic"] = Cfg.MicId });

        private void PararTela() => Programa.Casca.EnviarComando("parar-captura");
    }

    internal static class Win32Aviso
    {
        public const uint Info = 1, Atencao = 2, Erro = 3;
    }
}

namespace MeetingRecorder.Capture
{
    /// <summary>Os microfones, como a casca os enumerou por último.</summary>
    internal sealed class CatalogoDeDispositivos : IDisposable
    {
        public CatalogoInstantaneo Atual { get; set; } = CatalogoInstantaneo.Vazio;
        public void Dispose() { }
    }
}
