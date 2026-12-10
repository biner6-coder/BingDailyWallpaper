#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
VERSION_TAG="${1:-v0.3}"

DIST_DIR="${REPO_ROOT}/dist"
mkdir -p "${DIST_DIR}"

KEYSTORE_FILE="${SCRIPT_DIR}/build_release.keystore"
export ANDROID_KEYSTORE_PASSWORD="${ANDROID_KEYSTORE_PASSWORD:-bingwallpaper123}"
export ANDROID_KEY_ALIAS="${ANDROID_KEY_ALIAS:-bingdailywallpaper}"
export ANDROID_KEY_PASSWORD="${ANDROID_KEY_PASSWORD:-bingwallpaper123}"

if [[ -n "${ANDROID_KEYSTORE_BASE64:-}" ]]; then
    echo "=== Restoring Android Release Keystore from ANDROID_KEYSTORE_BASE64 ==="
    echo "${ANDROID_KEYSTORE_BASE64}" | base64 --decode > "${KEYSTORE_FILE}"
elif [[ ! -f "${KEYSTORE_FILE}" ]]; then
    echo "=== Generating V1+V2 Release Keystore for installable APK ==="
    keytool -genkeypair \
        -v \
        -keystore "${KEYSTORE_FILE}" \
        -alias "${ANDROID_KEY_ALIAS}" \
        -keyalg RSA \
        -keysize 2048 \
        -validity 10000 \
        -storepass "${ANDROID_KEYSTORE_PASSWORD}" \
        -keypass "${ANDROID_KEY_PASSWORD}" \
        -dname "CN=BingDailyWallpaper, OU=OpenSource, O=biner6-coder, L=Shanghai, ST=Shanghai, C=CN"
fi

export ANDROID_KEYSTORE_PATH="${KEYSTORE_FILE}"

pushd "${SCRIPT_DIR}" >/dev/null

if [[ -x "./gradlew" ]]; then
    GRADLE_CMD="./gradlew"
else
    GRADLE_CMD="gradle"
fi

echo "=== [1/3] Running Android Unit Tests ==="
"${GRADLE_CMD}" testReleaseUnitTest --no-daemon

echo "=== [2/3] Building Signed Release APK ==="
"${GRADLE_CMD}" assembleRelease --no-daemon

popd >/dev/null

BUILT_APK="$(find "${SCRIPT_DIR}/app/build/outputs/apk/release" -name "*-release*.apk" -type f | head -n 1)"
if [[ -z "${BUILT_APK}" || ! -f "${BUILT_APK}" ]]; then
    echo "ERROR: Built Release APK not found!" >&2
    exit 1
fi

OUT_APK="${DIST_DIR}/BingDailyWallpaper_${VERSION_TAG}-android.apk"
cp "${BUILT_APK}" "${OUT_APK}"

echo "=== [3/3] Verifying APK Signature ==="
if [[ -n "${ANDROID_HOME:-}" && -d "${ANDROID_HOME}/build-tools" ]]; then
    APKSIGNER="$(find "${ANDROID_HOME}/build-tools" -name "apksigner" -type f | sort -V | tail -n 1 || true)"
    if [[ -n "${APKSIGNER}" && -x "${APKSIGNER}" ]]; then
        "${APKSIGNER}" verify --verbose "${OUT_APK}"
    fi
fi

rm -f "${KEYSTORE_FILE}"
ls -lh "${OUT_APK}"
