import { useTranslation } from 'react-i18next';
import { Archive, Copy, FolderInput, ListPlus, X } from 'lucide-react';
import { Button } from '@/components/ui/button';

export interface SelectionBarProps {
  count: number;
  busy: boolean;
  onAddToTest: () => void;
  onChangeTopic: () => void;
  onDuplicate: () => void;
  onArchive: () => void;
  onClear: () => void;
}

/** Appears above the table when rows are ticked. It says how many are chosen and what can be done with them. */
export function SelectionBar({ count, busy, onAddToTest, onChangeTopic, onDuplicate, onArchive, onClear }: SelectionBarProps) {
  const { t } = useTranslation();

  return (
    <div role="region" aria-label={t('admin.questions.selection.label')} className="flex flex-wrap items-center gap-2 rounded-2xl border-2 border-primary bg-primary-soft p-3">
      <p className="tabular mr-1 text-sm font-bold text-primary-text" aria-live="polite">
        {t('common.selected', { count })}
      </p>
      <Button size="sm" onClick={onAddToTest} disabled={busy}>
        <ListPlus aria-hidden="true" />
        {t('admin.questions.selection.addToTest')}
      </Button>
      <Button size="sm" variant="secondary" onClick={onChangeTopic} disabled={busy}>
        <FolderInput aria-hidden="true" />
        {t('admin.questions.selection.changeTopic')}
      </Button>
      <Button size="sm" variant="secondary" onClick={onDuplicate} disabled={busy}>
        <Copy aria-hidden="true" />
        {t('admin.questions.selection.duplicate')}
      </Button>
      <Button size="sm" variant="secondary" onClick={onArchive} disabled={busy}>
        <Archive aria-hidden="true" />
        {t('admin.questions.selection.archive')}
      </Button>
      <Button size="sm" variant="ghost" onClick={onClear} className="ml-auto">
        <X aria-hidden="true" />
        {t('admin.questions.selection.clear')}
      </Button>
    </div>
  );
}
