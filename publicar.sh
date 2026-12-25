#!/bin/bash
# Arma los programas para entregar: entrega/CuentasTiempos.exe y, en una Mac, entrega/Cuentas Tiempos.app
set -euo pipefail
cd "$(dirname "$0")"
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
mkdir -p entrega
dotnet publish app -c Release -r win-x64 -o "$tmp/win" --nologo -v q
cp "$tmp/win/CuentasTiempos.exe" entrega/

[ "$(uname)" = Darwin ] || exit 0
dotnet publish app -c Release -r osx-arm64 -o "$tmp/mac" --nologo -v q
bulto="$tmp/Cuentas Tiempos.app"
mkdir -p "$bulto/Contents/MacOS" "$bulto/Contents/Resources" "$tmp/i.iconset"
cp "$tmp/mac/CuentasTiempos" "$bulto/Contents/MacOS/"
for n in 16 32 128 256; do
  sips -z $n $n app/icono.png --out "$tmp/i.iconset/icon_${n}x${n}.png" >/dev/null
  sips -z $((n*2)) $((n*2)) app/icono.png --out "$tmp/i.iconset/icon_${n}x${n}@2x.png" >/dev/null
done
iconutil -c icns "$tmp/i.iconset" -o "$bulto/Contents/Resources/icono.icns"
cat > "$bulto/Contents/Info.plist" <<'P'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleIdentifier</key><string>local.cuentastiempos</string>
  <key>CFBundleName</key><string>Cuentas Tiempos</string>
  <key>CFBundleExecutable</key><string>CuentasTiempos</string>
  <key>CFBundleIconFile</key><string>icono.icns</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleVersion</key><string>2.0.0</string>
  <key>CFBundleShortVersionString</key><string>2.0.0</string>
  <key>CFBundleDevelopmentRegion</key><string>es</string>
  <key>LSMinimumSystemVersion</key><string>14.0</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
P
codesign --force --deep -s - "$bulto"
rm -rf "entrega/Cuentas Tiempos.app"
cp -R "$bulto" entrega/
