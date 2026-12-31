#!/usr/bin/env bash
# Compila a parte da casca que é só Foundation e a roda contra o núcleo.
#
#   mac/Testes/provar.sh [caminho do PulseMeetNucleo]
set -euo pipefail
AQUI="$(cd "$(dirname "$0")" && pwd)"
NUCLEO="${1:-$AQUI/../../app-net/AppMac/bin/Debug/net8.0/PulseMeetNucleo}"
T="$(mktemp -d)"
trap 'rm -rf "$T"' EXIT
F="$AQUI/../Sources/PulseMeet"
"${SWIFTC:-swiftc}" -parse-as-library -o "$T/prova" "$F/Canal.swift" "$F/Arquivos.swift" "$AQUI/prova.swift"
mkdir -p "$T/casa"
# HOME temporário: a prova não pode ler nem escrever as configurações da pessoa.
HOME="$T/casa" "$T/prova" "$NUCLEO" "$T"
