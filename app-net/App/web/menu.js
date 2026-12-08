// O "⋯": um botão que abre uma coluna de ações. Serve ao que é da tela inteira
// e não cabe como botão fixo — apagar, exportar, mudar o vínculo —, para que a
// barra não vire uma fileira de coisas a um clique errado de distância.

import { popover } from "/popover.js";

/**
 * @param rotulo o `aria-label` do botão ("Mais ações da reunião").
 * @param itens `{ rotulo, acao, perigo? }`, ou `"-"` para um filete. Clicar num
 *   item fecha o menu e só então chama a ação: ela pode abrir uma confirmação
 *   ou levar o foco para outro lugar, e o foco devolvido ao ⋯ viria depois.
 */
export function menuDeAcoes(rotulo, itens) {
  const gatilho = document.createElement("button");
  gatilho.type = "button";
  gatilho.className = "aa-btn aa-btn-texto menu-acoes__gatilho";
  gatilho.setAttribute("aria-label", rotulo);
  gatilho.textContent = "⋯";
  const { ancora } = popover(gatilho, rotulo, (fechar) => {
    const coluna = document.createElement("div");
    coluna.className = "menu-acoes";
    let primeiro = null;
    for (const item of itens) {
      if (item === "-") {
        const f = document.createElement("hr");
        f.className = "menu-acoes__filete";
        coluna.append(f);
        continue;
      }
      const b = document.createElement("button");
      b.type = "button";
      b.className = "menu-acoes__item" + (item.perigo ? " menu-acoes__perigo" : "");
      b.textContent = item.rotulo;
      b.addEventListener("click", () => { fechar(); item.acao(); });
      coluna.append(b);
      primeiro ??= b;
    }
    return { raiz: coluna, focar: () => primeiro?.focus() };
  });
  return ancora;
}
