import Foundation

// A captura às vezes para sem avisar: do ScreenCaptureKit há relato disso depois
// de 10 a 15 minutos, sem erro nenhum (developer.apple.com/forums/thread/822439),
// e a voz dos outros sumiria da reunião. Uma captura viva entrega blocos mesmo em
// silêncio; a que fica sem entregar, quem a abriu reabre. Só Foundation, para se
// provar no Linux.

final class Vigia: @unchecked Sendable {
    private let limite: Double
    private let trava = NSLock()
    private var ultimo = DispatchTime.now()
    private var relogio: DispatchSourceTimer?

    init(limite: Double = 5) { self.limite = limite }

    private func comTrava<T>(_ f: () -> T) -> T {
        trava.lock()
        defer { trava.unlock() }
        return f()
    }

    func chegou() { comTrava { ultimo = .now() } }

    /// Chama `parou` a cada `limite` segundos sem bloco nenhum, até `parar()`.
    func comecar(_ parou: @escaping () -> Void) {
        let r = DispatchSource.makeTimerSource(queue: .global(qos: .utility))
        r.schedule(deadline: .now() + limite / 5, repeating: limite / 5)
        r.setEventHandler { [self] in
            let calada = comTrava { () -> Bool in
                guard DispatchTime.now() > ultimo + limite else { return false }
                ultimo = .now()
                return true
            }
            if calada { parou() }
        }
        chegou()
        trocar(r)
        r.resume()
    }

    func parar() { trocar(nil) }

    private func trocar(_ novo: DispatchSourceTimer?) {
        comTrava {
            relogio?.cancel()
            relogio = novo
        }
    }
}
