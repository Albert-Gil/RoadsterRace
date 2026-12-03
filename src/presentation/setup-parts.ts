import { circuits, circuitMapPath, type CircuitDefinition } from '../content/circuits';
import { escapeHtml } from './race-settings';
import { assetUrl } from './urls';
import { circuitArtRevision } from './themes';

/**
 * Pieces of the Race Setup screen (src/presentation/race-setup.ts) shared with the online screens (Private Race
 * entry and room, Weekend Cup), so every setup screen uses the same numbered sections, circuit cards, lap
 * buttons and paint swatches.
 */
export const chevron = '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.8" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="m9 6 6 6-6 6"/></svg>';
export const lapsText = (n: number) => `${n} ${n === 1 ? 'lap' : 'laps'}`;

/** "01 / CIRCUIT" with an optional right-aligned hint. */
export const setupLabel = (number: number, name: string, hint = '') =>
  `<h3 class="setup-label"><span class="setup-number">${String(number).padStart(2, '0')} /</span> ${name}${hint ? `<small>${hint}</small>` : ''}</h3>`;

/** A circuit card: number, difficulty, length, artwork with the course outline, and the name. */
export function circuitCardMarkup(circuit: CircuitDefinition, pressed: boolean, attributes: string, order?: number) {
  const art = circuit.artwork ? `<img class="circuit-art" src="${assetUrl(circuit.artwork)}?v=${circuitArtRevision}" loading="lazy" decoding="async" width="480" height="270" alt="" aria-hidden="true">` : '';
  const path = circuitMapPath(circuit.track);
  return `<button class="circuit-card" ${attributes} aria-label="${escapeHtml(circuit.track.name)} circuit" aria-pressed="${pressed}">
        <span class="circuit-card-meta"><span>${circuit.number} · ${circuit.difficulty}</span><span class="circuit-length">${Math.round(circuit.track.length)} m</span></span><span class="circuit-visual">${art}<svg viewBox="0 0 180 92" aria-hidden="true"><path class="circuit-map-edge" d="${path}"/><path class="circuit-map-line" d="${path}"/></svg>${order ? `<span class="circuit-order" aria-hidden="true">${order}</span>` : ''}</span><strong>${escapeHtml(circuit.track.name)}</strong>
      </button>`;
}

/** Circuit cards for the given ids (unknown ids are skipped), each with data-pick="<id>". */
export function circuitPickerMarkup(ids: readonly string[], selected: readonly string[], label = 'Circuit') {
  const known = ids.map(id => circuits.find(c => c.id === id)).filter((c): c is CircuitDefinition => !!c);
  return `<div class="circuit-options" role="group" aria-label="${escapeHtml(label)}">${known.map(c => {
    const at = selected.indexOf(c.id);
    return circuitCardMarkup(c, at >= 0, `data-pick="${c.id}"`, selected.length > 1 && at >= 0 ? at + 1 : undefined);
  }).join('')}</div>`;
}

/** The 1–N lap buttons (data-laps). */
export const lapButtonsMarkup = (selected: number, max = 6, label = 'Race laps') =>
  `<div class="segmented lap-options" role="group" aria-label="${escapeHtml(label)}">${Array.from({ length: max }, (_, i) => i + 1).map(n => `<button type="button" data-laps="${n}" aria-label="${lapsText(n)}" aria-pressed="${selected === n}">${n}</button>`).join('')}</div>`;

/** A row of segmented choices (data-choice). */
export const segmentedMarkup = (choices: readonly { value: string; label: string }[], selected: string, label: string) =>
  `<div class="segmented" role="group" aria-label="${escapeHtml(label)}">${choices.map(c => `<button type="button" data-choice="${escapeHtml(c.value)}" aria-pressed="${c.value === selected}">${escapeHtml(c.label)}</button>`).join('')}</div>`;

/** One driver card: name field and paint swatches (data-paint), as on Race Setup. */
export function driverCardMarkup(driver: { name: string; paint: string }, finishes: readonly { id: string; name: string; color: string }[], number = 1) {
  const finish = finishes.find(f => f.id === driver.paint) ?? finishes[0];
  return `<section class="driver-card" aria-label="Your driver" style="--driver-paint:${finish?.color ?? '#8a96a3'}">
      <div class="driver-card-top"><span class="driver-card-number">${String(number).padStart(2, '0')}</span><input class="driver-name-input" data-driver-name aria-label="Driver name" value="${escapeHtml(driver.name)}" maxlength="18" autocomplete="nickname" autocapitalize="words" spellcheck="false" enterkeyhint="done"></div>
      <div class="paint-options" role="group" aria-label="Car color">${finishes.map(p => `<button type="button" class="paint-swatch" data-paint="${p.id}" aria-label="${escapeHtml(p.name)}" title="${escapeHtml(p.name)}" aria-pressed="${p.id === finish?.id}" style="--swatch:${p.color}"><span></span></button>`).join('')}</div>
      <div class="paint-caption"><span data-paint-name>${escapeHtml(finish?.name ?? '')}</span><span>Online driver</span></div>
    </section>`;
}

/** Parses trusted markup from this module into an element. */
export function fromMarkup<T extends Element = HTMLElement>(markup: string): T {
  const template = document.createElement('template'); template.innerHTML = markup.trim();
  return template.content.firstElementChild as T;
}

/** Wires a driver card: typing and swatch taps update the card; `read` returns the cleaned choice. */
export function wireDriverCard(card: HTMLElement, finishes: readonly { id: string; name: string; color: string }[], changed?: (field: 'name' | 'paint') => void) {
  const name = card.querySelector<HTMLInputElement>('[data-driver-name]')!;
  let paint = card.querySelector<HTMLElement>('.paint-swatch[aria-pressed="true"]')?.dataset.paint ?? finishes[0]?.id ?? '';
  card.querySelector('.paint-options')!.addEventListener('click', e => {
    const swatch = (e.target as Element).closest<HTMLElement>('.paint-swatch'); if (!swatch) return;
    paint = swatch.dataset.paint!;
    card.querySelectorAll('.paint-swatch').forEach(s => s.setAttribute('aria-pressed', String(s === swatch)));
    const finish = finishes.find(f => f.id === paint);
    if (finish) { card.style.setProperty('--driver-paint', finish.color); card.querySelector('[data-paint-name]')!.textContent = finish.name; }
    changed?.('paint');
  });
  name.addEventListener('input', () => changed?.('name'));
  return { name, paint: () => paint };
}

/** Marks the pressed button of a group by a data attribute value. */
export function pressOne(group: Element, attribute: string, value: string) {
  group.querySelectorAll<HTMLElement>(`[${attribute}]`).forEach(b => b.setAttribute('aria-pressed', String(b.getAttribute(attribute) === value)));
}

/** Pick an available circuit other than the one already selected when possible. */
export function pickRandomCircuit<T>(circuits: readonly T[], current: string, id: (circuit: T) => string): T | undefined {
  const alternatives = circuits.filter(circuit => id(circuit) !== current);
  const pool = alternatives.length ? alternatives : circuits;
  return pool[Math.floor(Math.random() * pool.length)];
}
