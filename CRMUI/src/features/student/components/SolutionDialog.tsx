import { useTranslation } from 'react-i18next';
import { Dialog, DialogContent, DialogDescription, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import type { Bookmark } from '@/types';

export interface SolutionDialogProps {
  bookmark: Bookmark | null;
  onClose: () => void;
}

export function SolutionDialog({ bookmark, onClose }: SolutionDialogProps) {
  const { t } = useTranslation();

  return (
    <Dialog open={bookmark !== null} onOpenChange={(open) => (open ? undefined : onClose())}>
      <DialogContent>
        {bookmark ? (
          <>
            <DialogHeader>
              <DialogTitle>{t('student.bookmarks.solutionTitle')}</DialogTitle>
              <DialogDescription>
                {bookmark.subject} · {bookmark.topic} · {bookmark.source}
              </DialogDescription>
            </DialogHeader>
            <p className="leading-6">{bookmark.stemPreview}</p>
            <div className="rounded-xl bg-success-soft p-3 text-sm">
              <p className="font-bold text-success-text">{t('student.bookmarks.correctAnswer')}</p>
              <p className="mt-0.5 font-semibold">{bookmark.correctAnswer}</p>
            </div>
            <p className="text-sm leading-6 text-muted-foreground">{bookmark.solution}</p>
          </>
        ) : null}
      </DialogContent>
    </Dialog>
  );
}
