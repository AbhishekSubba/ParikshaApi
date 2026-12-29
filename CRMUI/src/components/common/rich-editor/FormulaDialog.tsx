import { useEffect, useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import katex from 'katex';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';

export interface FormulaDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** The formula being changed. Empty for a new one. */
  initialLatex: string;
  onSubmit: (latex: string) => void;
}

/** Common pieces, so a teacher does not need to remember the commands. Each one is typed into the box at the cursor. */
const snippets: { id: string; label: string; latex: string }[] = [
  { id: 'fraction', label: 'a/b', latex: '\\frac{a}{b}' },
  { id: 'root', label: '√', latex: '\\sqrt{x}' },
  { id: 'power', label: 'xⁿ', latex: 'x^{n}' },
  { id: 'sub', label: 'xₙ', latex: 'x_{n}' },
  { id: 'integral', label: '∫', latex: '\\int_{a}^{b} f(x)\\,dx' },
  { id: 'sum', label: 'Σ', latex: '\\sum_{k=1}^{n} k' },
  { id: 'limit', label: 'lim', latex: '\\lim_{x \\to 0}' },
  { id: 'greek', label: 'α β θ π', latex: '\\alpha\\ \\beta\\ \\theta\\ \\pi' },
];

function typeset(latex: string): { html: string; error: string | null } {
  if (latex.trim().length === 0) return { html: '', error: null };
  try {
    return { html: katex.renderToString(latex, { throwOnError: true, output: 'htmlAndMathml' }), error: null };
  } catch (error) {
    return { html: '', error: error instanceof Error ? error.message.replace(/^KaTeX parse error:\s*/, '') : 'Invalid formula' };
  }
}

export function FormulaDialog({ open, onOpenChange, initialLatex, onSubmit }: FormulaDialogProps) {
  const { t } = useTranslation();
  const [latex, setLatex] = useState(initialLatex);

  useEffect(() => {
    if (open) setLatex(initialLatex);
  }, [open, initialLatex]);

  const preview = useMemo(() => typeset(latex), [latex]);
  const canInsert = latex.trim().length > 0 && preview.error === null;
  const isEdit = initialLatex.length > 0;

  function insertSnippet(snippet: string): void {
    setLatex((current) => (current.trim().length === 0 ? snippet : `${current} ${snippet}`));
  }

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-lg">
        <DialogHeader>
          <DialogTitle>{isEdit ? t('admin.editor.formula.editTitle') : t('admin.editor.formula.title')}</DialogTitle>
          <DialogDescription>{t('admin.editor.formula.description')}</DialogDescription>
        </DialogHeader>

        <div className="space-y-4">
          <div className="space-y-1.5">
            <Label htmlFor="formula-latex">{t('admin.editor.formula.label')}</Label>
            <Textarea
              id="formula-latex"
              value={latex}
              onChange={(event) => setLatex(event.target.value)}
              rows={3}
              spellCheck={false}
              className="font-mono"
              invalid={preview.error !== null}
              aria-describedby="formula-help"
              placeholder="\frac{1}{2} m v^2"
            />
            <p id="formula-help" className="text-xs text-muted-foreground">
              {t('admin.editor.formula.help')}
            </p>
          </div>

          <div role="group" aria-label={t('admin.editor.formula.snippets')} className="flex flex-wrap gap-2">
            {snippets.map((snippet) => (
              <Button key={snippet.id} type="button" variant="secondary" size="sm" onClick={() => insertSnippet(snippet.latex)} aria-label={t(`admin.editor.formula.snippet.${snippet.id}`)}>
                {snippet.label}
              </Button>
            ))}
          </div>

          <div className="space-y-1.5">
            <p className="text-sm font-semibold">{t('admin.editor.formula.preview')}</p>
            <div className="flex min-h-16 items-center rounded-xl border bg-muted px-4 py-3 text-lg" aria-live="polite">
              {preview.error ? (
                <p className="text-sm text-destructive-text">
                  {t('admin.editor.formula.invalid')} <span className="font-mono text-xs">{preview.error}</span>
                </p>
              ) : preview.html ? (
                <span dangerouslySetInnerHTML={{ __html: preview.html }} />
              ) : (
                <span className="text-sm text-muted-foreground">{t('admin.editor.formula.previewEmpty')}</span>
              )}
            </div>
          </div>
        </div>

        <DialogFooter>
          <Button type="button" variant="secondary" onClick={() => onOpenChange(false)}>
            {t('common.cancel')}
          </Button>
          <Button
            type="button"
            disabled={!canInsert}
            onClick={() => {
              onSubmit(latex.trim());
              onOpenChange(false);
            }}
          >
            {isEdit ? t('admin.editor.formula.update') : t('admin.editor.formula.insert')}
          </Button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}
