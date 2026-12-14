// IOS-01 source guard. Swift cannot be compiled on the Windows/Linux dev machines; the unsigned iOS workflow builds it.
// This test pins the policy: the idle timer is disabled only while the scene is active and restored on resign/background.
import { readdirSync, readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

const APP_DIR = resolve(__dirname, '../../ios/App/App');
// Normalize line endings: a Windows checkout with core.autocrlf=true gives CRLF (OI-10).
const read = (name: string): string => readFileSync(resolve(APP_DIR, name), 'utf8').replace(/\r\n/g, '\n');

/** Body of `func <name>(...) { ... }` (the policy functions have no nested braces). */
function body(source: string, name: string): string {
  const match = new RegExp(`func ${name}\\([^)]*\\)\\s*\\{([^}]*)\\}`).exec(source);
  expect(match, `${name} is declared`).not.toBeNull();
  return match![1];
}

describe('iOS idle timer policy (IOS-01)', () => {
  const scene = read('SceneDelegate.swift');

  it('disables the idle timer when the scene becomes active', () => {
    expect(body(scene, 'sceneDidBecomeActive')).toContain('UIApplication.shared.isIdleTimerDisabled = true');
  });

  it('restores the idle timer when the scene resigns active or enters the background', () => {
    expect(body(scene, 'sceneWillResignActive')).toContain('UIApplication.shared.isIdleTimerDisabled = false');
    expect(body(scene, 'sceneDidEnterBackground')).toContain('UIApplication.shared.isIdleTimerDisabled = false');
  });

  it('never turns the idle timer off anywhere else in the app target', () => {
    const swiftFiles = readdirSync(APP_DIR).filter((file) => file.endsWith('.swift'));
    const offenders = swiftFiles.filter((file) => {
      const text = read(file);
      const sets = text.match(/isIdleTimerDisabled\s*=\s*true/g) ?? [];
      return file === 'SceneDelegate.swift' ? sets.length !== 1 : sets.length > 0;
    });
    expect(offenders).toEqual([]);
  });
});
