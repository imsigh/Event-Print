#!/bin/sh
# Runs Event Print straight from this folder (Mac). Run ./setup-mac.sh once first: it installs .NET if needed.
cd "$(dirname "$0")" || exit 1
export PATH="$HOME/.dotnet:$PATH"
exec dotnet run --project src/EventPrint.App -c Release -- "$@"
