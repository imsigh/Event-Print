#!/bin/sh
# Gets a Mac ready for Event Print in one go, and says what is left for a person to do.
#   - installs .NET 8 into ~/.dotnet if it is missing (no password, nothing system-wide)
#   - builds the app and runs its tests
#   - lists the printers this Mac has, and the DX400's paper sizes if it is there
# Safe to run as often as you like. It never prints anything.
set -e
cd "$(dirname "$0")"
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1

step() { printf '\n== %s\n' "$1"; }

step ".NET 8"
if command -v dotnet >/dev/null 2>&1 && dotnet --list-sdks 2>/dev/null | grep -q '^8\.'; then
  echo "Already installed: $(dotnet --list-sdks | grep '^8\.' | tail -1)"
else
  echo "Not found. Installing into ~/.dotnet (needs the internet, a minute or two)..."
  installer="$(mktemp)"
  curl -fsSL https://dot.net/v1/dotnet-install.sh -o "$installer"
  bash "$installer" --channel 8.0 --install-dir "$HOME/.dotnet"
  rm -f "$installer"
fi

step "Build"
dotnet build EventPrint.sln -c Release --nologo -v quiet

step "Tests"
dotnet test EventPrint.sln -c Release --no-build --nologo

step "Printers on this Mac"
app="src/EventPrint.App/bin/Release/net8.0/EventPrint.dll"
dotnet "$app" --check || true

dx400="$(lpstat -e 2>/dev/null | grep -i 'dx400' | head -1 || true)"
if [ -n "$dx400" ]; then
  step "Paper sizes $dx400 offers"
  dotnet "$app" --check "$dx400" || true
  cat <<EOF

READY TO TRY A PRINT. Nothing has been printed. Next:
  1. Look at the paper sizes above and pick a borderless one that matches the roll in the machine.
  2. With a person's go-ahead (this uses paper):
       dotnet "$app" --print PHOTO.jpg --printer "$dx400" --paper "PAPER NAME"
  3. Open the app:  ./run.sh
EOF
else
  cat <<'EOF'

THE DX400 IS NOT SET UP ON THIS MAC YET. This part needs a person:
  1. Install Fujifilm's macOS driver for the Frontier DX400 (Fujifilm photofinishing downloads page).
  2. Plug the printer in by USB and switch it on.
  3. System Settings -> Printers & Scanners -> Add Printer, and add the DX400.
  4. Print anything from Preview, to know the Mac and the printer are talking.
Then run ./setup-mac.sh again.
EOF
fi
