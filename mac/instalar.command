#!/bin/bash
# Compila a casca neste Mac, monta o PulseMeet.app e instala.
#
# Compilar aqui, e não antes, é o que dispensa a conta paga de desenvolvedor da
# Apple: um app pronto e não autenticado, baixado da internet, o macOS bloqueia;
# um montado na própria máquina, não.
#
# Pode ser rodado de novo para atualizar. Gravações, ajustes e modelos baixados
# não são tocados.
#
#   PULSEMEET_ASSINATURA="Nome do certificado"  assina com um certificado das
#       Chaves, e aí as permissões sobrevivem às atualizações.
#   PULSEMEET_SO_MONTAR=1  monta em ./PulseMeet.app e para.

set -euo pipefail
cd "$(dirname "$0")"
AQUI="$PWD"
IDENTIDADE="decoworship.PulseMeet"
APOIO="$HOME/Library/Application Support/PulseMeet"

parar() { printf '\n%s\n\n' "$1" >&2; exit 1; }

[[ "$(uname -s)" == Darwin && "$(uname -m)" == arm64 ]] || parar "O PulseMeet para Mac precisa de um Mac com chip Apple (M1 ou mais novo)."
# 13.4 é o que o onnxruntime declara; o llama.cpp pede 13.3.
MACOS="$(sw_vers -productVersion)"
[[ "$(printf '13.4\n%s\n' "$MACOS" | sort -V | sed -n 1p)" == 13.4 ]] \
  || parar "Precisa do macOS 13.4 (Ventura) ou mais novo, e este Mac está no $MACOS."

if ! xcrun --find swiftc >/dev/null 2>&1; then
  xcode-select --install 2>/dev/null || true
  parar "Falta o compilador da Apple (é grátis). Aceite a janela que o macOS acabou de abrir,
espere terminar, e rode este instalador de novo."
fi

if [[ -z "${PULSEMEET_SO_MONTAR:-}" ]] && pgrep -x PulseMeet >/dev/null; then
  parar "O PulseMeet está aberto. Saia por ele (menu PulseMeet, Sair) e rode de novo:
pode haver uma gravação em andamento."
fi

xattr -dr com.apple.quarantine "$AQUI" 2>/dev/null || true

echo "==> compilando a janela"
APP="$AQUI/PulseMeet.app"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources/nucleo"
xcrun swiftc -O -suppress-warnings -swift-version 5 -target arm64-apple-macos13.0 \
  -o "$APP/Contents/MacOS/PulseMeet" "$AQUI"/Sources/PulseMeet/*.swift
cp "$AQUI/Info.plist" "$APP/Contents/Info.plist"
cp "$AQUI/PulseMeet.icns" "$APP/Contents/Resources/"
cp "$AQUI/nucleo/PulseMeetNucleo" "$APP/Contents/Resources/nucleo/"
chmod +x "$APP/Contents/Resources/nucleo/PulseMeetNucleo"

echo "==> assinando"
ASSINATURA="${PULSEMEET_ASSINATURA:--}"
codesign --force -s "$ASSINATURA" "$APP/Contents/Resources/nucleo/PulseMeetNucleo"
codesign --force -s "$ASSINATURA" "$APP"
codesign --verify --strict "$APP"

[[ -n "${PULSEMEET_SO_MONTAR:-}" ]] && { echo "montado em $APP"; exit 0; }

echo "==> instalando os motores"
mkdir -p "$APOIO/motores"
# Só o que este pacote traz é trocado. O modelo de ata e os de transcrição, que
# o app baixa para cá, ficam.
rsync -a --delete "$AQUI/motores/python/" "$APOIO/motores/python/"
rsync -a --delete "$AQUI/motores/diarizacao/" "$APOIO/motores/diarizacao/"
for m in asr legenda modelos ocr; do rsync -a "$AQUI/motores/$m/" "$APOIO/motores/$m/"; done
rsync -a --delete "$AQUI/extensao-meet/" "$APOIO/extensao-meet/"

echo "==> conferindo os motores neste Mac (na primeira vez, prepara a placa de vídeo)"
# Eles avisam muito ao abrir, e nada disso é defeito: só interessa se falharem.
"$APOIO/motores/python/bin/python3" - 2>"$AQUI/motores.log" <<'PY' \
  || { cat "$AQUI/motores.log" >&2; parar "Os motores não abriram neste Mac. O motivo está acima."; }
import ctranslate2, cv2, faster_whisper, onnxruntime, pyannote.pipeline, scipy, sklearn
import transcribe_cpp
print("    motores: ok, onnxruntime", onnxruntime.__version__)
PY

echo "==> instalando o app"
DESTINO=/Applications
[[ -w "$DESTINO" ]] || { DESTINO="$HOME/Applications"; mkdir -p "$DESTINO"; }
rm -rf "$DESTINO/PulseMeet.app"
ditto "$APP" "$DESTINO/PulseMeet.app"
rm -rf "$APP"

# Sem certificado, cada compilação é outro app para o macOS: a permissão antiga
# continua marcada nos Ajustes e não vale mais. Zerada, ele pergunta de novo.
if [[ "$ASSINATURA" == - ]]; then
  tccutil reset ScreenCapture "$IDENTIDADE" >/dev/null 2>&1 || true
  tccutil reset Microphone "$IDENTIDADE" >/dev/null 2>&1 || true
fi

open "$DESTINO/PulseMeet.app"
cat <<FIM

Pronto: $DESTINO/PulseMeet.app

O macOS vai pedir duas permissões: Microfone, e Gravação de Tela e Áudio do
Sistema (é por ela que passa a voz dos outros). Depois de liberar a segunda,
saia do PulseMeet e abra de novo.
FIM
