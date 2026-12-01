/**
 * Shared screen transition (plan §7, B19 4.4): one CSS fade/slide (`.screen-enter`, opacity + transform over
 * `--motion-ms`), none with reduced motion. The class is restarted per call and dropped on `animationend`; an element
 * removed or a dialog closed mid-transition keeps no timers, and the next call restarts it cleanly.
 */
export function enterTransition(element: HTMLElement, reduced = matchMedia('(prefers-reduced-motion: reduce)').matches) {
  element.classList.remove('screen-enter');
  if (reduced) return false;
  void element.offsetWidth; // restart the animation
  element.classList.add('screen-enter');
  element.addEventListener('animationend', () => element.classList.remove('screen-enter'), { once: true });
  return true;
}
