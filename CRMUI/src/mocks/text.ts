/** Question text without markup, for previews. Formulas are written out as plain text. */
const entities: Record<string, string> = { '&amp;': '&', '&lt;': '<', '&gt;': '>', '&quot;': '"', '&#39;': "'", '&nbsp;': ' ' };

const symbols: Record<string, string> = {
  to: '→',
  infty: '∞',
  pi: 'π',
  theta: 'θ',
  alpha: 'α',
  beta: 'β',
  gamma: 'γ',
  lambda: 'λ',
  mu: 'μ',
  omega: 'ω',
  Omega: 'Ω',
  Delta: 'Δ',
  int: '∫',
  sum: 'Σ',
  leq: '≤',
  le: '≤',
  geq: '≥',
  ge: '≥',
  neq: '≠',
  pm: '±',
  circ: '°',
  cdot: '·',
  times: '×',
};

/** Formulas as readable text, for places that cannot typeset maths: a table cell or a bookmark card. */
export function latexAsText(latex: string): string {
  return latex
    .replace(/\\[dt]?frac\{([^{}]*)\}\{([^{}]*)\}/g, '$1 / $2')
    .replace(/\\sqrt\{([^{}]*)\}/g, '√$1')
    .replace(/_\{([^{}]*)\}/g, ' $1')
    .replace(/\^\{([^{}]*)\}/g, '^$1')
    .replace(/\\([a-zA-Z]+)/g, (_, name: string) => symbols[name] ?? (['sin', 'cos', 'tan', 'log', 'ln', 'lim', 'max', 'min'].includes(name) ? name : ''))
    .replace(/[{}]/g, '')
    .replace(/\^2/g, '²')
    .replace(/\s+/g, ' ')
    .trim();
}

export function plainText(html: string): string {
  return html
    .replace(/<span data-latex="([^"]*)"><\/span>/g, (_, latex: string) => latexAsText(latex.replace(/&quot;|&amp;|&lt;/g, (entity) => entities[entity] ?? entity)))
    .replace(/<[^>]+>/g, ' ')
    .replace(/&[a-z#0-9]+;/g, (entity) => entities[entity] ?? entity)
    .replace(/\s+/g, ' ')
    .trim();
}

