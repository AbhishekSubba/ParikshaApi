import { useTranslation } from 'react-i18next';
import { Card } from '@/components/ui/card';
import { Checkbox } from '@/components/ui/checkbox';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { examPresets } from '@/config/exams';
import type { ExamId, SeriesOption, TestDraft } from '@/types';
import { hasQuestions, type FieldKey } from '../lib/draft';
import { fromLocalInput, toLocalInput } from '../lib/istInput';

export interface DetailsCardProps {
  draft: TestDraft;
  seriesOptions: SeriesOption[] | undefined;
  errors: Partial<Record<FieldKey, string>>;
  disabled: boolean;
  onChange: (patch: Partial<TestDraft>) => void;
  onExamChange: (exam: ExamId) => void;
}

function Problem({ id, message }: { id: string; message: string | undefined }) {
  const { t } = useTranslation();
  if (!message) return null;
  return (
    <p id={id} role="alert" className="text-sm font-semibold text-destructive-text">
      {t(message)}
    </p>
  );
}

const languageIds = ['en', 'hi'] as const;

export function DetailsCard({ draft, seriesOptions, errors, disabled, onChange, onExamChange }: DetailsCardProps) {
  const { t } = useTranslation();
  const patternLocked = hasQuestions(draft.sections);
  const seriesForExam = (seriesOptions ?? []).filter((option) => option.exam === draft.exam);

  function toggleLanguage(language: (typeof languageIds)[number]): void {
    const next = draft.languages.includes(language) ? draft.languages.filter((item) => item !== language) : [...draft.languages, language];
    onChange({ languages: next });
  }

  return (
    <Card className="space-y-4 p-4 sm:p-5">
      <h2 className="text-base font-bold">{t('admin.tests.details')}</h2>

      <div className="grid gap-4 sm:grid-cols-2">
        <div className="space-y-1.5 sm:col-span-2">
          <Label htmlFor="test-name">{t('admin.tests.name')}</Label>
          <Input
            id="test-name"
            value={draft.name}
            disabled={disabled}
            maxLength={110}
            invalid={Boolean(errors.name)}
            aria-describedby={errors.name ? 'test-name-error' : undefined}
            placeholder={t('admin.tests.namePlaceholder')}
            onChange={(event) => onChange({ name: event.target.value })}
          />
          <Problem id="test-name-error" message={errors.name} />
        </div>

        <div className="space-y-1.5">
          <Label htmlFor="test-pattern">{t('admin.tests.pattern')}</Label>
          <Select
            id="test-pattern"
            value={draft.exam}
            disabled={disabled || patternLocked}
            aria-describedby={patternLocked ? 'test-pattern-help' : undefined}
            onChange={(event) => {
              const chosen = examPresets.find((preset) => preset.id === event.target.value);
              if (chosen) onExamChange(chosen.id);
            }}
          >
            {examPresets.map((preset) => (
              <option key={preset.id} value={preset.id}>
                {t('admin.tests.patternOption', { name: preset.name, count: preset.totalQuestions })}
              </option>
            ))}
          </Select>
          {patternLocked && !disabled ? (
            <p id="test-pattern-help" className="text-xs text-muted-foreground">
              {t('admin.tests.patternLocked')}
            </p>
          ) : null}
        </div>

        <div className="space-y-1.5">
          <Label htmlFor="test-series">{t('admin.tests.series')}</Label>
          <Select
            id="test-series"
            value={draft.seriesId}
            disabled={disabled || !seriesOptions}
            invalid={Boolean(errors.series)}
            aria-describedby={errors.series ? 'test-series-error' : seriesForExam.length === 0 && seriesOptions ? 'test-series-help' : undefined}
            onChange={(event) => onChange({ seriesId: event.target.value })}
          >
            <option value="">{t('admin.tests.chooseSeries')}</option>
            {seriesForExam.map((option) => (
              <option key={option.id} value={option.id}>
                {option.name}
              </option>
            ))}
          </Select>
          <Problem id="test-series-error" message={errors.series} />
          {seriesOptions && seriesForExam.length === 0 ? (
            <p id="test-series-help" className="text-xs text-muted-foreground">
              {t('admin.tests.noSeriesForExam')}
            </p>
          ) : null}
        </div>

        <div className="space-y-1.5">
          <Label htmlFor="test-opens">{t('admin.tests.opensOn')}</Label>
          <Input
            id="test-opens"
            type="datetime-local"
            value={toLocalInput(draft.opensAt)}
            disabled={disabled}
            invalid={Boolean(errors.opens)}
            aria-describedby={errors.opens ? 'test-opens-error' : 'test-opens-help'}
            onChange={(event) => onChange({ opensAt: fromLocalInput(event.target.value) })}
          />
          {errors.opens ? <Problem id="test-opens-error" message={errors.opens} /> : <p id="test-opens-help" className="text-xs text-muted-foreground">{t('admin.tests.opensHelp')}</p>}
        </div>

        <div className="space-y-1.5">
          <Label htmlFor="test-duration">{t('admin.tests.duration')}</Label>
          <Input
            id="test-duration"
            type="number"
            inputMode="numeric"
            min={5}
            max={360}
            step={5}
            value={Number.isFinite(draft.durationMinutes) ? draft.durationMinutes : ''}
            disabled={disabled}
            invalid={Boolean(errors.duration)}
            aria-describedby={errors.duration ? 'test-duration-error' : undefined}
            onChange={(event) => onChange({ durationMinutes: event.target.value === '' ? Number.NaN : Number(event.target.value) })}
          />
          <Problem id="test-duration-error" message={errors.duration} />
        </div>

        <fieldset className="space-y-1.5" aria-describedby={errors.language ? 'test-language-error' : undefined}>
          <legend className="text-sm font-semibold">{t('admin.tests.language')}</legend>
          <div className="flex min-h-11 flex-wrap items-center gap-x-5 gap-y-2">
            {languageIds.map((language) => (
              <label key={language} className="flex min-h-11 cursor-pointer items-center gap-2 text-sm">
                <Checkbox checked={draft.languages.includes(language)} disabled={disabled} onChange={() => toggleLanguage(language)} />
                {t(`exam.language.${language}`)}
              </label>
            ))}
          </div>
          <Problem id="test-language-error" message={errors.language} />
        </fieldset>
      </div>
    </Card>
  );
}
