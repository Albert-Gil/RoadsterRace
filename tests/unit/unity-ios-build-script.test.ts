// Regression checks for unity/Tools/build-ios-mac.sh failure handling (review docs/reviews/2026-12-13-codex-u1-2.md,
// findings 1 and 3). The script runs against stub macOS tools in a throwaway git checkout; no Unity, Xcode or Mac is
// needed. Paths in the checkout contain a private-path marker, and the stubs print a secret marker, so any leak of raw
// tool output or absolute paths into shared output or evidence.txt is detected.
import { spawnSync } from 'node:child_process';
import { chmodSync, copyFileSync, existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
import { afterEach, beforeEach, describe, expect, it } from 'vitest';

const REPO = resolve(__dirname, '../..');
const PRIVATE_PATH = 'PRIVATE-PATH-MARKER';
const SECRET = 'SECRET-TOOL-OUTPUT-MARKER';
const PREVIOUS = 'PREVIOUS-RUN-MARKER\nresult: PASS\n';

const STUBS: Record<string, string> = {
  uname: `case "$1" in -s) echo Darwin ;; -m) echo arm64 ;; *) echo Darwin ;; esac`,
  sw_vers: `case "$1" in -productVersion) echo 26.1 ;; *) echo 25B78 ;; esac`,
  xcrun: `if [ -n "\${STUB_XCRUN_FAIL:-}" ]; then echo "${SECRET} $PWD/${PRIVATE_PATH}" >&2; exit 72; fi; echo "26.1 SDK-${SECRET}"`,
  xcodebuild: `if [ "$1" = "-version" ]; then printf 'Xcode 26.1\\nBuild version 17B55 BUILD-${SECRET}\\n'; exit 0; fi
echo "${SECRET} token=abc123 /Users/someone/${PRIVATE_PATH}/Foo.swift"
echo "${SECRET} stderr /Users/someone/${PRIVATE_PATH}" >&2
exit "\${STUB_XCODEBUILD_EXIT:-65}"`,
};

const UNITY_STUB = `out=""; summary=""
while [ $# -gt 0 ]; do case "$1" in -buildOutput) out="$2"; shift ;; -buildSummary) summary="$2"; shift ;; esac; shift; done
echo "${SECRET} unity stdout"; echo "${SECRET} unity stderr" >&2
if [ -n "\${STUB_UNITY_FAIL:-}" ]; then
  [ -n "$summary" ] && echo '{"error": "/Users/someone/${PRIVATE_PATH}/Assets ${SECRET}"}' > "$summary"
  exit 3
fi
mkdir -p "$out/Unity-iPhone.xcodeproj"
printf '{\\n  "result": "Succeeded", "probe": "JSON-${SECRET}",\\n  "bundleIdentifier": "com.albertgil.roadsterrace.u1"\\n}\\n' > "$summary"`;

function write(path: string, body: string, mode?: number): void {
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, body);
  if (mode !== undefined) chmodSync(path, mode);
}

describe.skipIf(process.platform === 'win32')('build-ios-mac.sh sanitized failures (U1.2 findings 1 and 3)', () => {
  let root: string;
  let unityDir: string;
  let unityExe: string;
  let evidence: string;
  let stubs: string;

  beforeEach(() => {
    root = mkdtempSync(join(tmpdir(), `${PRIVATE_PATH}-`));
    const checkout = join(root, 'checkout');
    unityDir = join(checkout, 'unity');
    mkdirSync(join(unityDir, 'Tools'), { recursive: true });
    mkdirSync(join(unityDir, 'ProjectSettings'), { recursive: true });
    copyFileSync(join(REPO, 'unity/Tools/build-ios-mac.sh'), join(unityDir, 'Tools/build-ios-mac.sh'));
    chmodSync(join(unityDir, 'Tools/build-ios-mac.sh'), 0o755);
    copyFileSync(join(REPO, 'unity/.gitignore'), join(unityDir, '.gitignore'));
    copyFileSync(
      join(REPO, 'unity/ProjectSettings/ProjectVersion.txt'),
      join(unityDir, 'ProjectSettings/ProjectVersion.txt'),
    );
    const git = (...args: string[]) =>
      spawnSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@example.invalid', ...args], { cwd: checkout });
    git('init', '-q');
    git('add', '-A');
    git('commit', '-qm', 'fixture');

    stubs = join(root, 'stubs');
    for (const [name, body] of Object.entries(STUBS)) write(join(stubs, name), `#!/usr/bin/env bash\n${body}\n`, 0o755);
    unityExe = join(root, 'Unity/Unity.app/Contents/MacOS/Unity');
    write(unityExe, `#!/usr/bin/env bash\n${UNITY_STUB}\n`, 0o755);
    mkdirSync(join(root, 'Unity/PlaybackEngines/iOSSupport'), { recursive: true });
    evidence = join(unityDir, 'Builds/ios/evidence.txt');
  });

  afterEach(() => rmSync(root, { recursive: true, force: true }));

  function run(env: Record<string, string> = {}, args: string[] = []) {
    const result = spawnSync('bash', [join(unityDir, 'Tools/build-ios-mac.sh'), ...args], {
      cwd: root,
      encoding: 'utf8',
      env: { ...process.env, PATH: `${stubs}:${process.env.PATH}`, UNITY_EDITOR: unityExe, ...env },
    });
    return { code: result.status, shared: `${result.stdout}\n${result.stderr}` };
  }

  function seedPreviousEvidence(): void {
    write(evidence, PREVIOUS);
  }

  function expectClean(text: string): void {
    expect(text).not.toContain(SECRET);
    expect(text).not.toContain(PRIVATE_PATH);
    expect(text).not.toContain('token=');
  }

  it('finding 1: a failing xcodebuild reports stage and exit code only; raw output stays in the private log', () => {
    const { code, shared } = run();
    expect(code).toBe(1);
    expect(shared).toContain('FAIL: stage=xcodebuild exit=65');
    expectClean(shared);
    const report = readFileSync(evidence, 'utf8');
    expectClean(report);
    expect(report).toContain('xcodebuild: exit 65');
    expect(report.trimEnd().endsWith('result: FAIL stage=xcodebuild exit=65')).toBe(true);
    // Diagnostics are kept, privately, for the owner.
    expect(readFileSync(join(unityDir, 'Builds/ios/xcodebuild.log'), 'utf8')).toContain(SECRET);
    expect(readFileSync(join(unityDir, 'Builds/ios-diagnostics.log'), 'utf8')).toContain(SECRET);
  });

  it('keeps successful probe and export metadata private on a later failure', () => {
    const { code, shared } = run();
    expect(code).toBe(1);
    expectClean(shared);
    expect(readFileSync(evidence, 'utf8').trim().split('\n')).toEqual([
      'U1.2 unsigned iOS build evidence',
      'unity-export: exit 0',
      'xcodebuild: exit 65',
      'result: FAIL stage=xcodebuild exit=65',
    ]);
    const log = readFileSync(join(unityDir, 'Builds/ios-diagnostics.log'), 'utf8');
    for (const prefix of ['SDK', 'BUILD', 'JSON']) expect(log).toContain(`${prefix}-${SECRET}`);
  });

  it.each(['directory', 'log'])('reports exactly one bootstrap error for blocked %s', (blocked) => {
    if (blocked === 'directory') write(join(unityDir, 'Builds'), 'blocked');
    else {
      seedPreviousEvidence();
      mkdirSync(join(unityDir, 'Builds/ios-diagnostics.log'));
    }
    const { code, shared } = run();
    expect(code).toBeGreaterThan(0);
    expect(shared.trim()).toBe(`FAIL: stage=bootstrap-unexpected exit=${code}`);
    if (blocked === 'log') expect(readFileSync(evidence, 'utf8')).toBe(PREVIOUS);
    else expect(existsSync(evidence)).toBe(false);
  });

  it('keeps packaging stdout and stderr private on an unexpected zip failure', () => {
    // Replace the one absolute Mac tool path in this disposable copy only.
    const script = join(unityDir, 'Tools/build-ios-mac.sh');
    write(script, readFileSync(script, 'utf8').replace('/usr/libexec/PlistBuddy', 'PlistBuddy'), 0o755);
    const tools = {
      xcodebuild: `if [ "$1" = "-version" ]; then echo "Xcode 26.1"; exit 0; fi
app="../DerivedData/Build/Products/Release-iphoneos/Test.app"
mkdir -p "$app/Frameworks/UnityFramework.framework"
touch "$app/Frameworks/UnityFramework.framework/UnityFramework"`,
      PlistBuddy: `case "$2" in
        *Identifier) echo com.albertgil.roadsterrace.u1 ;;
        *Version) echo 26.0 ;;
        *Executable) echo Test ;;
      esac`,
      lipo: 'echo arm64',
      codesign: 'exit 1',
      zip: `echo "ZIP-${SECRET}"; echo "${PRIVATE_PATH}" >&2; exit 19`,
    };
    for (const [name, body] of Object.entries(tools)) write(join(stubs, name), `#!/usr/bin/env bash\n${body}\n`, 0o755);
    const { code, shared } = run({}, ['--allow-dirty']);
    expect(code).toBe(19);
    expectClean(shared);
    expect(shared).toContain('FAIL: stage=packaging-unexpected exit=19');
    const report = readFileSync(evidence, 'utf8');
    expectClean(report);
    expect(report.trim()).toMatch(/result: FAIL stage=packaging-unexpected exit=19$/);
    expect(readFileSync(join(unityDir, 'Builds/ios-diagnostics.log'), 'utf8')).toContain(`ZIP-${SECRET}`);
  });

  it('finding 3: a bad UNITY_EDITOR leaves previous evidence untouched and prints no path', () => {
    seedPreviousEvidence();
    const { code, shared } = run({ UNITY_EDITOR: join(root, PRIVATE_PATH, 'missing/Unity') });
    expect(code).toBe(1);
    expect(shared).toContain('FAIL: stage=unity-editor exit=1');
    expectClean(shared);
    expect(readFileSync(evidence, 'utf8')).toBe(PREVIOUS);
  });

  it('finding 3: an unexpected preflight error is reported by stage; previous evidence and output stay clean', () => {
    seedPreviousEvidence();
    const { code, shared } = run({ STUB_XCRUN_FAIL: '1' });
    expect(code).toBe(72);
    expect(shared).toContain('FAIL: stage=preflight-unexpected exit=72');
    expectClean(shared);
    expect(readFileSync(evidence, 'utf8')).toBe(PREVIOUS);
    expect(readFileSync(join(unityDir, 'Builds/ios-diagnostics.log'), 'utf8')).toContain(SECRET);
  });

  it('finding 3: a failed Unity export writes fresh evidence without paths, messages or the earlier run', () => {
    seedPreviousEvidence();
    const { code, shared } = run({ STUB_UNITY_FAIL: '1' });
    expect(code).toBe(1);
    expect(shared).toContain('FAIL: stage=unity-export exit=3');
    expectClean(shared);
    const report = readFileSync(evidence, 'utf8');
    expectClean(report);
    expect(report).not.toContain('PREVIOUS-RUN-MARKER');
    expect(report.startsWith('U1.2 unsigned iOS build evidence\n')).toBe(true);
    expect(report.trimEnd().endsWith('result: FAIL stage=unity-export exit=3')).toBe(true);
  });

  it('control: an unknown option exits 64 before touching evidence', () => {
    seedPreviousEvidence();
    const result = spawnSync('bash', [join(unityDir, 'Tools/build-ios-mac.sh'), `--${PRIVATE_PATH}`], {
      encoding: 'utf8',
    });
    expect(result.status).toBe(64);
    expectClean(`${result.stdout}${result.stderr}`);
    expect(readFileSync(evidence, 'utf8')).toBe(PREVIOUS);
    expect(existsSync(join(unityDir, 'Builds/ios-diagnostics.log'))).toBe(false);
  });
});
