import { describe, expect, it } from 'vitest';
import { warmContactCode } from '../../server/contact-warmup';

/** B33.4: the boot warm-up really runs car contacts (six cars on one line overlap when the ghost start ends). */
describe('boot contact warm-up', () => {
  it('resolves contacts in a throwaway race', () => {
    const result = warmContactCode();
    expect(result.contacts).toBeGreaterThan(0);
    expect(result.ms).toBeGreaterThanOrEqual(0);
  });
});
