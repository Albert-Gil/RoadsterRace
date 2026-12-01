import { describe, expect, it } from 'vitest';
import { enterTransition } from '../../src/ui/transition';

/** B19 4.4: the shared screen transition restarts per call, cleans up on its own animationend, and is skipped with reduced motion. */
const fake = () => {
  const classes = new Set<string>(), handlers: ((e: { target: unknown }) => void)[] = [];
  const e = { classes, handlers, offsetWidth: 0,
    classList: { add: (c: string) => classes.add(c), remove: (c: string) => classes.delete(c) },
    addEventListener: (_: string, f: (e: { target: unknown }) => void) => { handlers.push(f); },
    end: (target: unknown) => handlers.forEach(f => f({ target })) };
  return e;
};
describe('enterTransition', () => {
  it('adds the class once-handled, ignores a descendant animation, removes it on its own end, and skips reduced motion', () => {
    const e = fake(), el = e as unknown as HTMLElement;
    expect(enterTransition(el, false)).toBe(true); enterTransition(el, false); expect(e.handlers).toHaveLength(1);
    e.end({}); expect(e.classes.has('screen-enter')).toBe(true); // a child's animationend bubbled up
    e.end(e); expect(e.classes.has('screen-enter')).toBe(false);
    enterTransition(el, false); expect(enterTransition(el, true)).toBe(false); expect(e.classes.has('screen-enter')).toBe(false);
  });
});
