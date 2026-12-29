import { useTranslation } from 'react-i18next';
import { AlertTriangle, Check, Circle } from 'lucide-react';
import { cn } from '@/lib/cn';
import type { ChecklistItem } from '@/lib/questionRules';

export interface PublishChecklistProps {
  items: ChecklistItem[];
  /** After a failed publish, the items that are not done are shown in the warning colour. */
  highlightMissing: boolean;
}

/** What the question still needs before it can be published. The server checks the same rules. */
export function PublishChecklist({ items, highlightMissing }: PublishChecklistProps) {
  const { t } = useTranslation();
  const remaining = items.filter((item) => !item.done).length;

  return (
    <section aria-labelledby="checklist-title" className="space-y-2">
      <h2 id="checklist-title" className="text-base font-bold">
        {t('admin.editor.checklistTitle')}
      </h2>
      <p className="text-xs text-muted-foreground" aria-live="polite">
        {remaining === 0 ? t('admin.editor.checklistReady') : t('admin.editor.checklistRemaining', { count: remaining })}
      </p>

      <ul className="space-y-1.5">
        {items.map((item) => {
          const missing = !item.done && highlightMissing;
          return (
            <li
              key={item.id}
              className={cn('flex items-start gap-2 rounded-xl px-3 py-2 text-sm', item.done ? 'bg-success-soft text-success-text' : missing ? 'bg-warning-soft text-warning-text' : 'bg-muted text-foreground')}
            >
              {item.done ? <Check className="mt-0.5 size-4 shrink-0" aria-hidden="true" /> : missing ? <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" /> : <Circle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />}
              <span>
                <span className="sr-only">{item.done ? t('admin.editor.done') : t('admin.editor.todo')}: </span>
                {t(`admin.editor.check.${item.id}`)}
              </span>
            </li>
          );
        })}
        <li className="flex items-start gap-2 rounded-xl bg-warning-soft px-3 py-2 text-sm text-warning-text">
          <AlertTriangle className="mt-0.5 size-4 shrink-0" aria-hidden="true" />
          <span>
            <span className="sr-only">{t('admin.editor.reminder')}: </span>
            {t('admin.editor.reviewNote')}
          </span>
        </li>
      </ul>
    </section>
  );
}
