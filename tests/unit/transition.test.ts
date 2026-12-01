import { describe, expect, it } from 'vitest';
import { enterTransition } from '../../src/ui/transition';

/** B19 4.4: the shared screen transition restarts per call, cleans up on animationend, and is skipped with reduced motion. */
const fake = () => {
  const classes = new Set<string>(); let end: (() => void) | undefined;
  return { classes, end: () => end?.(), offsetWidth: 0,
    classList: { add: (c: string) => classes.add(c), remove: (c: string) => classes.delete(c) },
    addEventListener: (_: string, f: () => void) => { end = f; } };
};
describe('enterTransition', () => {
  it('adds the class, removes it on animationend, and does nothing with reduced motion', () => {
    const e = fake();
    expect(enterTransition(e as unknown as HTMLElement, false)).toBe(true); expect(e.classes.has('screen-enter')).toBe(true);
    e.end(); expect(e.classes.has('screen-enter')).toBe(false);
    enterTransition(e as unknown as HTMLElement, false); expect(enterTransition(e as unknown as HTMLElement, true)).toBe(false);
    expect(e.classes.has('screen-enter')).toBe(false);
  });
});
