#!/usr/bin/env bash
# Compila as partes da casca com uma prova no lugar do app, e as roda contra o
# núcleo. O canal, os arquivos e o vigia são só Foundation e se provam também no
# Linux; a página precisa do WebKit do Mac, e só entra com uma pasta para as fotos.
#
#   mac/Testes/provar.sh [caminho do PulseMeetNucleo] [pasta das fotos]
set -euo pipefail
AQUI="$(cd "$(dirname "$0")" && pwd)"
NUCLEO="${1:-$AQUI/../../app-net/AppMac/bin/Debug/net8.0/PulseMeetNucleo}"
T="$(mktemp -d)"
trap 'rm -rf "$T"' EXIT
F="$AQUI/../Sources/PulseMeet"
SO_NO_MAC=()
[[ "$(uname -s)" == Darwin ]] && SO_NO_MAC=(-swift-version 5 -target arm64-apple-macos13.0 "$F/Captura.swift")
"${SWIFTC:-swiftc}" -parse-as-library -o "$T/prova" ${SO_NO_MAC[@]+"${SO_NO_MAC[@]}"} \
  "$F/Canal.swift" "$F/Arquivos.swift" "$F/Vigia.swift" "$AQUI/prova.swift"
mkdir -p "$T/casa"
# HOME temporário: a prova não pode ler nem escrever as configurações da pessoa.
HOME="$T/casa" "$T/prova" "$NUCLEO" "$T"

if [[ -n "${2:-}" ]]; then
  "${SWIFTC:-swiftc}" -swift-version 5 -target arm64-apple-macos13.0 -parse-as-library -o "$T/pagina" \
    "$F/Canal.swift" "$F/Arquivos.swift" "$F/Pagina.swift" "$AQUI/prova_da_pagina.swift"
  mkdir -p "$T/outra-casa" "$T/pagina-de-teste"
  HOME="$T/outra-casa" "$T/pagina" "$NUCLEO" "$T/pagina-de-teste" "$2"
fi
