export const defaultDriverName = (index: number) => `Player ${index + 1}`;
export function cleanDriverName(value: string, index: number) {
  const name = Array.from(value.replace(/[\u0000-\u001f\u007f-\u009f\u202a-\u202e\u2066-\u2069]/g, '').trim().replace(/\s+/g, ' ')).slice(0, 18).join('');
  return name || defaultDriverName(index);
}
