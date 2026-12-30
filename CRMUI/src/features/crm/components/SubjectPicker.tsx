import { useTranslation } from 'react-i18next';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Skeleton } from '@/components/ui/skeleton';
import type { Id } from '@/types';
import { useSubjectChoices } from '../queries';

export interface SubjectPickerProps {
  value: readonly Id[];
  onChange: (next: Id[]) => void;
  disabled?: boolean;
}

/** The subjects a teacher makes tests of, as checkboxes under each exam. */
export function SubjectPicker({ value, onChange, disabled = false }: SubjectPickerProps) {
  const { t } = useTranslation();
  const choices = useSubjectChoices();

  return (
    <fieldset className="space-y-2" disabled={disabled}>
      <legend className="text-sm font-semibold">{t('crm.staff.subjects')}</legend>
      <p className="text-xs text-muted-foreground">{t('crm.staff.subjectsHint')}</p>
      {choices.isPending ? <Skeleton className="h-32 rounded-xl" /> : null}
      {choices.isError ? (
        <div role="alert" className="flex flex-wrap items-center gap-2 text-sm font-semibold text-destructive-text">
          {errorMessage(choices.error)}
          <Button size="sm" variant="secondary" onClick={() => void choices.refetch()}>
            {t('common.retry')}
          </Button>
        </div>
      ) : null}
      {choices.data ? (
        <div className="max-h-64 space-y-3 overflow-y-auto rounded-xl border p-3">
          {choices.data.map((group) => (
            <div key={group.exam} role="group" aria-label={t(`exam.family.${group.exam}`)}>
              <p className="text-xs font-bold text-muted-foreground">{t(`exam.family.${group.exam}`)}</p>
              <div className="flex flex-wrap gap-x-5">
                {group.subjects.map((subject) => (
                  <label key={subject.id} className="flex min-h-11 cursor-pointer items-center gap-2 text-sm">
                    <Checkbox
                      checked={value.includes(subject.id)}
                      onChange={() => onChange(value.includes(subject.id) ? value.filter((id) => id !== subject.id) : [...value, subject.id])}
                    />
                    {subject.name}
                  </label>
                ))}
              </div>
            </div>
          ))}
        </div>
      ) : null}
    </fieldset>
  );
}
