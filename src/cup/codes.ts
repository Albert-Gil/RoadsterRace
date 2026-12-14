import { checkRoomCode, newRoomCode } from '../duels/codes';

/**
 * Speed Cup join codes (CUP-04) are one everyday word plus a digit, the same shape as private-race codes
 * (`TIGER7`). Cups created before that change keep their 6–10 character ids and still open.
 */
const LEGACY_CUP_ID = /^[0-9A-Z]{6,10}$/;

export function newCupCode(random: (n: number) => Uint8Array) {
  return newRoomCode(random);
}

/** Normalizes a typed code or an invite. Undefined when it is neither a current code nor a legacy cup id. */
export function normalizeCupCode(input: string): string | undefined {
  const checked = checkRoomCode(input);
  if (checked.ok) return checked.code;
  const legacy = input.trim().toUpperCase().replace(/[\s-]/g, '');
  return LEGACY_CUP_ID.test(legacy) ? legacy : undefined;
}
