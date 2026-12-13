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
set -euo pipefail

BUNDLE_ID="com.albertgil.roadsterrace.u1"
MIN_IOS="26.0"
WITH_TESTS=0
ALLOW_DIRTY=0
for arg in "$@"; do
  case "$arg" in
    --with-tests) WITH_TESTS=1 ;;
    --allow-dirty) ALLOW_DIRTY=1 ;;
    *) echo "Unknown option: $arg" >&2; exit 64 ;;
  esac
done

PROJECT="$(cd "$(dirname "$0")/.." && pwd)"
ROOT="$(cd "$PROJECT/.." && pwd)"
OUT="$PROJECT/Builds/ios"
EVIDENCE="$OUT/evidence.txt"

fail() { echo "FAIL: $*" >&2; [ -f "$EVIDENCE" ] && echo "result: FAIL ($*)" >> "$EVIDENCE"; exit 1; }
note() { echo "$*" | tee -a "$EVIDENCE"; }
disk() { note "disk $1: $(df -h "$PROJECT" | awk 'NR==2 {print $4 " free of " $2}')"; }

# --- Preflight -------------------------------------------------------------------------------------------
[ "$(uname -s)" = "Darwin" ] || fail "run this on macOS"
PIN="$(sed -n 's/^m_EditorVersion: //p' "$PROJECT/ProjectSettings/ProjectVersion.txt" | tr -d '\r')"
[ -n "$PIN" ] || fail "no m_EditorVersion in ProjectVersion.txt"
UNITY="${UNITY_EDITOR:-/Applications/Unity/Hub/Editor/$PIN/Unity.app/Contents/MacOS/Unity}"
[ -x "$UNITY" ] || fail "Unity $PIN not found at $UNITY (install it with iOS Build Support in Unity Hub)"
IOS_MODULE="$(cd "$(dirname "$UNITY")/../../.." && pwd)/PlaybackEngines/iOSSupport"
[ -d "$IOS_MODULE" ] || fail "iOS Build Support is not installed for Unity $PIN"

XCODE_VERSION="$(xcodebuild -version | head -1 | awk '{print $2}')"
XCODE_BUILD="$(xcodebuild -version | sed -n 's/^Build version //p')"
SDK_VERSION="$(xcrun --sdk iphoneos --show-sdk-version)"
case "$XCODE_VERSION" in 26.*) ;; *) fail "Xcode 26.x required, found $XCODE_VERSION" ;; esac
case "$SDK_VERSION" in 26.*) ;; *) fail "iPhoneOS 26.x SDK required, found $SDK_VERSION" ;; esac

COMMIT="$(git -C "$ROOT" rev-parse HEAD)"
DIRTY="$(git -C "$ROOT" status --porcelain -- unity | wc -l | tr -d ' ')"
if [ "$DIRTY" != "0" ] && [ "$ALLOW_DIRTY" != "1" ]; then
  fail "unity/ has $DIRTY uncommitted change(s); commit or pass --allow-dirty (provenance)"
fi

rm -rf "$OUT"
mkdir -p "$OUT"
: > "$EVIDENCE"
note "U1.2 unsigned iOS build evidence"
note "date (UTC): $(date -u +%Y-%m-%dT%H:%M:%SZ)"
note "commit: $COMMIT (uncommitted files under unity/: $DIRTY)"
note "macOS: $(sw_vers -productVersion) ($(sw_vers -buildVersion)), $(uname -m)"
note "unity: $PIN"
note "xcode: $XCODE_VERSION ($XCODE_BUILD), iphoneos sdk: $SDK_VERSION"
disk "before"

# --- Optional EditMode/PlayMode tests ----------------------------------------------------------------------
if [ "$WITH_TESTS" = "1" ]; then
  for platform in EditMode PlayMode; do
    set +e
    "$UNITY" -batchmode -nographics -projectPath "$PROJECT" -runTests -testPlatform "$platform" \
      -testResults "$OUT/tests-$platform.xml" -logFile "$OUT/tests-$platform.log"
    code=$?
    set -e
    summary="$(grep -o '<test-run [^>]*' "$OUT/tests-$platform.xml" 2>/dev/null \
      | grep -o 'total="[0-9]*"\|passed="[0-9]*"\|failed="[0-9]*"\|skipped="[0-9]*"' | tr '\n' ' ')"
    note "tests $platform: exit $code; $summary"
    [ "$code" = "0" ] || fail "$platform tests failed (see $OUT/tests-$platform.xml)"
  done
fi

# --- Unity export -----------------------------------------------------------------------------------------
set +e
"$UNITY" -batchmode -nographics -quit -projectPath "$PROJECT" -buildTarget iOS \
  -executeMethod RoadsterRace.EditorTools.BuildIOS.Build \
  -buildOutput "$OUT/xcode" -buildSummary "$OUT/unity-build.json" -logFile "$OUT/unity-build.log"
code=$?
set -e
note "unity export: exit $code; $(tr -d '\n' < "$OUT/unity-build.json" 2>/dev/null | tr -s ' ')"
[ "$code" = "0" ] || fail "Unity export failed (exit $code; see $OUT/unity-build.log)"
[ -d "$OUT/xcode/Unity-iPhone.xcodeproj" ] || fail "no Unity-iPhone.xcodeproj in the export"
disk "after unity export"

if [ "$DIRTY" = "0" ]; then
  CHANGED="$(git -C "$ROOT" status --porcelain -- unity | wc -l | tr -d ' ')"
  note "generated changes under unity/ after export: $CHANGED"
  [ "$CHANGED" = "0" ] || { git -C "$ROOT" status --porcelain -- unity >&2; fail "the export changed tracked files"; }
fi

# --- Xcode build (unsigned) -------------------------------------------------------------------------------
set +e
(cd "$OUT/xcode" && xcodebuild -project Unity-iPhone.xcodeproj -scheme Unity-iPhone -configuration Release \
  -sdk iphoneos -destination 'generic/platform=iOS' -derivedDataPath "$OUT/DerivedData" \
  CODE_SIGNING_ALLOWED=NO CODE_SIGNING_REQUIRED=NO CODE_SIGN_IDENTITY="" build) > "$OUT/xcodebuild.log" 2>&1
code=$?
set -e
note "xcodebuild: exit $code"
[ "$code" = "0" ] || { tail -40 "$OUT/xcodebuild.log" >&2; fail "xcodebuild failed (see $OUT/xcodebuild.log)"; }
disk "after xcodebuild"

# --- App checks -------------------------------------------------------------------------------------------
PRODUCTS="$OUT/DerivedData/Build/Products/Release-iphoneos"
# macOS ships bash 3.2, so avoid arrays under set -u.
APP_COUNT="$(find "$PRODUCTS" -maxdepth 1 -type d -name '*.app' | wc -l | tr -d ' ')"
[ "$APP_COUNT" = "1" ] || fail "expected one Release-iphoneos app, found $APP_COUNT"
APP="$(find "$PRODUCTS" -maxdepth 1 -type d -name '*.app')"
plist() { /usr/libexec/PlistBuddy -c "Print :$1" "$APP/Info.plist"; }

APP_ID="$(plist CFBundleIdentifier)"
APP_MIN="$(plist MinimumOSVersion)"
APP_EXE="$(plist CFBundleExecutable)"
APP_ARCHS="$(lipo -archs "$APP/$APP_EXE")"
FRAMEWORK="$APP/Frameworks/UnityFramework.framework/UnityFramework"
[ -f "$FRAMEWORK" ] || fail "UnityFramework is missing from the app"
FRAMEWORK_ARCHS="$(lipo -archs "$FRAMEWORK")"
note "app: $(basename "$APP"), bundle id $APP_ID, minimum iOS $APP_MIN, executable $APP_EXE [$APP_ARCHS]"
note "UnityFramework: [$FRAMEWORK_ARCHS]"
[ "$APP_ID" = "$BUNDLE_ID" ] || fail "bundle id $APP_ID != $BUNDLE_ID"
[ "$APP_MIN" = "$MIN_IOS" ] || fail "minimum iOS $APP_MIN != $MIN_IOS"
[ "$APP_ARCHS" = "arm64" ] || fail "app executable is [$APP_ARCHS], expected arm64 only"
[ "$FRAMEWORK_ARCHS" = "arm64" ] || fail "UnityFramework is [$FRAMEWORK_ARCHS], expected arm64 only"

PROFILES="$(find "$APP" -name 'embedded.mobileprovision' | wc -l | tr -d ' ')"
SIGNATURES="$(find "$APP" -type d -name '_CodeSignature' | wc -l | tr -d ' ')"
note "embedded provisioning profiles: $PROFILES; code signature folders: $SIGNATURES"
[ "$PROFILES" = "0" ] || fail "the app embeds a provisioning profile"
[ "$SIGNATURES" = "0" ] || fail "the app carries a code signature"
if codesign -dv "$APP" > /dev/null 2>&1; then fail "codesign reports a signed app"; fi
note "codesign: not signed"

# --- Unsigned IPA -----------------------------------------------------------------------------------------
mkdir -p "$OUT/ipa/Payload"
cp -R "$APP" "$OUT/ipa/Payload/"
(cd "$OUT/ipa" && zip -qry "$OUT/RoadsterRaceU1-unsigned.ipa" Payload)
rm -rf "$OUT/ipa"
IPA_BYTES="$(stat -f %z "$OUT/RoadsterRaceU1-unsigned.ipa")"
IPA_SHA="$(shasum -a 256 "$OUT/RoadsterRaceU1-unsigned.ipa" | awk '{print $1}')"
note "ipa: RoadsterRaceU1-unsigned.ipa, $IPA_BYTES bytes, sha256 $IPA_SHA"
disk "after packaging"
note "result: PASS"
echo
echo "IPA:      $OUT/RoadsterRaceU1-unsigned.ipa"
echo "Evidence: $EVIDENCE (share this file; keep the .log files private)"
