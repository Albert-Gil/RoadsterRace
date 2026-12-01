/**
 * Shared screen transition (plan §7, B19 4.4): one CSS fade/slide (`.screen-enter`, opacity + transform over
 * `--motion-ms`), none with reduced motion. The class is restarted per call and dropped on the element's own `animationend` (one handler); an element
 * removed or a dialog closed mid-transition keeps no timers, and the next call restarts it cleanly.
 */
export function enterTransition(element: HTMLElement, reduced = matchMedia('(prefers-reduced-motion: reduce)').matches) {
  element.classList.remove('screen-enter');
  if (reduced) return false;
  void element.offsetWidth; // restart the animation
  element.classList.add('screen-enter');
  if (!cleanups.has(element)) {
    // One handler per element, for its own animation only (a descendant's animationend bubbles here too).
    const end = (e: Event) => { if (e.target === element) element.classList.remove('screen-enter'); };
    cleanups.add(element); element.addEventListener('animationend', end);
  }
  return true;
}
const cleanups = new WeakSet<HTMLElement>();
