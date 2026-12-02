#!/bin/sh
# Builds "Event Print.app" on a Mac, into the build folder, so it can be double-clicked or dragged to Applications.
# Run it on the Mac that will use the app: an app built here is trusted by this Mac without being signed by Apple.
set -e
cd "$(dirname "$0")"
export PATH="$HOME/.dotnet:$PATH"

RID=osx-arm64
[ "$(uname -m)" = "x86_64" ] && RID=osx-x64

dotnet publish src/EventPrint.App -c Release -r "$RID" --self-contained true -o build/publish

APP="build/Event Print.app"
rm -rf "$APP"
mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R build/publish/. "$APP/Contents/MacOS/"
chmod +x "$APP/Contents/MacOS/EventPrint"

cat > "$APP/Contents/Info.plist" <<'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleName</key><string>Event Print</string>
  <key>CFBundleDisplayName</key><string>Event Print</string>
  <key>CFBundleIdentifier</key><string>com.focalpoint.eventprint</string>
  <key>CFBundleExecutable</key><string>EventPrint</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleShortVersionString</key><string>1.0</string>
  <key>CFBundleVersion</key><string>1</string>
  <key>LSMinimumSystemVersion</key><string>11.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
EOF

codesign --force --deep --sign - "$APP"
echo
echo "Built: $APP"
echo "Open it with:  open \"$APP\""
