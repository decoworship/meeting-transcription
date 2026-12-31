import AppKit
import AVFoundation
import UserNotifications

// A casca do PulseMeet no Mac: janela, barra de menus, permissões e áudio.
// O gravador, a transcrição e a ata são o núcleo em C#, um processo filho.
//
// Fechar a janela esconde; sair é pelo menu, e com gravação aberta pergunta.

@MainActor
final class Aplicativo: NSObject, NSApplicationDelegate, NSWindowDelegate, NSMenuDelegate,
                        UNUserNotificationCenterDelegate {
    private var janela: NSWindow!
    private let pagina = Pagina()
    private var item: NSStatusItem!
    private var canal: Canal?
    private var microfone: Microfone?
    private var sistema: AudioDoSistema?
    private var acordado: NSObjectProtocol?

    private var gravando = false
    private var mudo = false
    private var status = "Abrindo…"
    private var icone = ""
    private var titulo: String?
    private var pasta: String?
    private var saindo = false

    // MARK: começo e fim

    func applicationDidFinishLaunching(_ n: Notification) {
        NSApp.mainMenu = menuPrincipal()
        montarJanela()
        montarBarra()
        let avisos = UNUserNotificationCenter.current()
        avisos.delegate = self
        avisos.requestAuthorization(options: [.alert, .sound]) { _, _ in }
        abrirNucleo()

        let c = NotificationCenter.default
        for nome in [Aviso.microfoneEntrou, Aviso.microfoneSaiu] {
            c.addObserver(self, selector: #selector(mudaramOsAparelhos), name: nome, object: nil)
        }
        pedirPermissoes()
    }

    private func abrirNucleo() {
        let c = Canal()
        c.aoReceber = { [weak self] tipo, q in
            DispatchQueue.main.async { MainActor.assumeIsolated { self?.chegou(tipo, q) } }
        }
        c.aoFechar = { [weak self] codigo in
            DispatchQueue.main.async { MainActor.assumeIsolated { self?.nucleoFechou(codigo) } }
        }
        // As faixas falam com o canal sem passar pela thread principal, que a
        // interface pode ocupar.
        microfone = Microfone(entregar: { [weak c] in c?.audio(.mic, $0) },
                              falhar: { [weak c] in c?.falhou(.mic, $0) })
        sistema = AudioDoSistema(entregar: { [weak c] in c?.audio(.sistema, $0) },
                                 falhar: { [weak c] in c?.falhou(.sistema, $0) })
        do {
            let nucleo = Bundle.main.resourceURL!.appendingPathComponent("nucleo/PulseMeetNucleo")
            // --web e --gravacoes seguem para o núcleo, como no Windows.
            try c.abrir(nucleo, Array(CommandLine.arguments.dropFirst()))
            canal = c
            pagina.canal = c
        } catch {
            avisar("O PulseMeet não conseguiu abrir", error.localizedDescription)
            saindo = true
            NSApp.terminate(nil)
        }
    }

    private func nucleoFechou(_ codigo: Int32) {
        pararCaptura()
        canal = nil
        pagina.canal = nil
        if saindo { NSApp.reply(toApplicationShouldTerminate: true); return }

        gravando = false
        status = "Parado por um erro"
        atualizarBarra()
        let a = NSAlert()
        a.alertStyle = .critical
        a.messageText = "O PulseMeet parou de responder"
        a.informativeText = "O que já tinha sido gravado está na pasta das gravações. "
            + "O motivo está no registro.log (código \(codigo))."
        a.addButton(withTitle: "Abrir de novo")
        a.addButton(withTitle: "Sair")
        if a.runModal() == .alertFirstButtonReturn { abrirNucleo() } else { NSApp.terminate(nil) }
    }

    func applicationShouldTerminate(_ app: NSApplication) -> NSApplication.TerminateReply {
        guard let canal else { return .terminateNow }
        if gravando {
            let a = NSAlert()
            a.messageText = "Há uma gravação em andamento"
            a.informativeText = "Sair encerra e salva a gravação."
            a.addButton(withTitle: "Continuar gravando")
            a.addButton(withTitle: "Encerrar e sair")
            NSApp.activate(ignoringOtherApps: true)
            if a.runModal() == .alertFirstButtonReturn { return .terminateCancel }
        }
        saindo = true
        pararCaptura()
        canal.fechar()   // o núcleo fecha a gravação; nucleoFechou responde
        return .terminateLater
    }

    func applicationShouldTerminateAfterLastWindowClosed(_ s: NSApplication) -> Bool { false }

    func applicationShouldHandleReopen(_ s: NSApplication, hasVisibleWindows v: Bool) -> Bool {
        abrirJanela()
        return true
    }

    // MARK: o que o núcleo manda

    private func chegou(_ tipo: Quadro, _ q: Data) {
        switch tipo {
        case .pagina: pagina.receber(q)
        case .recurso: if let r = Recurso(q) { pagina.receber(r) }
        case .comando:
            if let c = (try? JSONSerialization.jsonObject(with: q)) as? [String: Any] { comando(c) }
        case .audio: break
        }
    }

    private func comando(_ c: [String: Any]) {
        switch c["cmd"] as? String {
        case "pronto":
            pagina.gravacoes = (c["gravacoes"] as? String).map { URL(fileURLWithPath: $0) }
            pagina.vozes = (c["vozes"] as? String).map { URL(fileURLWithPath: $0) }
            mudaramOsAparelhos()
            canal?.comando("visivel", ["valor": janela.isVisible])
            pagina.carregar()

        case "estado":
            gravando = c["gravando"] as? Bool ?? false
            mudo = c["mudo"] as? Bool ?? false
            status = c["status"] as? String ?? ""
            titulo = c["titulo"] as? String
            pasta = c["pasta"] as? String
            atualizarBarra(c["cor"] as? String ?? "cinza")

        case "notificar": notificar(c["texto"] as? String ?? "")

        case "capturar":
            // Dormir no meio da reunião cortaria a gravação, e com a tela
            // apagada o macOS não entrega o som do sistema.
            acordado = ProcessInfo.processInfo.beginActivity(
                options: [.userInitiated, .idleSystemSleepDisabled, .idleDisplaySleepDisabled],
                reason: "Gravando uma reunião")
            microfone?.iniciar(c["mic"] as? String)
            sistema?.iniciar()

        case "parar-captura": pararCaptura()
        case "print": tirarPrint()
        case "escolher-pasta": escolherPasta(c["inicial"] as? String, c["titulo"] as? String)
        default: break
        }
    }

    private func pararCaptura() {
        microfone?.parar()
        sistema?.parar()
        if let acordado { ProcessInfo.processInfo.endActivity(acordado) }
        acordado = nil
    }

    @objc private func mudaramOsAparelhos() {
        canal?.comando("dispositivos", ["entradas": Microfone.listar()])
    }

    private func escolherPasta(_ inicial: String?, _ titulo: String?) {
        let p = NSOpenPanel()
        p.canChooseDirectories = true
        p.canChooseFiles = false
        p.canCreateDirectories = true
        p.message = titulo ?? ""
        p.prompt = "Escolher"
        if let inicial { p.directoryURL = URL(fileURLWithPath: inicial) }
        p.beginSheetModal(for: janela) { [weak self] r in
            let escolhida = r == .OK ? p.url?.path : nil
            self?.canal?.comando("pasta-escolhida", escolhida.map { ["caminho": $0] } ?? [:])
        }
    }

    private func notificar(_ texto: String) {
        let n = UNMutableNotificationContent()
        n.title = "PulseMeet"
        n.body = texto
        UNUserNotificationCenter.current().add(
            UNNotificationRequest(identifier: UUID().uuidString, content: n, trigger: nil))
    }

    nonisolated func userNotificationCenter(
        _ c: UNUserNotificationCenter, willPresent n: UNNotification,
        withCompletionHandler f: @escaping (UNNotificationPresentationOptions) -> Void) { f([.banner]) }

    nonisolated func userNotificationCenter(
        _ c: UNUserNotificationCenter, didReceive r: UNNotificationResponse,
        withCompletionHandler f: @escaping () -> Void) {
        DispatchQueue.main.async { MainActor.assumeIsolated { self.abrirJanela() } }
        f()
    }

    // MARK: print

    /// A tela em que está o ponteiro, sem a nossa janela na frente.
    private func tirarPrint() {
        let naFrente = NSApp.isActive && janela.isVisible
        if naFrente { janela.orderOut(nil) }
        DispatchQueue.main.asyncAfter(deadline: .now() + (naFrente ? 0.35 : 0)) {
            MainActor.assumeIsolated { self.fotografar { if naFrente { self.janela.makeKeyAndOrderFront(nil) } } }
        }
    }

    private func fotografar(depois: @escaping @MainActor () -> Void) {
        let ponteiro = NSEvent.mouseLocation
        let telas = NSScreen.screens
        let tela = (telas.first { NSMouseInRect(ponteiro, $0.frame, false) } ?? telas.first)?.frame ?? .zero
        // O AppKit mede de baixo para cima; o screencapture, de cima para baixo.
        let topo = (telas.first?.frame.maxY ?? 0) - tela.maxY
        let arquivo = FileManager.default.temporaryDirectory
            .appendingPathComponent("pulsemeet-\(UUID().uuidString).png")
        let p = Process()
        p.executableURL = URL(fileURLWithPath: "/usr/sbin/screencapture")
        p.arguments = ["-x", "-R\(Int(tela.minX)),\(Int(topo)),\(Int(tela.width)),\(Int(tela.height))", arquivo.path]
        p.terminationHandler = { _ in
            DispatchQueue.main.async {
                MainActor.assumeIsolated {
                    depois()
                    let saiu = FileManager.default.fileExists(atPath: arquivo.path)
                    self.canal?.comando("print-pronto", saiu
                        ? ["arquivo": arquivo.path] : ["erro": "o macOS não deixou fotografar a tela"])
                }
            }
        }
        do { try p.run() } catch {
            depois()
            canal?.comando("print-pronto", ["erro": error.localizedDescription])
        }
    }

    // MARK: permissões

    /// Pedidas ao abrir, e não no primeiro clique em gravar: a da gravação de
    /// tela só vale depois de reabrir o app, e a reunião já teria começado.
    ///
    /// Do macOS 15 em diante há mais um aviso ("bypass the system private window
    /// picker"), que volta de tempos em tempos quando uma captura começa. Uma de
    /// dois segundos, que ninguém ouve, o traz para a abertura.
    private func pedirPermissoes() {
        AVCaptureDevice.requestAccess(for: .audio) { _ in
            DispatchQueue.main.async {
                guard CGPreflightScreenCaptureAccess() else { CGRequestScreenCaptureAccess(); return }
                guard #available(macOS 15, *) else { return }
                let ensaio = AudioDoSistema(entregar: { _ in }, falhar: { _ in })
                ensaio.iniciar()
                DispatchQueue.main.asyncAfter(deadline: .now() + 2) { ensaio.parar() }
            }
        }
    }

    // MARK: janela

    private func montarJanela() {
        janela = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1200, height: 800),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable],
                          backing: .buffered, defer: false)
        janela.title = "PulseMeet"
        janela.contentMinSize = NSSize(width: 900, height: 600)
        janela.isReleasedWhenClosed = false
        janela.delegate = self
        janela.contentView = pagina.web
        janela.center()
        janela.setFrameAutosaveName("principal")
        abrirJanela()
    }

    @objc private func abrirJanela() {
        NSApp.activate(ignoringOtherApps: true)
        janela.makeKeyAndOrderFront(nil)
        canal?.comando("visivel", ["valor": true])
    }

    func windowShouldClose(_ s: NSWindow) -> Bool {
        janela.orderOut(nil)
        canal?.comando("visivel", ["valor": false])
        return false
    }

    func windowDidBecomeKey(_ n: Notification) { canal?.comando("ativada") }
    func windowDidMiniaturize(_ n: Notification) { canal?.comando("visivel", ["valor": false]) }
    func windowDidDeminiaturize(_ n: Notification) { canal?.comando("visivel", ["valor": true]) }

    private func avisar(_ t: String, _ corpo: String) {
        let a = NSAlert()
        a.messageText = t
        a.informativeText = corpo
        a.runModal()
    }

    // MARK: barra de menus

    private func montarBarra() {
        item = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        let m = NSMenu()
        m.delegate = self
        item.menu = m
        atualizarBarra()
    }

    private func atualizarBarra(_ cor: String = "cinza") {
        item.button?.toolTip = "PulseMeet: \(status)"
        item.button?.setAccessibilityLabel("PulseMeet: \(status)")
        // Gravando, isto roda a cada segundo, e quase sempre só o relógio mudou.
        let simbolo = !gravando ? "waveform" : mudo ? "mic.slash.fill" : "record.circle.fill"
        guard icone != simbolo + cor else { return }
        icone = simbolo + cor
        let img = NSImage(systemSymbolName: simbolo, accessibilityDescription: nil)
        let cores: [String: NSColor] = [
            "vermelho": .systemRed, "laranja": .systemOrange, "amarelo": .systemYellow,
        ]
        if let tinta = cores[cor] {
            item.button?.image = img?.withSymbolConfiguration(.init(paletteColors: [tinta]))
        } else {
            img?.isTemplate = true
            item.button?.image = img
        }
    }

    /// Montado ao abrir, com o estado daquele instante.
    func menuNeedsUpdate(_ m: NSMenu) {
        m.removeAllItems()
        for t in [titulo, status].compactMap({ $0 }) where !t.isEmpty {
            m.addItem(withTitle: t, action: nil, keyEquivalent: "")
        }
        m.addItem(.separator())
        func por(_ t: String, _ a: Selector) { m.addItem(withTitle: t, action: a, keyEquivalent: "").target = self }
        if gravando {
            por(mudo ? "Reativar o microfone" : "Silenciar o microfone", #selector(clicar))
            por("Encerrar a gravação", #selector(pararGravacao))
        } else {
            por("Gravar", #selector(clicar))
        }
        m.addItem(.separator())
        por("Abrir o PulseMeet", #selector(abrirJanela))
        por("Mostrar a pasta no Finder", #selector(mostrarPasta))
        m.addItem(.separator())
        m.addItem(withTitle: "Sair", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "")
    }

    @objc private func clicar() { canal?.comando("clicar") }
    @objc private func pararGravacao() { canal?.comando("parar") }
    @objc private func mostrarPasta() {
        if let pasta { NSWorkspace.shared.open(URL(fileURLWithPath: pasta)) }
    }

    /// Sem o menu Editar, ⌘C e ⌘V não chegam à página.
    private func menuPrincipal() -> NSMenu {
        let barra = NSMenu()
        func menu(_ titulo: String, _ itens: [(String, Selector, String)?]) {
            let m = NSMenu(title: titulo)
            for i in itens {
                if let i { m.addItem(withTitle: i.0, action: i.1, keyEquivalent: i.2) } else { m.addItem(.separator()) }
            }
            let topo = NSMenuItem()
            topo.submenu = m
            barra.addItem(topo)
        }
        menu("PulseMeet", [
            ("Sobre o PulseMeet", #selector(NSApplication.orderFrontStandardAboutPanel(_:)), ""), nil,
            ("Ocultar o PulseMeet", #selector(NSApplication.hide(_:)), "h"), nil,
            ("Sair do PulseMeet", #selector(NSApplication.terminate(_:)), "q"),
        ])
        menu("Editar", [
            ("Desfazer", Selector(("undo:")), "z"), ("Refazer", Selector(("redo:")), "Z"), nil,
            ("Recortar", #selector(NSText.cut(_:)), "x"), ("Copiar", #selector(NSText.copy(_:)), "c"),
            ("Colar", #selector(NSText.paste(_:)), "v"),
            ("Selecionar Tudo", #selector(NSText.selectAll(_:)), "a"),
        ])
        menu("Janela", [
            ("Minimizar", #selector(NSWindow.performMiniaturize(_:)), "m"),
            ("Fechar", #selector(NSWindow.performClose(_:)), "w"),
        ])
        return barra
    }
}

private extension Canal {
    func falhou(_ f: Faixa, _ motivo: String) { comando("captura-falhou", ["faixa": f.nome, "motivo": motivo]) }
}
