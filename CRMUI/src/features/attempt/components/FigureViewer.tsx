import { useTranslation } from 'react-i18next';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle, DialogTrigger } from '@/components/ui/dialog';
import type { QuestionFigure } from '@/types';

/** A small picture with a button that opens it large, so detail in a diagram is never lost on a phone. */
export function FigureViewer({ figure }: { figure: QuestionFigure }) {
  const { t } = useTranslation();

  return (
    <figure className="flex flex-col gap-1 self-start">
      <Dialog>
        <DialogTrigger asChild>
          <button
            type="button"
            aria-label={`${figure.alt}. ${t('exam.attempt.enlargeFigure')}`}
            className="rounded-xl border bg-muted p-1.5"
          >
            <img src={figure.src} alt="" className="h-24 w-auto rounded-lg bg-white" />
          </button>
        </DialogTrigger>
        <DialogContent className="max-w-2xl">
          <DialogHeader>
            <DialogTitle>{figure.caption ?? t('exam.attempt.figure')}</DialogTitle>
            <DialogDescription className="sr-only">{figure.alt}</DialogDescription>
          </DialogHeader>
          <img src={figure.src} alt={figure.alt} className="w-full rounded-xl bg-white" />
        </DialogContent>
      </Dialog>
      <figcaption className="text-xs text-muted-foreground">
        {figure.caption ? `${figure.caption} · ` : ''}
        {t('exam.attempt.tapToEnlarge')}
      </figcaption>
    </figure>
  );
}
