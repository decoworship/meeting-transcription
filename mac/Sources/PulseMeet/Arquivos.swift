import Foundation

// Os áudios e as imagens que a página pede, direto do disco e com Range — que é
// o que faz "pular para 12:34" funcionar num WAV de 200 MB. Só Foundation, como
// o Canal.swift, para se provar no Linux.

struct Resposta {
    var status: Int
    var cabecalhos: [String: String]
    var corpo: Data
}

enum Arquivos {
    /// O WebKit pede "do byte N em diante" e continua de onde a resposta parou;
    /// mandar o arquivo inteiro a cada pulo encheria os 8 GB à toa.
    static let maximoPorFaixa = 1024 * 1024

    /// O arquivo, se ele existir e estiver mesmo dentro da pasta.
    static func resolver(_ raiz: URL, _ relativo: String) -> URL? {
        let base = raiz.resolvingSymlinksInPath().path
        let alvo = raiz.appendingPathComponent(relativo).standardizedFileURL.resolvingSymlinksInPath()
        guard alvo.path.hasPrefix(base.hasSuffix("/") ? base : base + "/") else { return nil }
        var pasta: ObjCBool = false
        guard FileManager.default.fileExists(atPath: alvo.path, isDirectory: &pasta), !pasta.boolValue
        else { return nil }
        return alvo
    }

    static func responder(_ arquivo: URL, faixa: String?) -> Resposta {
        guard let f = try? FileHandle(forReadingFrom: arquivo), let fim = try? f.seekToEnd() else {
            return naoAchei
        }
        defer { try? f.close() }
        let total = Int(fim)
        var cab = ["Content-Type": tipo(arquivo), "Accept-Ranges": "bytes", "Cache-Control": "no-store"]

        guard let faixa else {
            // Mapeado, e não lido: só ocupa memória o que for de fato consumido.
            let d = (try? Data(contentsOf: arquivo, options: .mappedIfSafe)) ?? Data()
            cab["Content-Length"] = String(d.count)
            return Resposta(status: 200, cabecalhos: cab, corpo: d)
        }
        guard let (inicio, ultimo) = intervalo(faixa, total) else {
            cab["Content-Range"] = "bytes */\(total)"
            return Resposta(status: 416, cabecalhos: cab, corpo: Data())
        }
        try? f.seek(toOffset: UInt64(inicio))
        let d = (try? f.read(upToCount: ultimo - inicio + 1)) ?? Data()
        cab["Content-Length"] = String(d.count)
        cab["Content-Range"] = "bytes \(inicio)-\(inicio + d.count - 1)/\(total)"
        return Resposta(status: 206, cabecalhos: cab, corpo: d)
    }

    static let naoAchei = Resposta(
        status: 404, cabecalhos: ["Content-Type": "text/plain", "Content-Length": "0"], corpo: Data())

    /// "bytes=a-b", "bytes=a-" e "bytes=-n"; nil quando não dá para atender.
    static func intervalo(_ faixa: String, _ total: Int) -> (Int, Int)? {
        guard total > 0, faixa.hasPrefix("bytes="), !faixa.contains(",") else { return nil }
        let p = faixa.dropFirst(6).split(separator: "-", maxSplits: 1, omittingEmptySubsequences: false)
        guard p.count == 2 else { return nil }
        var inicio: Int
        var ultimo = total - 1
        if p[0].isEmpty {
            guard let n = Int(p[1]), n > 0 else { return nil }
            inicio = max(0, total - n)
        } else {
            guard let a = Int(p[0]), a >= 0 else { return nil }
            inicio = a
            if !p[1].isEmpty {
                guard let b = Int(p[1]) else { return nil }
                ultimo = min(b, total - 1)
            }
        }
        guard inicio <= ultimo else { return nil }
        return (inicio, min(ultimo, inicio + maximoPorFaixa - 1))
    }

    static func tipo(_ a: URL) -> String {
        switch a.pathExtension.lowercased() {
        case "wav": return "audio/wav"
        case "mp3": return "audio/mpeg"
        case "m4a": return "audio/mp4"
        case "mp4": return "video/mp4"
        case "png": return "image/png"
        case "jpg", "jpeg": return "image/jpeg"
        case "webp": return "image/webp"
        case "gif": return "image/gif"
        default: return "application/octet-stream"
        }
    }
}
