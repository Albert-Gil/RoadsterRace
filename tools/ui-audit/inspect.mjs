// RESP-01: runs inside the page (pass to page.evaluate). Reports, for the visible screen:
//  - word-split: a single word broken across lines (never allowed);
//  - wrapped: a short control label (≤ 4 words in a button, label, heading, chip, segmented option, table cell)
//    on two or more lines;
//  - clipped: a control whose content overflows its box;
//  - offscreen: a control outside the viewport horizontally (vertical scroll areas are allowed);
//  - small-target: a button smaller than 44 × 44 CSS px (text links excepted);
//  - page-overflow: the page scrolls sideways.
// Elements inside [data-audit-ignore] are skipped (decorative or deliberately multi-line).
export function inspectLayout() {
  const findings = [], vw = innerWidth;
  const visible = el => { const r = el.getBoundingClientRect(), s = getComputedStyle(el); return r.width > 0 && r.height > 0 && s.visibility !== "hidden" && s.display !== "none" && +s.opacity > 0.05; };
  const skip = el => !!el.closest("[hidden], [aria-hidden=true], script, style, [data-audit-ignore], dialog:not([open])");
  const label = el => (el.getAttribute("aria-label") || el.textContent || "").replace(/\s+/g, " ").trim().slice(0, 60);
  const walker = document.createTreeWalker(document.body, NodeFilter.SHOW_TEXT);
  for (let node = walker.nextNode(); node; node = walker.nextNode()) {
    const text = node.textContent.replace(/\s+/g, " ").trim(), el = node.parentElement;
    if (!text || !el || skip(el) || !visible(el)) continue;
    const range = document.createRange(); range.selectNodeContents(node);
    const tops = new Set([...range.getClientRects()].filter(r => r.width > 1).map(r => Math.round(r.top / 2)));
    if (tops.size < 2) continue;
    // A word broken inside itself (e.g. PRIVA/TE) is always a finding, whatever the element.
    const raw = node.textContent, split = [];
    for (const m of raw.matchAll(/\S+/g)) {
      const word = document.createRange(); word.setStart(node, m.index); word.setEnd(node, m.index + m[0].length);
      if (new Set([...word.getClientRects()].filter(r => r.width > 1).map(r => Math.round(r.top / 2))).size > 1) split.push(m[0]);
    }
    if (split.length) { findings.push({ kind: "word-split", text: split.join(" ").slice(0, 60), lines: tops.size }); continue; }
    const words = text.split(" ").length, control = el.closest("button, [role=button], label, h1, h2, h3, .segmented, .tag, .chip, .setting-name, th, td, .circuit-card");
    if (control && words <= 4) findings.push({ kind: "wrapped", text: text.slice(0, 60), lines: tops.size });
  }
  for (const el of document.querySelectorAll("button, [role=button], a[href]")) {
    if (skip(el) || !visible(el)) continue;
    const r = el.getBoundingClientRect(), text = label(el), style = getComputedStyle(el);
    if (el.scrollWidth > el.clientWidth + 1 && style.overflowX !== "visible" && style.overflowX !== "auto" && style.overflowX !== "scroll") findings.push({ kind: "clipped", text });
    const scroller = el.closest(".setup-scroll, [data-scroll-x], .circuit-picker, .circuit-list, .settings-body, .paddock-body");
    if ((r.right > vw + 1 || r.left < -1) && !scroller) findings.push({ kind: "offscreen", text, rect: [Math.round(r.left), Math.round(r.top), Math.round(r.width), Math.round(r.height)] });
    if ((r.width + 0.75 < 44 || r.height + 0.75 < 44) && !el.matches(".text-button, a") && !el.closest(".text-button")) findings.push({ kind: "small-target", text, size: [Math.round(r.width), Math.round(r.height)] });
  }
  if (document.documentElement.scrollWidth > vw + 1) findings.push({ kind: "page-overflow", width: document.documentElement.scrollWidth });
  return findings;
}
