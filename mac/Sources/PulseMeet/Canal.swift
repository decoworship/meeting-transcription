import Foundation

// O canal com o núcleo em C#: quadros binários pelos pipes de um processo
// filho. O espelho disto é app-net/AppMac/Hospedeiro.cs.
//
//   [tipo: 1 byte][tamanho: uint32 LE][conteúdo]
//
// Só Foundation, de propósito: este arquivo compila e se prova no Linux contra
// o núcleo de verdade (mac/Testes/prova.swift).

enum Quadro: UInt8 {
    case pagina = 0x50    // P: JSON da ponte.js, nos dois sentidos
    case comando = 0x43   // C: comando JSON com "cmd", nos dois sentidos
    case audio = 0x41     // A: [faixa u8][float32 LE mono 48 kHz], daqui para lá
    case recurso = 0x52   // R: [id u32][status u16][tam. do tipo u16][tipo][bytes]
}

enum Faixa: UInt8 {
    case mic = 0
    case sistema = 1

    var nome: String { self == .mic ? "mic" : "system" }
}

struct Recurso {
    let id: UInt32
    let status: Int
    let tipo: String
    let bytes: Data

    init?(_ q: Data) {
        guard q.count >= 8 else { return nil }
        let b = [UInt8](q.prefix(8))
        id = UInt32(b[0]) | UInt32(b[1]) << 8 | UInt32(b[2]) << 16 | UInt32(b[3]) << 24
        status = Int(b[4]) | Int(b[5]) << 8
        let n = Int(b[6]) | Int(b[7]) << 8
        guard q.count >= 8 + n else { return nil }
        tipo = String(decoding: q.dropFirst(8).prefix(n), as: UTF8.self)
        bytes = Data(q.dropFirst(8 + n))
    }
}

final class Canal: @unchecked Sendable {
    /// Chamados numa thread própria, na ordem de chegada.
    var aoReceber: ((Quadro, Data) -> Void)?
    var aoFechar: ((Int32) -> Void)?

    private let processo = Process()
    private let entrada = Pipe()
    private let saida = Pipe()
    // Escrever num pipe pode bloquear, e quem manda áudio não pode esperar.
    private let fila = DispatchQueue(label: "pulsemeet.canal")
    private var fechado = false

    func abrir(_ executavel: URL, _ argumentos: [String]) throws {
        // Escrever para um núcleo que morreu tem de dar erro, e não matar a casca.
        signal(SIGPIPE, SIG_IGN)
        processo.executableURL = executavel
        processo.arguments = argumentos
        processo.standardInput = entrada
        processo.standardOutput = saida
        try processo.run()

        let leitor = Thread { [self] in
            lerTudo()
            processo.waitUntilExit()
            aoFechar?(processo.terminationStatus)
        }
        leitor.name = "nucleo"
        leitor.start()
    }

    func enviar(_ tipo: Quadro, _ conteudo: Data) {
        fila.async { [self] in
            guard !fechado else { return }
            var q = Data(capacity: 5 + conteudo.count)
            q.append(tipo.rawValue)
            withUnsafeBytes(of: UInt32(conteudo.count).littleEndian) { q.append(contentsOf: $0) }
            q.append(conteudo)
            // O fim do processo quem avisa é a leitura; aqui basta parar.
            do { try entrada.fileHandleForWriting.write(contentsOf: q) } catch { fechado = true }
        }
    }

    func comando(_ cmd: String, _ campos: [String: Any] = [:]) {
        var c = campos
        c["cmd"] = cmd
        guard let q = try? JSONSerialization.data(withJSONObject: c) else { return }
        enviar(.comando, q)
    }

    func audio(_ faixa: Faixa, _ amostras: [Float]) {
        guard !amostras.isEmpty else { return }
        var q = Data(capacity: 1 + amostras.count * 4)
        q.append(faixa.rawValue)
        amostras.withUnsafeBytes { q.append(contentsOf: $0) }
        enviar(.audio, q)
    }

    /// Fechar a entrada é o pedido de saída: o núcleo encerra a gravação e
    /// termina. Quem chama espera o `aoFechar`.
    func fechar() {
        fila.async { [self] in
            fechado = true
            try? entrada.fileHandleForWriting.close()
        }
    }

    private func lerTudo() {
        let f = saida.fileHandleForReading.fileDescriptor
        while let cabeca = ler(f, 5) {
            let b = [UInt8](cabeca)
            let n = Int(b[1]) | Int(b[2]) << 8 | Int(b[3]) << 16 | Int(b[4]) << 24
            guard let conteudo = ler(f, n) else { return }
            if let tipo = Quadro(rawValue: b[0]) { aoReceber?(tipo, conteudo) }
        }
    }

    /// Pelo `read` do sistema, e não pelo FileHandle: o que ele devolve só sai da
    /// memória quando a thread acaba, e esta vive enquanto o app viver.
    private func ler(_ f: Int32, _ n: Int) -> Data? {
        var d = Data(count: n)
        var lidos = 0
        while lidos < n {
            let r = d.withUnsafeMutableBytes { read(f, $0.baseAddress! + lidos, n - lidos) }
            if r < 0 && errno == EINTR { continue }
            guard r > 0 else { return nil }
            lidos += r
        }
        return d
    }
}
