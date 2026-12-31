#!/bin/bash
# Do clone ao app instalado, num Mac com chip Apple:
#
#   git clone -b app-para-mac https://github.com/decoworship/meeting-transcription.git
#   bash meeting-transcription/mac/instalar_do_github.sh
#
# Baixa as ferramentas para dentro de dist/mac/ferramentas (nada é instalado no
# sistema), monta o pacote e chama o instalar.command. Rodar de novo atualiza.
#
# A agenda do Google só vem se existir ~/.meeting-recorder/google_client_secret.json:
# ele não está no repositório, que é público.
set -euo pipefail
RAIZ="$(cd "$(dirname "$0")/.." && pwd)"
F="$RAIZ/dist/mac/ferramentas"
UV_VERSAO="0.9.18"
parar() { printf '\n%s\n\n' "$1" >&2; exit 1; }

[[ "$(uname -s)" == Darwin && "$(uname -m)" == arm64 ]] || parar "O PulseMeet para Mac precisa de um Mac com chip Apple (M1 ou mais novo)."
MACOS="$(sw_vers -productVersion)"
[[ "$(printf '13.4\n%s\n' "$MACOS" | sort -V | sed -n 1p)" == 13.4 ]] \
  || parar "Precisa do macOS 13.4 (Ventura) ou mais novo, e este Mac está no $MACOS."
if ! xcode-select -p >/dev/null 2>&1; then
  xcode-select --install 2>/dev/null || true
  parar "Falta o compilador da Apple (é grátis). Aceite a janela que o macOS acabou de abrir,
espere terminar, e rode de novo."
fi
# Antes dos downloads, e não depois: o instalar.command também confere.
pgrep -x PulseMeet >/dev/null && parar "O PulseMeet está aberto. Saia por ele (menu PulseMeet, Sair) e rode de novo:
pode haver uma gravação em andamento."

mkdir -p "$F"
if [[ ! -x "$F/dotnet/dotnet" ]]; then
  echo "==> .NET 8 (só para compilar)"
  curl -fsSL --retry 3 -o "$F/dotnet-install.sh" https://dot.net/v1/dotnet-install.sh
  bash "$F/dotnet-install.sh" --channel 8.0 --install-dir "$F/dotnet" --no-path >/dev/null
fi
if [[ ! -x "$F/uv" ]]; then
  echo "==> uv"
  curl -fsSL --retry 3 "https://github.com/astral-sh/uv/releases/download/$UV_VERSAO/uv-aarch64-apple-darwin.tar.gz" \
    | tar xz -C "$F" --strip-components=1
fi
export PATH="$F/dotnet:$F:$PATH" DOTNET_ROOT="$F/dotnet" DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

echo "==> modelos de separação de falantes e de leitura de imagem (~250 MB, uma vez)"
uv run --quiet --no-project --python 3.12 --with py7zr==1.1.0 python "$RAIZ/mac/baixar_modelos.py" "$RAIZ/dist/mac/modelos"

SEM_COMPACTAR=1 bash "$RAIZ/tools/empacotar_mac.sh" "$RAIZ/dist/mac/modelos"
VERSAO="$(sed -n 's:.*<Version>\([^<]*\)</Version>.*:\1:p' "$RAIZ/app-net/Directory.Build.props")"
KIT="$RAIZ/dist/mac/PulseMeet-$VERSAO-mac"
bash "$KIT/instalar.command"
# 1,2 GB que agora estão em Application Support. Rodar de novo o monta outra vez.
rm -rf "$KIT"
