import AVFoundation
import CoreMedia
import ScreenCaptureKit

// O microfone (AVCapture) e o áudio do sistema (ScreenCaptureKit), entregues
// como float32 mono a 48 kHz. O alinhamento das faixas, a deriva do relógio e o
// silêncio dos buracos ficam no núcleo (Gravacao/FaixaRecebida.cs): aqui só se
// captura, e se tenta de novo quando o aparelho some no meio da reunião.

let taxaDaCaptura = 48_000

/// As amostras de um buffer em float32, mixadas para mono.
func mono(_ buffer: CMSampleBuffer) -> [Float] {
    guard let formato = CMSampleBufferGetFormatDescription(buffer),
          let asbd = CMAudioFormatDescriptionGetStreamBasicDescription(formato)?.pointee,
          asbd.mFormatFlags & kAudioFormatFlagIsFloat != 0, asbd.mBitsPerChannel == 32
    else { return [] }
    let quadros = CMSampleBufferGetNumSamples(buffer)
    guard quadros > 0 else { return [] }

    var saida = [Float](repeating: 0, count: quadros)
    try? buffer.withAudioBufferList { lista, _ in
        var canais = 0
        for b in lista {
            guard let p = b.mData?.assumingMemoryBound(to: Float.self) else { continue }
            let n = Int(max(1, b.mNumberChannels))   // 1 quando os canais vêm separados
            let disponiveis = min(quadros, Int(b.mDataByteSize) / 4 / n)
            for i in 0..<disponiveis {
                for c in 0..<n { saida[i] += p[i * n + c] }
            }
            canais += n
        }
        if canais > 1 { for i in 0..<quadros { saida[i] /= Float(canais) } }
    }
    return saida
}

/// Pelo valor, e não pela constante: ela mudou de nome entre versões do SDK, e
/// este código é compilado no Mac de quem instala, com o SDK que houver lá.
enum Aviso {
    static let microfoneEntrou = Notification.Name("AVCaptureDeviceWasConnectedNotification")
    static let microfoneSaiu = Notification.Name("AVCaptureDeviceWasDisconnectedNotification")
    static let sessaoCaiu = Notification.Name("AVCaptureSessionRuntimeErrorNotification")
}

// MARK: - Microfone

/// Tudo aqui roda na `fila`, menos o que diz o contrário.
final class Microfone: NSObject, AVCaptureAudioDataOutputSampleBufferDelegate, @unchecked Sendable {
    private let entregar: ([Float]) -> Void
    private let falhar: (String) -> Void
    private let fila = DispatchQueue(label: "pulsemeet.mic", qos: .userInitiated)
    private let filaDeAudio = DispatchQueue(label: "pulsemeet.mic.audio", qos: .userInteractive)
    private let vigia = Vigia()
    private var sessao: AVCaptureSession?
    private var aparelho: AVCaptureDevice?
    private var ligado = false

    init(entregar: @escaping ([Float]) -> Void, falhar: @escaping (String) -> Void) {
        self.entregar = entregar
        self.falhar = falhar
        super.init()
        let c = NotificationCenter.default
        c.addObserver(self, selector: #selector(entrou), name: Aviso.microfoneEntrou, object: nil)
        c.addObserver(self, selector: #selector(sumiu), name: Aviso.microfoneSaiu, object: nil)
        c.addObserver(self, selector: #selector(caiu), name: Aviso.sessaoCaiu, object: nil)
    }

    deinit { NotificationCenter.default.removeObserver(self) }

    static func listar() -> [[String: Any]] {
        let padrao = AVCaptureDevice.default(for: .audio)?.uniqueID
        return AVCaptureDevice.devices(for: .audio).map {
            ["id": $0.uniqueID, "nome": $0.localizedName, "padrao": $0.uniqueID == padrao]
        }
    }

    func iniciar(_ id: String?) {
        fila.async { [self] in ligado = true }
        AVCaptureDevice.requestAccess(for: .audio) { [self] pode in
            fila.async { [self] in
                guard ligado else { return }   // pararam antes de a permissão ser respondida
                guard pode else {
                    falhar("o macOS não deu acesso ao microfone. Libere em Ajustes do Sistema, "
                           + "Privacidade e Segurança, Microfone")
                    return
                }
                abrir(id.flatMap { AVCaptureDevice(uniqueID: $0) } ?? AVCaptureDevice.default(for: .audio))
                vigia.comecar { [weak self] in
                    self?.falhar("o microfone parou de entregar som")
                    self?.fila.async { self?.reabrir() }
                }
            }
        }
    }

    func parar() {
        fila.async { [self] in
            ligado = false
            vigia.parar()
            desmontar()
        }
    }

    private func reabrir() {
        guard ligado else { return }
        abrir(aparelho?.isConnected == true ? aparelho : AVCaptureDevice.default(for: .audio))
    }

    private func desmontar() {
        sessao?.stopRunning()
        sessao = nil
        aparelho = nil
    }

    private func abrir(_ d: AVCaptureDevice?) {
        desmontar()
        guard let d else { falhar("nenhum microfone encontrado"); return }
        do {
            let s = AVCaptureSession()
            let entrada = try AVCaptureDeviceInput(device: d)
            let saida = AVCaptureAudioDataOutput()
            saida.audioSettings = [
                AVFormatIDKey: kAudioFormatLinearPCM,
                AVSampleRateKey: taxaDaCaptura,
                AVNumberOfChannelsKey: 1,
                AVLinearPCMBitDepthKey: 32,
                AVLinearPCMIsFloatKey: true,
                AVLinearPCMIsBigEndianKey: false,
                AVLinearPCMIsNonInterleaved: false,
            ]
            saida.setSampleBufferDelegate(self, queue: filaDeAudio)
            guard s.canAddInput(entrada), s.canAddOutput(saida) else {
                falhar("\(d.localizedName) não aceitou a captura")
                return
            }
            s.addInput(entrada)
            s.addOutput(saida)
            s.startRunning()
            sessao = s
            aparelho = d
        } catch {
            falhar("\(d.localizedName): \(error.localizedDescription)")
        }
    }

    // O fone saiu do ouvido, a dock foi desligada: segue no padrão. O buraco da
    // troca vira silêncio no núcleo.
    @objc private func sumiu(_ n: Notification) {
        let quem = (n.object as? AVCaptureDevice)?.uniqueID
        fila.async { [self] in
            guard ligado, quem == aparelho?.uniqueID else { return }
            abrir(AVCaptureDevice.default(for: .audio))
        }
    }

    // Num Mac sem microfone embutido, tirar o fone deixa a gravação sem nenhum.
    @objc private func entrou(_ n: Notification) {
        fila.async { [self] in if sessao == nil { reabrir() } }
    }

    @objc private func caiu(_ n: Notification) {
        let quem = n.object as? AVCaptureSession
        fila.asyncAfter(deadline: .now() + 1) { [self] in
            if let sessao, quem === sessao { reabrir() }
        }
    }

    func captureOutput(_ output: AVCaptureOutput, didOutput buffer: CMSampleBuffer,
                       from connection: AVCaptureConnection) {
        vigia.chegou()
        entregar(mono(buffer))
    }
}

// MARK: - Áudio do sistema

final class AudioDoSistema: NSObject, SCStreamOutput, SCStreamDelegate, @unchecked Sendable {
    private let entregar: ([Float]) -> Void
    private let falhar: (String) -> Void
    private let filaDeAudio = DispatchQueue(label: "pulsemeet.sistema.audio", qos: .userInteractive)
    private let filaDeTela = DispatchQueue(label: "pulsemeet.sistema.tela", qos: .background)
    private let vigia = Vigia()
    private let trava = NSLock()
    private var ligado = false
    /// As aberturas são numeradas, porque uma pode ficar presa esperando o macOS
    /// enquanto outra começa. Parar cancela as que houver até ali.
    private var ultima = 0
    private var canceladas = 0
    private var abrindo = 0
    /// O único de quem o áudio vale: dois juntos dobrariam o som.
    private var fluxo: SCStream?

    init(entregar: @escaping ([Float]) -> Void, falhar: @escaping (String) -> Void) {
        self.entregar = entregar
        self.falhar = falhar
    }

    private func comTrava<T>(_ f: () -> T) -> T {
        trava.lock()
        defer { trava.unlock() }
        return f()
    }

    func iniciar() {
        comTrava { ligado = true }
        abrir()
        vigia.comecar { [weak self] in
            self?.falhar("o macOS parou de entregar o som do sistema")
            self?.recomecar()
        }
    }

    func parar() {
        vigia.parar()
        let velho = comTrava { () -> SCStream? in
            defer { (ligado, canceladas, fluxo) = (false, ultima, nil) }
            return fluxo
        }
        // Sem esperar: com o macOS travado, parar também trava. O fluxo fala com
        // este objeto até o fim, e quem parou pode já tê-lo largado.
        Task {
            try? await velho?.stopCapture()
            withExtendedLifetime(self) {}
        }
    }

    /// Fecha o fluxo e só depois abre outro: quando o serviço de som do macOS
    /// cai, o que é aberto ao lado do velho nasce mudo. Se fechar travar, o vigia
    /// chama de novo, e aí já não há o que fechar.
    private func recomecar() {
        let (velho, vista) = comTrava { () -> (SCStream?, Int) in
            defer { fluxo = nil }
            return (fluxo, ultima)
        }
        Task {
            try? await velho?.stopCapture()
            try? await Task.sleep(nanoseconds: 1_000_000_000)
            abrir(depoisDe: vista)
        }
    }

    /// `depoisDe` é a última abertura que quem marcou esta conhecia: se já houve
    /// outra, esta sobra.
    private func abrir(depoisDe vista: Int? = nil) {
        guard let minha = comTrava({ () -> Int? in
            // Duas por vez: com o macOS travado elas se acumulariam, e na volta
            // começariam todas juntas.
            guard ligado, fluxo == nil, abrindo < 2, vista ?? ultima == ultima else { return nil }
            abrindo += 1
            ultima += 1
            return ultima
        }) else { return }
        Task {
            defer { comTrava { abrindo -= 1 } }
            do {
                let conteudo = try await SCShareableContent.excludingDesktopWindows(false, onScreenWindowsOnly: false)
                guard let tela = conteudo.displays.first else { throw Falha.semTela }

                let c = SCStreamConfiguration()
                c.capturesAudio = true
                c.excludesCurrentProcessAudio = true   // ouvir uma gravação antiga não entra na nova
                c.sampleRate = taxaDaCaptura
                c.channelCount = 2
                // Não existe fluxo só de áudio: a imagem vai no menor custo
                // possível, e é descartada.
                c.width = 2
                c.height = 2
                c.minimumFrameInterval = CMTime(value: 5, timescale: 1)
                c.showsCursor = false

                let novo = SCStream(filter: SCContentFilter(display: tela, excludingWindows: []),
                                    configuration: c, delegate: self)
                try novo.addStreamOutput(self, type: .audio, sampleHandlerQueue: filaDeAudio)
                try novo.addStreamOutput(self, type: .screen, sampleHandlerQueue: filaDeTela)
                try await novo.startCapture()
                // Pararam enquanto ele começava, ou outra abertura chegou antes.
                let sobrou = comTrava { () -> Bool in
                    guard minha > canceladas, fluxo == nil else { return true }
                    fluxo = novo
                    return false
                }
                if sobrou { try? await novo.stopCapture() }
            } catch {
                guard comTrava({ minha > canceladas && fluxo == nil }) else { return }
                // Sem a permissão, tentar de novo seria pedir de novo. O resto
                // passa: a tela que apagou, o monitor que saiu.
                if Self.codigo(error) == .userDeclined {
                    parar()
                    falhar("o macOS não deu acesso ao áudio do sistema. Libere em Ajustes do Sistema, "
                           + "Privacidade e Segurança, Gravação de Tela e Áudio do Sistema, e abra o app de novo")
                } else {
                    falhar(error.localizedDescription)
                    recomecar()
                }
            }
        }
    }

    private enum Falha: LocalizedError {
        case semTela
        var errorDescription: String? { "nenhuma tela ligada para capturar o áudio do sistema" }
    }

    /// No macOS 14 o erro da parada às vezes chega nulo, contra o que o tipo
    /// promete, e olhá-lo derruba o app (developer.apple.com/forums/thread/773822).
    private static func codigo(_ e: Error) -> SCStreamError.Code? {
        unsafeBitCast(e, to: UInt.self) == 0 ? nil : (e as? SCStreamError)?.code
    }

    func stream(_ stream: SCStream, didOutputSampleBuffer buffer: CMSampleBuffer, of type: SCStreamOutputType) {
        guard type == .audio, comTrava({ fluxo === stream }) else { return }
        vigia.chegou()
        entregar(mono(buffer))
    }

    func stream(_ stream: SCStream, didStopWithError error: Error) {
        guard comTrava({ fluxo === stream }) else { return }
        // Parar pelo item do macOS na barra de menus é decisão da pessoa.
        if Self.codigo(error) == .userStopped {
            parar()
            falhar("a captura foi interrompida pela barra de menus do macOS")
        } else {
            recomecar()
        }
    }
}
