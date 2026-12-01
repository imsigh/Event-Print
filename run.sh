#!/bin/sh
# Runs Event Print straight from this folder (Mac). Needs the .NET 8 SDK: https://dotnet.microsoft.com/download/dotnet/8.0
cd "$(dirname "$0")" || exit 1
exec dotnet run --project src/EventPrint.App -c Release -- "$@"
