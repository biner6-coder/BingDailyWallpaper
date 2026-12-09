#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
VERSION_TAG="${1:-v0.3}"
CLEAN_VERSION="${VERSION_TAG#v}"

DIST_DIR="${REPO_ROOT}/dist"
WORK_DIR="${SCRIPT_DIR}/.dmg_work"

rm -rf "${WORK_DIR}"
mkdir -p "${DIST_DIR}" "${WORK_DIR}"

echo "=== [1/4] Generating AppIcon.icns from root logo.png ==="
ICONSET_DIR="${WORK_DIR}/AppIcon.iconset"
mkdir -p "${ICONSET_DIR}"

SRC_LOGO="${REPO_ROOT}/logo.png"
if [[ ! -f "${SRC_LOGO}" ]]; then
    SRC_LOGO="${REPO_ROOT}/assets/logo.png"
fi

for size in 16 32 128 256 512; do
    sips -z "${size}" "${size}" "${SRC_LOGO}" --out "${ICONSET_DIR}/icon_${size}x${size}.png" >/dev/null
    double=$((size * 2))
    sips -z "${double}" "${double}" "${SRC_LOGO}" --out "${ICONSET_DIR}/icon_${size}x${size}@2x.png" >/dev/null
done

ICNS_PATH="${WORK_DIR}/AppIcon.icns"
iconutil -c icns "${ICONSET_DIR}" -o "${ICNS_PATH}"

build_arch_dmg() {
    local ARCH="$1"
    local DMG_SUFFIX="$2"

    echo "=== Building macOS ${ARCH} Release binary ==="
    pushd "${SCRIPT_DIR}" >/dev/null
    swift build -c release --arch "${ARCH}"
    popd >/dev/null

    local BIN_PATH="${SCRIPT_DIR}/.build/${ARCH}-apple-macosx/release/BingDailyWallpaper"
    if [[ ! -f "${BIN_PATH}" ]]; then
        BIN_PATH="$(find "${SCRIPT_DIR}/.build" -path "*${ARCH}*/release/BingDailyWallpaper" -type f | head -n 1)"
    fi

    if [[ -z "${BIN_PATH}" || ! -f "${BIN_PATH}" ]]; then
        echo "ERROR: Compiled binary for ${ARCH} not found!" >&2
        exit 1
    fi

    lipo -info "${BIN_PATH}"

    # Execute self-test when building the runner's native architecture
    local HOST_ARCH
    HOST_ARCH="$(uname -m)"
    if [[ "${HOST_ARCH}" == "${ARCH}" ]]; then
        echo "=== Running native self-test on ${ARCH} ==="
        "${BIN_PATH}" --self-test
    fi

    local STAGE_DIR="${WORK_DIR}/stage_${ARCH}"
    local APP_BUNDLE="${STAGE_DIR}/BingDailyWallpaper.app"
    mkdir -p "${APP_BUNDLE}/Contents/MacOS" "${APP_BUNDLE}/Contents/Resources"

    cp "${BIN_PATH}" "${APP_BUNDLE}/Contents/MacOS/BingDailyWallpaper"
    chmod +x "${APP_BUNDLE}/Contents/MacOS/BingDailyWallpaper"

    sed "s/<string>0.3<\/string>/<string>${CLEAN_VERSION}<\/string>/g" "${SCRIPT_DIR}/Info.plist" > "${APP_BUNDLE}/Contents/Info.plist"
    cp "${ICNS_PATH}" "${APP_BUNDLE}/Contents/Resources/AppIcon.icns"
    cp "${REPO_ROOT}/assets/logo.png" "${APP_BUNDLE}/Contents/Resources/logo.png"

    # Ad-hoc code sign so Apple Silicon & Intel Gatekeeper structural checks pass cleanly
    codesign --force --deep --sign - "${APP_BUNDLE}"

    # Add /Applications drag-and-drop shortcut inside DMG
    ln -s /Applications "${STAGE_DIR}/Applications"

    local OUT_DMG="${DIST_DIR}/BingDailyWallpaper_${VERSION_TAG}-macos-${DMG_SUFFIX}.dmg"
    rm -f "${OUT_DMG}"
    hdiutil create \
        -volname "BingDailyWallpaper ${VERSION_TAG} (${DMG_SUFFIX})" \
        -srcfolder "${STAGE_DIR}" \
        -ov \
        -format UDZO \
        "${OUT_DMG}"

    echo "Generated: ${OUT_DMG} ($(du -h "${OUT_DMG}" | cut -f1))"
}

echo "=== [2/4] Packaging Intel x86_64 DMG ==="
build_arch_dmg "x86_64" "x86_64"

echo "=== [3/4] Packaging Apple Silicon arm64 DMG ==="
build_arch_dmg "arm64" "arm64"

echo "=== [4/4] Cleaning temporary work files ==="
rm -rf "${WORK_DIR}"
ls -lh "${DIST_DIR}"/BingDailyWallpaper_*-macos-*.dmg
