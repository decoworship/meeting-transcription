// O editor de "Cliente › Projeto": um botão que abre um popover com os dois
// campos e o "Usar". Mora aqui porque tem dois donos — o Gravador (no herói e
// na faixa) e a reunião aberta (o chip do subtítulo) — e os dois precisam do
// mesmo comportamento, não de duas cópias que divergem.

import { popover } from "/popover.js";
import { campoComSugestoes } from "/pecas.js";

/** "Cliente › Projeto", ou "Sem cliente" quando não há vínculo. */
export const rotuloDoVinculo = (v) =>
  v?.cliente ? [v.cliente, v.projeto].filter(Boolean).join(" › ") : "Sem cliente";

const el = (tag, classe) => {
  const e = document.createElement(tag);
  if (classe) e.className = classe;
  return e;
};

/**
 * @param o.id quem é o dono, para os ids dos campos e o `data-lugar`.
 * @param o.classe a classe do botão; o formulário e o texto derivam da
 *   primeira palavra (`grav-vinculo` → `grav-vinculo__form`).
 * @param o.atual `() => {cliente, projeto} | null`, lido a cada abertura.
 * @param o.clientes `() => { cliente: [projetos] }`, lido a cada abertura.
 * @param o.aoSalvar `(v) => void`, chamado ao "Usar".
 * @returns `{ raiz, texto }` — a âncora que se põe na tela e o nó do rótulo,
 *   que quem usa preenche com `rotuloDoVinculo`.
 */
export function editorDeVinculo({ id, classe, atual, clientes, aoSalvar }) {
  const base = classe.split(" ")[0];
  const gatilho = el("button", classe);
  gatilho.type = "button";
  gatilho.dataset.lugar = id;
  const texto = el("span", `${base}__texto`);
  gatilho.append(texto);
  const { ancora } = popover(gatilho, "Cliente e projeto", (fechar) => {
    const agora = atual();
    const lista = clientes();
    const form = el("form", `${base}__form`);
    const cCliente = campoComSugestoes("Cliente", `grav-${id}-cliente`, Object.keys(lista), agora?.cliente ?? "");
    const cProjeto = campoComSugestoes("Projeto", `grav-${id}-projeto`, lista[agora?.cliente] ?? [], agora?.projeto ?? "");
    const salvar = el("button", "aa-btn aa-btn-primario aa-btn--pequeno");
    salvar.textContent = "Usar";
    salvar.type = "submit";
    form.append(cCliente, cProjeto, salvar);
    form.addEventListener("submit", (e) => {
      e.preventDefault();
      aoSalvar({
        cliente: cCliente.querySelector("input").value.trim(),
        projeto: cProjeto.querySelector("input").value.trim(),
      });
      fechar();
    });
    return { raiz: form, focar: () => cCliente.querySelector("input").focus() };
  });
  return { raiz: ancora, texto };
}
