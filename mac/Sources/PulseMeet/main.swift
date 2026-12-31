import AppKit

MainActor.assumeIsolated {
    let app = NSApplication.shared
    let aplicativo = Aplicativo()
    app.delegate = aplicativo
    app.setActivationPolicy(.regular)
    // `delegate` é fraco: a referência tem de viver tanto quanto o laço.
    withExtendedLifetime(aplicativo) { app.run() }
}
