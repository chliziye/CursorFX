#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
APP_NAME="CursorFX"
APP_BUNDLE="${SCRIPT_DIR}/${APP_NAME}.app"
CONTENTS_DIR="${APP_BUNDLE}/Contents"
MACOS_DIR="${CONTENTS_DIR}/MacOS"
RESOURCES_PET_DIR="${CONTENTS_DIR}/Resources/Pet"
SHARED_PET_ASSETS="${SCRIPT_DIR}/../assets/pet"

mkdir -p "${MACOS_DIR}" "${RESOURCES_PET_DIR}"

echo "Copying desktop pet assets..."
rm -f "${RESOURCES_PET_DIR}/"*.png
cp -f "${SHARED_PET_ASSETS}/"*.png "${RESOURCES_PET_DIR}/"

echo "Compiling ${APP_NAME}..."
swiftc -O \
  -framework Cocoa \
  -framework QuartzCore \
  "${SCRIPT_DIR}/Sources/Models.swift" \
  "${SCRIPT_DIR}/Sources/OverlayView.swift" \
  "${SCRIPT_DIR}/Sources/PetAgent.swift" \
  "${SCRIPT_DIR}/Sources/PetController.swift" \
  "${SCRIPT_DIR}/Sources/AppController.swift" \
  "${SCRIPT_DIR}/Sources/main.swift" \
  -o "${MACOS_DIR}/${APP_NAME}"

cat > "${CONTENTS_DIR}/Info.plist" << 'EOF'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleDevelopmentRegion</key>
    <string>zh_CN</string>
    <key>CFBundleExecutable</key>
    <string>CursorFX</string>
    <key>CFBundleIdentifier</key>
    <string>com.local.CursorFX</string>
    <key>CFBundleInfoDictionaryVersion</key>
    <string>6.0</string>
    <key>CFBundleName</key>
    <string>CursorFX</string>
    <key>CFBundleDisplayName</key>
    <string>CursorFX</string>
    <key>CFBundlePackageType</key>
    <string>APPL</string>
    <key>CFBundleShortVersionString</key>
    <string>1.0.0</string>
    <key>CFBundleVersion</key>
    <string>1</string>
    <key>LSMinimumSystemVersion</key>
    <string>13.0</string>
    <key>LSUIElement</key>
    <true/>
    <key>NSHighResolutionCapable</key>
    <true/>
</dict>
</plist>
EOF

codesign --force --deep --sign - "${APP_BUNDLE}" >/dev/null 2>&1 || true
echo "Built successfully: ${APP_BUNDLE}"
