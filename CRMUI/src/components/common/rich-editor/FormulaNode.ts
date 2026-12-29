import { Node, mergeAttributes } from '@tiptap/core';
import katex from 'katex';

export interface FormulaOptions {
  /** Called when the person double-clicks a formula, so the screen can open the formula dialog. */
  onEdit: ((position: number, latex: string) => void) | undefined;
}

/**
 * A formula inside a line of text. It is stored as <span data-latex="..."></span>, the same form the question
 * screens read, and shown here as typeset maths. The formula is one unit: the cursor moves over it, and it is
 * changed through the formula dialog and never by typing into it.
 */
export const Formula = Node.create<FormulaOptions>({
  name: 'formula',
  group: 'inline',
  inline: true,
  atom: true,
  selectable: true,
  draggable: false,

  addOptions() {
    return { onEdit: undefined };
  },

  addAttributes() {
    return {
      latex: {
        default: '',
        parseHTML: (element: HTMLElement) => element.getAttribute('data-latex') ?? '',
        renderHTML: (attributes: Record<string, unknown>) => ({ 'data-latex': String(attributes.latex ?? '') }),
      },
    };
  },

  parseHTML() {
    return [{ tag: 'span[data-latex]' }];
  },

  renderHTML({ HTMLAttributes }) {
    return ['span', mergeAttributes(HTMLAttributes)];
  },

  addNodeView() {
    const { onEdit } = this.options;
    return ({ node, getPos }) => {
      const dom = document.createElement('span');
      dom.className = 'formula-node';
      dom.setAttribute('contenteditable', 'false');
      let latex = String(node.attrs.latex ?? '');

      const draw = (): void => {
        dom.setAttribute('title', latex);
        try {
          katex.render(latex, dom, { throwOnError: false, output: 'htmlAndMathml' });
        } catch {
          dom.textContent = latex;
        }
      };
      draw();

      dom.addEventListener('dblclick', () => {
        const position = getPos();
        if (typeof position === 'number') onEdit?.(position, latex);
      });

      return {
        dom,
        update: (updated) => {
          if (updated.type.name !== 'formula') return false;
          latex = String(updated.attrs.latex ?? '');
          draw();
          return true;
        },
      };
    };
  },
});
