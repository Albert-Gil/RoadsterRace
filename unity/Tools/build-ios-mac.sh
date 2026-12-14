#!/usr/bin/env bash
# U1.2 unsigned iOS build for the Unity client (ADR-0012 build proof).
#
# Needs a Mac with Unity Hub signed in to a Unity Personal licence, Unity 6000.3.30f1 with iOS Build Support,
# and Xcode 26 with the iPhoneOS 26 SDK. Nothing here signs the app, reads a licence or uses a password:
# Sideloadly signs the IPA locally with a free Apple ID afterwards.
#
#   unity/Tools/build-ios-mac.sh [--with-tests] [--allow-dirty]
#
# UNITY_EDITOR overrides the Editor path. Output, ignored by git, goes to unity/Builds/ios/:
#   RoadsterRaceU1-unsigned.ipa, evidence.txt (sanitized, safe to share), and full logs (keep private).
# Raw tool output goes only to private logs (unity/Builds/ios-diagnostics.log, unity/Builds/ios/*.log). The terminal
# (a shared CI log on hosted runners) and evidence.txt get fixed stage identifiers and numeric exit codes only.
# evidence.txt is rewritten from scratch after preflight passes; a preflight failure leaves the previous one untouched.
# (Review docs/reviews/2026-12-13-codex-u1-2.md, findings 1 and 3.)
set -euo pipefail

BUNDLE_ID="com.albertgil.roadsterrace.u1"
MIN_IOS="26.0"
WITH_TESTS=0
ALLOW_DIRTY=0
for arg in "$@"; do
  case "$arg" in
    --with-tests) WITH_TESTS=1 ;;
    --allow-dirty) ALLOW_DIRTY=1 ;;
    *) echo "FAIL: stage=arguments exit=64" >&2; exit 64 ;;
  esac
done

# Only fixed status messages may use fd 3. Silence both streams before any
# filesystem operation, including failure to open the private log.
exec 3>&2 >/dev/null 2>&1
unset CDPATH
STAGE="bootstrap"
EVIDENCE_READY=0
REPORTED=0
report() {
  REPORTED=1
  printf 'FAIL: stage=%s exit=%s\n' "$1" "${2:-1}" >&3
  if [ "$EVIDENCE_READY" = "1" ]; then
    printf 'result: FAIL stage=%s exit=%s\n' "$1" "${2:-1}" >> "$EVIDENCE"
  fi
}
fail() { report "$@"; exit 1; }
trap 'rc=$?; if [ "$rc" != "0" ] && [ "$REPORTED" = "0" ]; then report "$STAGE-unexpected" "$rc"; fi' EXIT

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
ROOT="$(cd "$PROJECT/.." && pwd)"
OUT="$PROJECT/Builds/ios"
EVIDENCE="$OUT/evidence.txt"

DIAG="$PROJECT/Builds/ios-diagnostics.log"
mkdir -p "$PROJECT/Builds"
exec 4>"$DIAG"
exec >&4 2>&1
STAGE="preflight"
# Detailed provenance and all inherited tool output stay in the private log.
note() { printf '%s\n' "$*"; }
# Only call with a literal stage (or a fixed test platform) and a shell status.
record_stage() {
  printf '%s: exit %s\n' "$1" "$2" >> "$EVIDENCE"
  printf '%s: exit %s\n' "$1" "$2" >&3
}
disk() { note "disk $1: $(df -h "$PROJECT" | awk 'NR==2 {print $4 " free of " $2}')"; }

# --- Preflight -------------------------------------------------------------------------------------------
[ "$(uname -s)" = "Darwin" ] || fail platform 1
PIN="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
[ -n "$PIN" ] || fail project-version 1
UNITY="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$PIN/Unity.app/Contents/MacOS/Unity}"
[ -x "$UNITY" ] || fail unity-editor 1
IOS_MODULE="$(cd "$(dirname "$UNITY")/../../.." && pwd)/PlaybackEngines/iOSSupport"
[ -d "$IOS_MODULE" ] || fail ios-module 1

# awk reads all input: `| head -1` can end the pipe early and fail under pipefail (SIGPIPE, exit 141).
XCODE_VERSION="$(xcodebuild -version | awk 'NR == 1 {print $2}')"
XCODE_BUILD="$(xcodebuild -version | sed -n 's/^Build version //p')"
SDK_VERSION="$(xcrun --sdk iphoneos --show-sdk-version)"
case "$XCODE_VERSION" in 26.*) ;; *) fail xcode-version 1 ;; esac
case "$SDK_VERSION" in 26.*) ;; *) fail ios-sdk 1 ;; esac

COMMIT="$(git -C "$ROOT" rev-parse HEAD)"
DIRTY="$(git -C "$ROOT" status --porcelain -- unity | wc -l | tr -d ' ')"
if [ "$DIRTY" != "0" ] && [ "$ALLOW_DIRTY" != "1" ]; then
  fail provenance 1
fi

# --- Fresh per-run evidence (preflight passed) ------------------------------------------------------------
STAGE="setup"
rm -rf "$OUT"
mkdir -p "$OUT"
: > "$EVIDENCE"
EVIDENCE_READY=1
echo "U1.2 unsigned iOS build evidence" >> "$EVIDENCE"
note "date (UTC): $(date -u +%Y-%m-%dT%H:%M:%SZ)"
note "commit: $COMMIT (uncommitted files under unity/: $DIRTY)"
note "macOS: $(sw_vers -productVersion) ($(sw_vers -buildVersion)), $(uname -m)"
note "unity: $PIN"
note "xcode: $XCODE_VERSION ($XCODE_BUILD), iphoneos sdk: $SDK_VERSION"
disk "before"

# --- Optional EditMode/PlayMode tests ----------------------------------------------------------------------
if [ "$WITH_TESTS" = "1" ]; then
  STAGE="tests"
  for platform in EditMode PlayMode; do
    code=0
    "$UNITY" -batchmode -nographics -projectPath "$PROJECT" -runTests -testPlatform "$platform" \
      -testResults "$OUT/tests-$platform.xml" -logFile "$OUT/tests-$platform.log" >&4 || code=$?
    summary="$(grep -o '<test-run [^>]*' "$OUT/tests-$platform.xml" \
      | grep -o 'total="[0-9]*"\|passed="[0-9]*"\|failed="[0-9]*"\|skipped="[0-9]*"' | tr '\n' ' ')" || summary=""
    record_stage "tests-$platform" "$code"
    note "tests $platform: exit $code; $summary"
    [ "$code" = "0" ] || fail "tests-$platform" "$code"
  done
fi

# --- Unity export -----------------------------------------------------------------------------------------
STAGE="unity-export"
code=0
"$UNITY" -batchmode -nographics -quit -projectPath "$PROJECT" -buildTarget iOS \
  -executeMethod RoadsterRace.EditorTools.BuildIOS.Build \
  -buildOutput "$OUT/xcode" -buildSummary "$OUT/unity-build.json" -logFile "$OUT/unity-build.log" >&4 || code=$?
record_stage unity-export "$code"
[ "$code" = "0" ] || fail unity-export "$code"
# BuildIOS.WriteSummary emits fixed fields; drop path and escape characters as a second guard.
summary="$(tr -d '\n' < "$OUT/unity-build.json" | LC_ALL=C tr -cd 'A-Za-z0-9 .,:_"{}-' | tr -s ' ')" || summary=""
note "unity build summary: $summary"
[ -d "$OUT/xcode/Unity-iPhone.xcodeproj" ] || fail unity-export-project 1
disk "after unity export"

if [ "$DIRTY" = "0" ]; then
  CHANGED="$(git -C "$ROOT" status --porcelain -- unity | wc -l | tr -d ' ')"
  note "generated changes under unity/ after export: $CHANGED"
  [ "$CHANGED" = "0" ] || { git -C "$ROOT" status --porcelain -- unity >&4; fail export-changed-files 1; }
fi

# --- Xcode build (unsigned) -------------------------------------------------------------------------------
STAGE="xcodebuild"
code=0
(cd "$OUT/xcode" && xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release \
  -sdk iphoneos -destination 'generic/platform=iOS' -derivedDataPath "$OUT/DerivedData" \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" build) > "$OUT/xcodebuild.log" 2>&1 || code=$?
record_stage xcodebuild "$code"
# Never echo xcodebuild.log: it can hold private paths or credentials (finding 1). Read it locally.
[ "$code" = "0" ] || fail xcodebuild "$code"
disk "after xcodebuild"

STAGE="app-checks"
# --- App checks -------------------------------------------------------------------------------------------
PRODUCTS="$OUT/DerivedData/Build/Products/Release-iphoneos"
# macOS ships bash 3.2, so avoid arrays under set -u.
APP_COUNT="$(find "$PRODUCTS" -maxdepth 1 -type d -name '*.app' | wc -l | tr -d ' ')"
[ "$APP_COUNT" = "1" ] || fail app-count
APP="$(find "$PRODUCTS" -maxdepth 1 -type d -name '*.app')"
plist() { /usr/libexec/PlistBuddy -c "Print :$1" "$APP/Info.plist"; }

APP_ID="$(plist CFBundleIdentifier)"
APP_MIN="$(plist MinimumOSVersion)"
APP_EXE="$(plist CFBundleExecutable)"
APP_ARCHS="$(lipo -archs "$APP/$APP_EXE")"
FRAMEWORK="$APP/Frameworks/UnityFramework.framework/UnityFramework"
[ -f "$FRAMEWORK" ] || fail unity-framework-missing
FRAMEWORK_ARCHS="$(lipo -archs "$FRAMEWORK")"
note "app: $(basename "$APP"), bundle id $APP_ID, minimum iOS $APP_MIN, executable $APP_EXE [$APP_ARCHS]"
note "UnityFramework: [$FRAMEWORK_ARCHS]"
[ "$APP_ID" = "$BUNDLE_ID" ] || fail bundle-id
[ "$APP_MIN" = "$MIN_IOS" ] || fail minimum-ios
[ "$APP_ARCHS" = "arm64" ] || fail app-architecture
[ "$FRAMEWORK_ARCHS" = "arm64" ] || fail framework-architecture

PROFILES="$(find "$APP" -name 'embedded.mobileprovision' | wc -l | tr -d ' ')"
SIGNATURES="$(find "$APP" -type d -name '_CodeSignature' | wc -l | tr -d ' ')"
note "embedded provisioning profiles: $PROFILES; code signature folders: $SIGNATURES"
[ "$PROFILES" = "0" ] || fail provisioning-profile
[ "$SIGNATURES" = "0" ] || fail code-signature
if codesign -dv "$APP" > /dev/null 2>&1; then fail codesign; fi
note "codesign: not signed"

STAGE="packaging"
# --- Unsigned IPA -----------------------------------------------------------------------------------------
mkdir -p "$OUT/ipa/Payload"
cp -R "$APP" "$OUT/ipa/Payload/"
(cd "$OUT/ipa" && zip -qry "$OUT/RoadsterRaceU1-unsigned.ipa" Payload)
rm -rf "$OUT/ipa"
IPA_BYTES="$(stat -f %z "$OUT/RoadsterRaceU1-unsigned.ipa")"
IPA_SHA="$(shasum -a 256 "$OUT/RoadsterRaceU1-unsigned.ipa" | awk '{print $1}')"
note "ipa: RoadsterRaceU1-unsigned.ipa, $IPA_BYTES bytes, sha256 $IPA_SHA"
disk "after packaging"
echo "result: PASS" >> "$EVIDENCE"
printf 'PASS: stage=packaging exit=0\n' >&3
