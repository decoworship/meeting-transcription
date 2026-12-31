#!/usr/bin/env bash
# Monta o pacote do Mac, no Linux/WSL ou no próprio Mac.
#
# Tudo vai pronto menos a casca em Swift, que o mac/instalar.command compila lá:
# só um Mac tem o SDK do macOS. Ver docs/MAC.md.
#
# Roda também no bash 3.2 e nas ferramentas BSD do macOS, porque o
# mac/instalar_do_github.sh o chama: sem `grep -P`, `stat -c` nem `sha256sum`.
#
#   tools/empacotar_mac.sh [pasta dos modelos já empacotados]
#
# Os modelos de diarização e de OCR são os mesmos do Windows, e vêm da
# instalação oficial. Ela só é LIDA.
set -euo pipefail

RAIZ="$(cd "$(dirname "$0")/.." && pwd)"
MODELOS="${1:-/mnt/c/Users/andre/AppData/Local/Programs/MeetingApp/motores}"
SEGREDO="/mnt/c/Users/andre/.meeting-recorder/google_client_secret.json"
[[ -f "$SEGREDO" ]] || SEGREDO="$HOME/.meeting-recorder/google_client_secret.json"
export PATH="$HOME/.dotnet:$PATH"

PYTHON_URL="https://github.com/astral-sh/python-build-standalone/releases/download/20261215/cpython-3.12.16%2B20261215-aarch64-apple-darwin-install_only_stripped.tar.gz"
PYTHON_SHA="608715a9847420a9928bdf8d2fb8138b85fdd688880a5f957c25513160597255"

VERSAO="$(sed -n 's:.*<Version>\([^<]*\)</Version>.*:\1:p' "$RAIZ/app-net/Directory.Build.props")"
KIT="$RAIZ/dist/mac/PulseMeet-$VERSAO-mac"
CACHE="$RAIZ/dist/mac/cache"
sha() { if command -v sha256sum >/dev/null; then sha256sum "$1"; else shasum -a 256 "$1"; fi | cut -d" " -f1; }
reprovar() { echo "ERRO: $1" >&2; exit 1; }

rm -rf "$KIT"
mkdir -p "$KIT/motores" "$CACHE"

[[ -f "$SEGREDO" ]] || echo "AVISO: sem $SEGREDO, o app sai sem o Google Calendar" >&2
SITE="$KIT/motores/python/lib/python3.12/site-packages"

nucleo() {
  dotnet publish "$RAIZ/app-net/AppMac/MeetingApp.Mac.csproj" -c Release -r osx-arm64 \
    --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=true \
    -p:SegredoDoGoogle="$SEGREDO" -o "$RAIZ/dist/mac/nucleo" --nologo -v q
  mkdir -p "$KIT/nucleo"
  cp "$RAIZ/dist/mac/nucleo/PulseMeetNucleo" "$KIT/nucleo/"
}

python_do_mac() {
  local py="$CACHE/$PYTHON_SHA.tar.gz"
  [[ -f "$py" ]] || curl -fsSL --retry 3 -o "$py" "$PYTHON_URL"
  [[ "$(sha "$py")" == "$PYTHON_SHA" ]] || { rm -f "$py"; reprovar "o Python veio diferente do esperado"; }
  tar xzf "$py" -C "$KIT/motores"
  uv pip install --quiet --target "$SITE" --python-platform aarch64-apple-darwin \
    --python-version 3.12 --only-binary=:all: --no-deps -r "$RAIZ/mac/pacotes.txt"
}

motores() {
  local m
  for m in asr diarizacao legenda modelos ocr; do
    rsync -a --exclude=__pycache__ --exclude=testes "$RAIZ/motores/$m" "$KIT/motores/"
  done
  # Os .bin são os pesos do torch, que o app não usa desde a troca para ONNX.
  # Pelo cache porque ler 430 MB do C: a cada rodada é o passo mais lento daqui.
  rsync -a --delete --exclude='*.bin' "$MODELOS/diarizacao/modelos/" "$CACHE/diarizacao/"
  rsync -a --delete "$MODELOS/ocr/modelos/" "$CACHE/ocr/"
  rsync -a "$CACHE/diarizacao/" "$KIT/motores/diarizacao/modelos/"
  rsync -a "$CACHE/ocr/" "$KIT/motores/ocr/modelos/"
}

echo "==> núcleo, Python e modelos, ao mesmo tempo"
# Cada um no seu subshell, e `wait` um a um: com `wait` sozinho, a falha de um
# deles passaria calada.
nucleo & a=$!
python_do_mac & b=$!
motores & c=$!
wait $a || reprovar "o núcleo não publicou"
wait $b || reprovar "o Python do Mac não foi montado"
wait $c || reprovar "os motores não foram copiados"

echo "==> casca"
cp -r "$RAIZ/mac/Sources" "$RAIZ/mac/instalar.command" "$RAIZ/mac/LEIAME.txt" "$KIT/"
sed "s/@VERSAO@/$VERSAO/" "$RAIZ/mac/Info.plist" > "$KIT/Info.plist"
cp "$RAIZ/assets/logo.icns" "$KIT/PulseMeet.icns"
rsync -a "$RAIZ/extensao/meet/" "$KIT/extensao-meet/"
chmod +x "$KIT/instalar.command"

echo "==> réguas"
file "$KIT/nucleo/PulseMeetNucleo" | grep -qE "Mach-O 64-bit.*arm64" || reprovar "o núcleo não é de Mac"
(( $(wc -c < "$KIT/nucleo/PulseMeetNucleo") > 10000000 )) || reprovar "o núcleo saiu sem as flags"
n=$(strings "$KIT/nucleo/PulseMeetNucleo" | grep -c "hf_[A-Za-z0-9]\{20,\}" || true)
(( n == 0 )) || reprovar "há um token do HuggingFace no núcleo"
[[ ! -e "$SITE/torch" ]] || reprovar "o torch voltou ao empacotamento"
[[ -f "$SITE/transcribe_cpp_native/_native/libggml-metal.dylib" ]] \
  || reprovar "sem o Metal, a transcrição rodaria só na CPU"
for f in nemotron-3/step.onnx nemotron-3/embed.onnx community-1/segmentation/model.onnx \
         wespeaker-voxceleb-resnet34-LM/voz.onnx; do
  [[ -f "$KIT/motores/diarizacao/modelos/$f" ]] || reprovar "falta o modelo $f"
done
[[ -f "$KIT/motores/ocr/modelos/PP-OCRv6_rec_small.onnx" ]] || reprovar "faltam os modelos de OCR"
# Uma biblioteca de Linux ou de Intel instala calada e só falha ao importar.
# Por arquivo, e não por linha: nas universais o `file` da Apple escreve uma
# linha por arquitetura, e a do Intel não é defeito.
ruins=$(find "$KIT/motores/python" -type f \( -name '*.so' -o -name '*.dylib' \) -exec sh -c '
  for f; do case "$(file "$f")" in *arm64*) ;; *) echo "$f" ;; esac; done' sh {} +)
[[ -z "$ruins" ]] || reprovar "bibliotecas que não são de Mac arm64:
$ruins"

[[ -n "${SEM_COMPACTAR:-}" ]] && { echo "montado em $KIT"; exit 0; }

echo "==> compactando"
# tar e não zip: guarda os links simbólicos do Python e a permissão de execução.
SAIDA="$RAIZ/dist/mac/PulseMeet-$VERSAO-mac.tar.gz"
tar --owner=0 --group=0 -C "$RAIZ/dist/mac" -cf - "$(basename "$KIT")" | { command -v pigz >/dev/null && pigz || gzip -6; } > "$SAIDA"
du -h "$SAIDA"
sha "$SAIDA"
