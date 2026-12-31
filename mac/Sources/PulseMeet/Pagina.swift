import AppKit
import WebKit

// A janela da interface: a mesma página do Windows, num WKWebView, servida pelo
// esquema pulsemeet://. Os arquivos da página vêm do núcleo (é ele que aplica o
// tema); os áudios e as imagens das gravações, direto do disco.

/// O que a página espera do WebView2, em cima do que o WebKit oferece.
private let adaptador = """
(() => {
  const ouvintes = [];
  let antes = [];
  const pm = window.webkit.messageHandlers;
  window.__pm = (data) => {
    if (antes) antes.push(data);
    else for (const f of ouvintes) f({ data });
  };
  window.chrome = { webview: {
    postMessage: (t) => pm.ponte.postMessage(t),
    addEventListener: (tipo, f) => {
      if (tipo !== "message") return;
      ouvintes.push(f);
      const fila = antes; antes = null;
      for (const data of fila ?? []) f({ data });
    },
  } };
  // O WebKit só copia dentro do próprio clique, e várias telas copiam depois de
  // esperar o núcleo. Quem copia é a casca.
  const texto = async (item, tipo) =>
    item.types.includes(tipo) ? (await item.getType(tipo)).text() : null;
  const copiar = {
    writeText: async (t) => { pm.copiar.postMessage({ texto: String(t) }); },
    write: async (itens) => {
      pm.copiar.postMessage({
        texto: await texto(itens[0], "text/plain"),
        html: await texto(itens[0], "text/html"),
      });
    },
  };
  Object.defineProperty(navigator, "clipboard", { value: copiar, configurable: true });
})();
"""

@MainActor
final class Pagina: NSObject, WKURLSchemeHandler, WKScriptMessageHandler, WKNavigationDelegate, WKUIDelegate {
    static let raiz = URL(string: "pulsemeet://app/")!

    var canal: Canal?
    var gravacoes: URL?
    var vozes: URL?
    private(set) var web: WKWebView!

    /// As tarefas que o WebKit ainda espera. Responder a uma que ele já
    /// cancelou lança exceção e derruba o app. Só na thread principal.
    private var tarefas: [UInt32: WKURLSchemeTask] = [:]
    private var proxima: UInt32 = 1
    private let disco = DispatchQueue(label: "pulsemeet.disco", qos: .userInitiated, attributes: .concurrent)

    override init() {
        super.init()
        let c = WKWebViewConfiguration()
        c.setURLSchemeHandler(self, forURLScheme: "pulsemeet")
        c.mediaTypesRequiringUserActionForPlayback = []
        c.userContentController.addUserScript(
            WKUserScript(source: adaptador, injectionTime: .atDocumentStart, forMainFrameOnly: true))
        c.userContentController.add(self, name: "ponte")
        c.userContentController.add(self, name: "copiar")
        web = WKWebView(frame: .zero, configuration: c)
        web.navigationDelegate = self
        web.uiDelegate = self
        web.allowsMagnification = false
        if #available(macOS 13.3, *) { web.isInspectable = true }
    }

    func carregar() { web.load(URLRequest(url: Self.raiz)) }

    func receber(_ json: Data) {
        guard let literal = try? JSONEncoder().encode(String(decoding: json, as: UTF8.self)) else { return }
        web.evaluateJavaScript("window.__pm && window.__pm(\(String(decoding: literal, as: UTF8.self))); 0",
                               completionHandler: nil)
    }

    func receber(_ r: Recurso) {
        let tamanho = String(r.bytes.count)
        entregar(r.id, Resposta(status: r.status, cabecalhos: [
            "Content-Type": r.tipo, "Content-Length": tamanho, "Cache-Control": "no-store",
        ], corpo: r.bytes))
    }

    // MARK: o esquema

    func webView(_ webView: WKWebView, start tarefa: WKURLSchemeTask) {
        let id = proxima
        proxima &+= 1
        tarefas[id] = tarefa
        // `path` já vem decodificado, que é o que o disco e o núcleo esperam.
        let caminho = tarefa.request.url?.path ?? "/"
        for (prefixo, pasta) in [("/_gravacoes/", gravacoes), ("/_vozes/", vozes)] where caminho.hasPrefix(prefixo) {
            let faixa = tarefa.request.value(forHTTPHeaderField: "Range")
            let relativo = String(caminho.dropFirst(prefixo.count))
            disco.async {
                let arquivo = pasta.flatMap { Arquivos.resolver($0, relativo) }
                let r = arquivo.map { Arquivos.responder($0, faixa: faixa) } ?? Arquivos.naoAchei
                DispatchQueue.main.async { self.entregar(id, r) }
            }
            return
        }
        guard let canal else { entregar(id, Arquivos.naoAchei); return }
        canal.comando("recurso", ["id": id, "caminho": caminho])
    }

    func webView(_ webView: WKWebView, stop tarefa: WKURLSchemeTask) {
        tarefas = tarefas.filter { $0.value !== tarefa }
    }

    private func entregar(_ id: UInt32, _ r: Resposta) {
        guard let t = tarefas.removeValue(forKey: id), let url = t.request.url,
              let h = HTTPURLResponse(url: url, statusCode: r.status, httpVersion: "HTTP/1.1",
                                      headerFields: r.cabecalhos) else { return }
        t.didReceive(h)
        t.didReceive(r.corpo)
        t.didFinish()
    }

    // MARK: o que a página manda

    func userContentController(_ c: WKUserContentController, didReceive m: WKScriptMessage) {
        if m.name == "ponte", let t = m.body as? String {
            canal?.enviar(.pagina, Data(t.utf8))
        } else if m.name == "copiar", let d = m.body as? [String: Any] {
            let p = NSPasteboard.general
            p.clearContents()
            if let h = d["html"] as? String { p.setString(h, forType: .html) }
            if let t = d["texto"] as? String { p.setString(t, forType: .string) }
        }
    }

    // MARK: navegação

    // A forma assíncrona: a do `decisionHandler` mudou de assinatura no SDK 15.
    func webView(_ webView: WKWebView, decidePolicyFor acao: WKNavigationAction) async -> WKNavigationActionPolicy {
        guard let url = acao.request.url, url.scheme != "pulsemeet" else { return .allow }
        abrirFora(url)
        return .cancel
    }

    func webView(_ webView: WKWebView, createWebViewWith c: WKWebViewConfiguration,
                 for acao: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
        if let url = acao.request.url { abrirFora(url) }
        return nil
    }

    private func abrirFora(_ url: URL) {
        if ["https", "http", "mailto"].contains(url.scheme ?? "") { NSWorkspace.shared.open(url) }
    }

    /// O processo da página morreu (falta de memória, por exemplo): a gravação
    /// não depende dela, então basta trazê-la de volta.
    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        tarefas.removeAll()
        carregar()
    }
}
