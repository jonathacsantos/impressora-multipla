#!/usr/bin/env bash
# Compila tudo e gera o instalador em pronto/. Funciona no Linux; precisa do .NET SDK 8 e do NSIS (makensis).
set -euo pipefail
cd "$(dirname "$0")/.."
versao=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' src/ImpressoraMultipla.csproj)
rm -rf pronto/programa pronto/testes
mkdir -p pronto
python3 testes/verificar_idiomas.py
dotnet build src -c Release -o pronto/programa
dotnet build testes -c Release -o pronto/testes
(cd instalador && makensis -V2 -WX -DVERSAO="$versao" -DBIN=../pronto/programa \
    -DSAIDA="../pronto/ImpressoraMultipla-Instalador-$versao.exe" instalador.nsi)
ls -l pronto/*.exe
