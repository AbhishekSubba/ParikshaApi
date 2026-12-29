/**
 * Turns question text (HTML written by a teacher) into HTML that is safe to put on the page.
 *
 * Only a short list of tags is kept, every attribute is dropped, and each formula placeholder
 * <span data-latex="..."> is replaced by typeset maths. The maths is made by a function passed in,
 * so this file does not depend on KaTeX and can be tested on its own.
 */
const ALLOWED_TAGS = new Set(['P', 'BR', 'B', 'STRONG', 'I', 'EM', 'U', 'SUB', 'SUP', 'SPAN', 'UL', 'OL', 'LI', 'CODE']);

export type MathRenderer = (latex: string) => string;

function clean(node: Node, doc: Document, renderMath: MathRenderer): void {
  for (const child of Array.from(node.childNodes)) {
    if (child.nodeType === Node.TEXT_NODE) continue;
    if (child.nodeType !== Node.ELEMENT_NODE) {
      child.parentNode?.removeChild(child);
      continue;
    }
    const element = child as Element;
    const tag = element.tagName.toUpperCase();

    if (tag === 'SPAN' && element.hasAttribute('data-latex')) {
      const latex = element.getAttribute('data-latex') ?? '';
      const holder = doc.createElement('span');
      holder.className = 'math';
      holder.innerHTML = renderMath(latex);
      element.replaceWith(holder);
      continue;
    }

    if (!ALLOWED_TAGS.has(tag)) {
      // Keep the words, drop the tag. Script and style are dropped with their contents.
      if (tag === 'SCRIPT' || tag === 'STYLE') {
        element.remove();
        continue;
      }
      clean(element, doc, renderMath);
      element.replaceWith(...Array.from(element.childNodes));
      continue;
    }

    for (const name of element.getAttributeNames()) element.removeAttribute(name);
    clean(element, doc, renderMath);
  }
}

export function toSafeHtml(html: string, renderMath: MathRenderer): string {
  const doc = new DOMParser().parseFromString(`<body>${html}</body>`, 'text/html');
  clean(doc.body, doc, renderMath);
  return doc.body.innerHTML;
}

/** The words of a piece of question text, without tags or formulas. Used for screen reader labels. */
export function toPlainText(html: string): string {
  const doc = new DOMParser().parseFromString(`<body>${html}</body>`, 'text/html');
  for (const holder of Array.from(doc.body.querySelectorAll('[data-latex]'))) {
    holder.replaceWith(doc.createTextNode(holder.getAttribute('data-latex') ?? ''));
  }
  return (doc.body.textContent ?? '').replace(/\s+/g, ' ').trim();
}
