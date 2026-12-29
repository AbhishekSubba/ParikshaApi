import { useTranslation } from 'react-i18next';
import { Check, Minus, Trash2, X } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import type { Bookmark } from '@/types';

const outcomeBadge = {
  correct: { tone: 'success', Icon: Check },
  wrong: { tone: 'destructive', Icon: X },
  skipped: { tone: 'warning', Icon: Minus },
} as const;

export interface BookmarkCardProps {
  bookmark: Bookmark;
  onViewSolution: (bookmark: Bookmark) => void;
  onRemove: (bookmark: Bookmark) => void;
}

export function BookmarkCard({ bookmark, onViewSolution, onRemove }: BookmarkCardProps) {
  const { t } = useTranslation();
  const { tone, Icon } = outcomeBadge[bookmark.outcome];

  return (
    <article className="space-y-3 rounded-2xl border bg-card p-4 text-foreground sm:p-5">
      <div className="flex flex-wrap items-center gap-2">
        <Badge tone="primary">{bookmark.subject}</Badge>
        <Badge tone={tone}>
          <Icon className="size-3" aria-hidden="true" />
          {t(`student.bookmarks.outcome.${bookmark.outcome}`)}
        </Badge>
        <span className="text-xs text-muted-foreground">{bookmark.topic}</span>
      </div>
      <p className="text-base leading-6">{bookmark.stemPreview}</p>
      <p className="text-[13px] text-muted-foreground">{bookmark.source}</p>
      <div className="flex flex-wrap items-center gap-2">
        <Button variant="secondary" onClick={() => onViewSolution(bookmark)}>
          {t('student.bookmarks.viewSolution')}
          <span className="sr-only">: {bookmark.source}</span>
        </Button>
        <Button variant="ghost" size="icon" onClick={() => onRemove(bookmark)} aria-label={`${t('student.bookmarks.remove')}: ${bookmark.source}`} title={t('student.bookmarks.remove')}>
          <Trash2 className="size-5" aria-hidden="true" />
        </Button>
      </div>
    </article>
  );
}
