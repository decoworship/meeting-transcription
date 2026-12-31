import AppKit
import WebKit

// Abre a interface de verdade num WKWebView, com o núcleo de verdade, e prova o
// que só o WebKit do Mac responde: tocar um WAV pelo esquema pulsemeet://, pular
// para o meio, copiar, e percorrer as telas sem erro. Ver mac/Testes/provar.sh.
//
//   prova_da_pagina <PulseMeetNucleo> <pasta temporária> <pasta das fotos>

struct Reprovou: Error, CustomStringConvertible {
    let description: String
}

@main
@MainActor
final class Prova: NSObject, NSApplicationDelegate {
    private let pagina = Pagina()
    private let canal = Canal()
    private var janela: NSWindow!
    private var carregou = false
    private let gravacoes = URL(fileURLWithPath: CommandLine.arguments[2]).appendingPathComponent("gravacoes")
    private let fotos = URL(fileURLWithPath: CommandLine.arguments[3])

    static func main() {
        let app = NSApplication.shared
        let prova = Prova()
        app.delegate = prova
        app.setActivationPolicy(.regular)
        withExtendedLifetime(prova) { app.run() }
    }

    func applicationDidFinishLaunching(_ n: Notification) {
        janela = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1200, height: 800),
                          styleMask: [.titled], backing: .buffered, defer: false)
        janela.contentView = pagina.web
        janela.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
        pagina.web.configuration.userContentController.addUserScript(WKUserScript(source: """
            window.__erros = [];
            addEventListener("error", (e) => __erros.push(e.message || `não carregou: ${e.target?.src || e.target?.href}`), true);
            addEventListener("unhandledrejection", (e) => __erros.push(String(e.reason)));
            """, injectionTime: .atDocumentStart, forMainFrameOnly: true))
        DispatchQueue.main.asyncAfter(deadline: .now() + 90) {
            print("  FALHOU · 90 s sem acabar")
            exit(1)
        }
        Task {
            do {
                try await provar()
                print("tudo certo")
                canal.fechar()
                exit(0)
            } catch {
                print("  FALHOU · \(error)")
                await fotografar("pagina-erro")
                exit(1)
            }
        }
    }

    private func provar() async throws {
        try montarGravacao()
        pagina.canal = canal
        canal.aoReceber = { tipo, q in
            DispatchQueue.main.async { MainActor.assumeIsolated { self.chegou(tipo, q) } }
        }
        try canal.abrir(URL(fileURLWithPath: CommandLine.arguments[1]), ["--gravacoes", gravacoes.path])
        // Pronta de verdade: um roteiro começado antes disso morre na navegação.
        for _ in 0..<200 where !carregou || pagina.web.isLoading { try await Task.sleep(nanoseconds: 100_000_000) }
        guard carregou, !pagina.web.isLoading else { throw Reprovou(description: "a página não carregou") }

        let roteiro = try String(contentsOf: URL(fileURLWithPath: #filePath).deletingLastPathComponent()
            .appendingPathComponent("prova_da_pagina.js"), encoding: .utf8)
        let linhas = try await pagina.web.callAsyncJavaScript(roteiro, arguments: [:], in: nil, contentWorld: .page)
        for l in linhas as? [String] ?? [] { print("  ok · \(l)") }
        await fotografar("revisao")

        try await Task.sleep(nanoseconds: 300_000_000)
        guard NSPasteboard.general.string(forType: .string) == "copiado pela prova" else {
            throw Reprovou(description: "copiar não chegou à área de transferência")
        }
        print("  ok · copiar chega à área de transferência")

        for tela in ["ir-gravador", "ir-reunioes", "ir-projetos", "ir-config"] {
            _ = try await pagina.web.evaluateJavaScript("document.getElementById('\(tela)').click(); 0")
            try await Task.sleep(nanoseconds: 1_500_000_000)
            await fotografar(tela)
        }
        let erros = try await pagina.web.evaluateJavaScript("window.__erros") as? [String] ?? ["sem a lista de erros"]
        guard erros.isEmpty else { throw Reprovou(description: "erros na página: \(erros)") }
        print("  ok · quatro telas percorridas sem erro")
    }

    private func chegou(_ tipo: Quadro, _ q: Data) {
        switch tipo {
        case .pagina: pagina.receber(q)
        case .recurso: if let r = Recurso(q) { pagina.receber(r) }
        case .audio: break
        case .comando:
            guard let c = (try? JSONSerialization.jsonObject(with: q)) as? [String: Any],
                  c["cmd"] as? String == "pronto" else { return }
            pagina.gravacoes = gravacoes
            canal.comando("visivel", ["valor": true])
            // A mesma página, já na revisão da única gravação que existe.
            pagina.web.load(URLRequest(url: URL(string: "#revisao=0", relativeTo: Pagina.raiz)!.absoluteURL))
            carregou = true
        }
    }

    private func fotografar(_ nome: String) async {
        guard let img = try? await pagina.web.takeSnapshot(configuration: nil),
              let t = img.tiffRepresentation, let b = NSBitmapImageRep(data: t),
              let png = b.representation(using: .png, properties: [:]) else { return }
        try? png.write(to: fotos.appendingPathComponent("\(nome).png"))
    }

    /// Dez minutos de um tom baixo, com o som que a revisão toca, uma imagem e
    /// uma transcrição de três trechos.
    private func montarGravacao() throws {
        let pasta = gravacoes.appendingPathComponent("2026-12-30_10-00-00")
        try FileManager.default.createDirectory(at: pasta.appendingPathComponent("capturas"),
                                                withIntermediateDirectories: true)
        try FileManager.default.createDirectory(at: fotos, withIntermediateDirectories: true)

        var segundo = Data()
        for i in 0..<16_000 {
            withUnsafeBytes(of: Int16(1500 * sin(Double(i) * 2 * .pi * 440 / 16_000)).littleEndian) {
                segundo.append(contentsOf: $0)
            }
        }
        let bytes = segundo.count * 600
        var wav = Data()
        func u32(_ v: Int) { withUnsafeBytes(of: UInt32(v).littleEndian) { wav.append(contentsOf: $0) } }
        func u16(_ v: Int) { withUnsafeBytes(of: UInt16(v).littleEndian) { wav.append(contentsOf: $0) } }
        wav.append(Data("RIFF".utf8)); u32(36 + bytes); wav.append(Data("WAVEfmt ".utf8))
        u32(16); u16(1); u16(1); u32(16_000); u32(32_000); u16(2); u16(16)
        wav.append(Data("data".utf8)); u32(bytes)
        for _ in 0..<600 { wav.append(segundo) }
        for f in ["mix.wav", "mic.wav", "system.wav"] { try wav.write(to: pasta.appendingPathComponent(f)) }

        let ponto = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 320, pixelsHigh: 180, bitsPerSample: 8,
                                     samplesPerPixel: 4, hasAlpha: true, isPlanar: false,
                                     colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        try ponto.representation(using: .png, properties: [:])!
            .write(to: pasta.appendingPathComponent("capturas/tela às 5.png"))

        func trecho(_ de: Double, _ quem: String, _ texto: String) -> [String: Any] {
            ["start": de, "end": de + 8, "speaker": quem, "text": texto]
        }
        let transcricao: [String: Any] = ["language": "pt", "duration": 600, "segments": [
            trecho(0, "You", "Este é o começo."), trecho(300, "Speaker 1", "Este é o trecho do meio."),
            trecho(590, "You", "Este é o fim."),
        ]]
        try JSONSerialization.data(withJSONObject: transcricao)
            .write(to: pasta.appendingPathComponent("transcricao.json"))
        let faixa: [String: Any] = ["file": "mic.wav", "device": "Microfone", "frames": 9_600_000]
        try JSONSerialization.data(withJSONObject: [
            "recorded_at": "2026-12-30T10:00:00+00:00", "duration_s": 600, "sample_rate": 16_000,
            "tracks": ["mic": faixa, "system": faixa], "meeting": [String: Any](),
        ] as [String: Any]).write(to: pasta.appendingPathComponent("meta.json"))
    }
}
