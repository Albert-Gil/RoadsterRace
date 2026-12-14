export const defaultDriverName = (index: number) => `Player ${index + 1}`;
export function normalizeDriverName(value: string) {
  return Array.from(value.replace(/[\u0000-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]/g, '').trim().replace(/\s+/g, ' ')).slice(0, 18).join('');
}
export function cleanDriverName(value: string, index: number) {
  return normalizeDriverName(value) || defaultDriverName(index);
}
