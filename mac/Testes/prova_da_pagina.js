// O que só a página do app, dentro do WebKit do Mac, pode provar. É o corpo de
// uma função assíncrona que o prova_da_pagina.swift roda na revisão de uma
// gravação de 10 minutos; devolve as linhas do que conferiu, ou lança.
const linhas = [];
const espera = (ms) => new Promise((r) => setTimeout(r, ms));
const ate = async (que, f, ms = 15000) => {
  for (const fim = Date.now() + ms; Date.now() < fim; await espera(50)) {
    const v = f();
    if (v) return v;
  }
  throw new Error(`não aconteceu: ${que}${audio?.error ? ` (áudio: ${audio.error.message || audio.error.code})` : ""}`);
};
const audio = document.getElementById("audio");

// Ouvir a partir de um trecho, que é o clique que a revisão existe para dar.
const trecho = await ate("o trecho dos 5 minutos na revisão",
  () => [...document.querySelectorAll(".trecho")].find((e) => e.textContent.includes("trecho do meio")));
trecho.click();
await ate("o áudio tocar aos 5 minutos", () => !audio.paused && audio.currentTime > 300.3);
if (audio.currentTime > 306) throw new Error(`tocou de ${audio.currentTime}, e não de 300`);
if (Math.abs(audio.duration - 600) > 1) throw new Error(`duração de ${audio.duration}, e não 600`);
linhas.push(`clicar num trecho toca dali: ${audio.currentTime.toFixed(1)} s de ${audio.duration.toFixed(0)}`);

// Pular com ele tocando, para a frente e de volta.
for (const s of [590, 12]) {
  audio.currentTime = s;
  await ate(`seguir tocando dos ${s} s`, () => !audio.seeking && audio.currentTime > s + 0.3 && audio.currentTime < s + 6);
}
linhas.push("pular para o fim e de volta segue tocando");

document.querySelector('[data-acao="tocar"]').click();
await ate("pausar pelo botão", () => audio.paused);
linhas.push("o botão do pé pausa");

const foto = new Image();
foto.src = `/_gravacoes/${encodeURIComponent("2026-12-30_10-00-00")}/capturas/${encodeURIComponent("tela às 5.png")}`;
await foto.decode();
linhas.push(`imagem da reunião: ${foto.naturalWidth}×${foto.naturalHeight}`);

await navigator.clipboard.writeText("copiado pela prova");
return linhas;
