// Em que casca esta página está rodando.
//
// No Windows é o WebView2, que mapeia as pastas de áudio em hosts próprios. No
// Mac é o WKWebView (mac/), que serve tudo pelo mesmo esquema, `pulsemeet://`,
// sob dois caminhos reservados — e por isso a CSP os alcança com 'self'.

/** Verdadeiro na casca do Mac. */
export const MAC = globalThis.location?.protocol === "pulsemeet:";

/** De onde vêm os áudios e as imagens das gravações, sem a barra do fim. */
export const GRAVACOES = MAC ? "/_gravacoes" : "https://gravacoes.local";

/** De onde vêm os trechos de voz. */
export const VOZES = MAC ? "/_vozes" : "https://vozes.local";

/** O sistema, como se diz numa frase: "Padrão do …". */
export const SISTEMA = MAC ? "macOS" : "Windows";

/** O atalho de colar, como o teclado o mostra. */
export const COLAR = MAC ? "⌘V" : "Ctrl+V";
