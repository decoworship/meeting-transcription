import Foundation

// Prova o Canal, os Arquivos e o Vigia da casca, com o núcleo de verdade. Roda no Mac
// e no Linux — ver mac/Testes/provar.sh.
//
//   prova <PulseMeetNucleo> <pasta temporária>

func confere(_ ok: Bool, _ que: String) {
    print(ok ? "  ok · \(que)" : "  FALHOU · \(que)")
    if !ok { exit(1) }
}

@main
struct Prova {
    static func main() throws {
        let pasta = URL(fileURLWithPath: CommandLine.arguments[2])
        try arquivos(pasta.appendingPathComponent("arquivos"))
        vigia()
        try canal(URL(fileURLWithPath: CommandLine.arguments[1]), pasta.appendingPathComponent("gravacoes"))
        print("tudo certo")
    }

    static func arquivos(_ raiz: URL) throws {
        let fm = FileManager.default
        try fm.createDirectory(at: raiz.appendingPathComponent("a b"), withIntermediateDirectories: true)
        let bytes = Data((0..<3_000_000).map { UInt8(truncatingIfNeeded: $0 / 7) })
        let wav = raiz.appendingPathComponent("a b/mic.wav")
        try bytes.write(to: wav)
        try Data("segredo".utf8).write(to: raiz.deletingLastPathComponent().appendingPathComponent("fora.txt"))

        confere(Arquivos.resolver(raiz, "a b/mic.wav") != nil, "acha o arquivo com espaço no nome")
        confere(Arquivos.resolver(raiz, "../fora.txt") == nil, "não sai da pasta com ..")
        confere(Arquivos.resolver(raiz, "a b") == nil && Arquivos.resolver(raiz, "nada.wav") == nil,
                "pasta e arquivo que não existe dão 404")

        let dois = Arquivos.responder(wav, faixa: "bytes=0-1")
        confere(dois.status == 206 && dois.corpo.count == 2
                && dois.cabecalhos["Content-Range"] == "bytes 0-1/3000000", "a sondagem do WebKit (0-1)")
        let meio = Arquivos.responder(wav, faixa: "bytes=1500000-")
        confere(meio.corpo == bytes.subdata(in: 1_500_000..<1_500_000 + Arquivos.maximoPorFaixa)
                && meio.cabecalhos["Content-Length"] == String(Arquivos.maximoPorFaixa), "pular para o meio")
        let fim = Arquivos.responder(wav, faixa: "bytes=-10")
        confere(fim.corpo == bytes.suffix(10), "os últimos bytes")
        confere(Arquivos.responder(wav, faixa: "bytes=3000000-").status == 416, "depois do fim é 416")
        confere(Arquivos.responder(wav, faixa: nil).corpo == bytes, "o arquivo inteiro")
    }

    static func vigia() {
        let v = Vigia(limite: 1), trava = NSLock()
        var chamou = 0
        func vezes() -> Int { trava.lock(); defer { trava.unlock() }; return chamou }
        v.comecar { trava.lock(); chamou += 1; trava.unlock() }
        for _ in 0..<30 { v.chegou(); Thread.sleep(forTimeInterval: 0.05) }
        confere(vezes() == 0, "o vigia deixa em paz a faixa que entrega")
        Thread.sleep(forTimeInterval: 3.4)
        confere(vezes() >= 2, "e insiste enquanto ela está calada")
        v.parar()
        let antes = vezes()
        Thread.sleep(forTimeInterval: 1.5)
        confere(vezes() == antes, "parado, não chama mais")
#if os(macOS)
        // O que o macOS 14 às vezes entrega (ver Captura.swift), pela mesma porta.
        AudioDoSistema(entregar: { _ in }, falhar: { _ in })
            .perform(NSSelectorFromString("stream:didStopWithError:"), with: nil, with: nil)
        confere(true, "a parada com erro nulo não derruba o app")
#endif
    }

    static func canal(_ nucleo: URL, _ gravacoes: URL) throws {
        let c = Canal()
        let trava = NSCondition()
        var comandos: [[String: Any]] = [], paginas: [[String: Any]] = [], recursos: [Recurso] = []
        var codigo: Int32?
        c.aoReceber = { tipo, q in
            trava.lock()
            let j = (try? JSONSerialization.jsonObject(with: q)) as? [String: Any]
            switch tipo {
            case .comando: comandos.append(j ?? [:])
            case .pagina: paginas.append(j ?? [:])
            case .recurso: if let r = Recurso(q) { recursos.append(r) }
            case .audio: break
            }
            trava.broadcast()
            trava.unlock()
        }
        c.aoFechar = { s in trava.lock(); codigo = s; trava.broadcast(); trava.unlock() }
        func esperar(_ que: String, _ pronto: () -> Bool) {
            let limite = Date().addingTimeInterval(20)
            trava.lock()
            defer { trava.unlock() }
            while !pronto() { if !trava.wait(until: limite) { break } }
            confere(pronto(), que)
        }
        func chegou(_ cmd: String) -> Bool { comandos.contains { $0["cmd"] as? String == cmd } }

        try c.abrir(nucleo, ["--gravacoes", gravacoes.path])
        esperar("o núcleo sobe e diz que está pronto") { chegou("pronto") }
        c.comando("recurso", ["id": 7, "caminho": "/"])
        esperar("a página vem inteira") {
            recursos.contains { $0.id == 7 && $0.status == 200 && $0.tipo.hasPrefix("text/html")
                && String(decoding: $0.bytes, as: UTF8.self).contains("</html>") }
        }
        c.enviar(.pagina, Data(#"{"id":1,"op":"operacao-que-nao-existe"}"#.utf8))
        esperar("a ponte responde ao pedido") { paginas.contains { $0["id"] as? Int == 1 } }

        // O relógio que não salta quando o sistema acerta a hora, como o do gravador.
        func agora() -> TimeInterval { ProcessInfo.processInfo.systemUptime }
        let inicio = agora()
        c.comando("clicar")
        esperar("gravar pede a captura") { chegou("capturar") }
        let bloco = (0..<480).map { Float(0.2 * sin(Double($0) * 2 * .pi * 10 / 480)) }
        // Como uma placa de som: numa máquina ocupada os blocos chegam tarde e
        // juntos, mas não falta nenhum.
        let ligou = agora()
        var enviados = 0
        while enviados < 200 {
            if agora() - ligou < Double(enviados) * 0.01 {
                Thread.sleep(forTimeInterval: 0.01)
                continue
            }
            c.audio(.mic, bloco)
            c.audio(.sistema, bloco)
            enviados += 1
        }
        let decorrido = agora() - inicio
        c.fechar()
        esperar("fechar o canal encerra o núcleo sem erro") { codigo == 0 }

        let gravada = try FileManager.default.contentsOfDirectory(at: gravacoes, includingPropertiesForKeys: nil)
            .first { $0.hasDirectoryPath }!
        for f in ["mic.wav", "system.wav"] {
            let d = try Data(contentsOf: gravada.appendingPathComponent(f))
            let s = Double(d.count - 44) / 32_000
            // Contra o relógio, que é a promessa do gravador.
            confere(abs(s - decorrido) < 0.5 && d.dropFirst(44).contains { $0 != 0 },
                    "\(f) com som, \(String(format: "%.2f s para %.2f s de relógio", s, decorrido))")
        }
        confere(FileManager.default.fileExists(atPath: gravada.appendingPathComponent("meta.json").path),
                "meta.json escrito")
    }
}
