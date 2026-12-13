// Regression checks for .github/workflows/unity-ios.yml trust settings (review docs/reviews/2026-12-13-codex-u1-2.md,
// finding 2). Actions expression equality ignores case, so the workflow must also run an exact, case-sensitive shell
// check of GITHUB_REF before checkout. The guard's own run block is executed against accepted and rejected refs.
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { describe, expect, it } from 'vitest';

// Normalize line endings: a Windows checkout with core.autocrlf=true gives CRLF (OI-10).
const WORKFLOW = readFileSync(resolve(__dirname, '../../.github/workflows/unity-ios.yml'), 'utf8').replace(/\r\n/g, '\n');
const GUARD_NAME = '- name: Require refs/heads/main';

function guardScript(): string {
  const lines = WORKFLOW.split('\n');
  const start = lines.findIndex((line) => line.trim() === GUARD_NAME);
  expect(start).toBeGreaterThan(-1);
  expect(lines[start + 1].trim()).toBe('run: |');
  const indent = lines[start + 2].search(/\S/);
  const body: string[] = [];
  for (const line of lines.slice(start + 2)) {
    if (line.trim() !== '' && line.search(/\S/) < indent) break;
    body.push(line.slice(indent));
  }
  return body.join('\n');
}

describe('unity-ios.yml trust settings (U1.2 finding 2)', () => {
  it('runs the case-sensitive ref guard before checkout and keeps dispatch-only, read-only settings', () => {
    const guard = WORKFLOW.indexOf(GUARD_NAME);
    const checkout = WORKFLOW.indexOf('uses: actions/checkout@');
    expect(guard).toBeGreaterThan(-1);
    expect(guard).toBeLessThan(checkout);
    expect(WORKFLOW.indexOf('uses:')).toBe(checkout);
    expect(WORKFLOW).toMatch(/^on:\n {2}workflow_dispatch:\n\n/m);
    expect(WORKFLOW).not.toMatch(/^\s*(push|pull_request|pull_request_target|schedule|workflow_run):/m);
    expect(WORKFLOW).toMatch(/^permissions:\n {2}contents: read\n\n/m);
    expect(WORKFLOW).toMatch(/uses: actions\/checkout@v7\n\s+with:\n\s+persist-credentials: false\n/);
    expect(WORKFLOW).toContain("if: github.ref == 'refs/heads/main'");
  });

  const cases: Array<[string, number]> = [
    ['refs/heads/main', 0],
    ['refs/heads/Main', 1],
    ['refs/heads/MAIN', 1],
    ['refs/heads/main2', 1],
    ['refs/heads/main/x', 1],
    ['refs/heads/feature', 1],
    ['refs/tags/main', 1],
    ['refs/pull/1/merge', 1],
    [' refs/heads/main', 1],
    ['', 1],
  ];
  it.skipIf(process.platform === 'win32').each(cases)('guard with GITHUB_REF=%j exits %i', (ref, expected) => {
    const result = spawnSync('bash', ['-e', '-c', guardScript()], {
      encoding: 'utf8',
      env: { ...process.env, GITHUB_REF: ref },
    });
    expect(result.status).toBe(expected);
  });
});
