/** Moves the page to one part of the result and puts the keyboard cursor there too. */
export function scrollToSection(id: string): void {
  const target = document.getElementById(id);
  if (!target) return;
  const calm = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  target.scrollIntoView({ behavior: calm ? 'auto' : 'smooth', block: 'start' });
  target.focus({ preventScroll: true });
}
