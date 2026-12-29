import type { TFunction } from 'i18next';
import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CheckCircle2, ChevronRight } from 'lucide-react';
import { Card } from '@/components/ui/card';
import { formatDate } from '@/lib/format';
import type { AttentionItem } from '@/types';

export interface AttentionListProps {
  items: AttentionItem[];
}

interface Sentence {
  title: string;
  detail: string;
}

/** Turns one thing that needs a look into the two lines the person reads. */
function sentenceFor(item: AttentionItem, t: TFunction): Sentence {
  switch (item.kind) {
    case 'import-errors':
      return { title: t('admin.dashboard.attention.importErrors', { count: item.count }), detail: t('admin.dashboard.attention.importErrorsHint') };
    case 'reported-questions':
      return { title: t('admin.dashboard.attention.reported', { count: item.count }), detail: t('admin.dashboard.attention.reportedHint') };
    case 'test-incomplete':
      return {
        title: item.section
          ? t('admin.dashboard.attention.incomplete', { count: item.count, test: item.subject ?? '', section: item.section })
          : t('admin.dashboard.attention.incompleteAny', { count: item.count, test: item.subject ?? '' }),
        detail: item.opensAt ? t('admin.dashboard.attention.incompleteHint', { date: formatDate(item.opensAt) }) : t('admin.dashboard.attention.incompleteNoDate'),
      };
    case 'draft-tests':
      return { title: t('admin.dashboard.attention.drafts', { count: item.count }), detail: t('admin.dashboard.attention.draftsHint', { name: item.subject ?? '' }) };
  }
}

export function AttentionList({ items }: AttentionListProps) {
  const { t } = useTranslation();

  return (
    <Card role="region" aria-labelledby="attention-title" className="overflow-hidden">
      <h2 id="attention-title" className="p-4 text-base font-bold sm:px-5">
        {t('admin.dashboard.attention.title')}
      </h2>

      {items.length === 0 ? (
        <div className="flex items-center gap-2 border-t px-4 py-6 text-sm text-muted-foreground sm:px-5">
          <CheckCircle2 className="size-5 shrink-0 text-success-text" aria-hidden="true" />
          {t('admin.dashboard.attention.none')}
        </div>
      ) : (
        <ul className="divide-y border-t">
          {items.map((item) => {
            const sentence = sentenceFor(item, t);
            return (
              <li key={item.id}>
                <Link to={item.to} className="flex items-center gap-3 px-4 py-3 hover:bg-muted sm:px-5">
                  <span className="min-w-0 flex-1">
                    <span className="block text-sm font-semibold">{sentence.title}</span>
                    <span className="block text-xs text-muted-foreground">{sentence.detail}</span>
                  </span>
                  <ChevronRight className="size-4 shrink-0 text-muted-foreground" aria-hidden="true" />
                </Link>
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}
