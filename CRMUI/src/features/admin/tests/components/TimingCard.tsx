import { useTranslation } from 'react-i18next';
import { Card } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { cn } from '@/lib/cn';
import type { BuilderSection, TimingMode } from '@/types';

export interface TimingCardProps {
  timingMode: TimingMode;
  sections: BuilderSection[];
  disabled: boolean;
  /** Names of sections whose time is missing, after a failed schedule. */
  missingTimes: string[];
  onModeChange: (mode: TimingMode) => void;
  onSectionTime: (sectionId: string, minutes: number | undefined) => void;
}

const modes: TimingMode[] = ['overall', 'sectional'];

export function TimingCard({ timingMode, sections, disabled, missingTimes, onModeChange, onSectionTime }: TimingCardProps) {
  const { t } = useTranslation();

  return (
    <Card className="space-y-3 p-4 sm:p-5">
      <fieldset className="space-y-3" disabled={disabled}>
        <legend className="text-base font-bold">{t('admin.tests.timing')}</legend>
        <p className="text-sm text-muted-foreground">{t('admin.tests.timingHelp')}</p>
        <div className="grid gap-3 sm:grid-cols-2">
          {modes.map((mode) => (
            <label
              key={mode}
              className={cn(
                'flex cursor-pointer items-start gap-3 rounded-xl border-2 p-3 has-[:focus-visible]:outline has-[:focus-visible]:outline-[3px] has-[:focus-visible]:outline-offset-2 has-[:focus-visible]:outline-[rgb(var(--ring))]',
                timingMode === mode ? 'border-primary bg-primary-soft' : 'border-border bg-card',
                disabled && 'cursor-not-allowed opacity-70',
              )}
            >
              <input type="radio" name="timing-mode" value={mode} checked={timingMode === mode} onChange={() => onModeChange(mode)} className="mt-1 size-4 accent-[rgb(var(--primary))]" />
              <span>
                <span className="block text-sm font-bold">{t(`admin.tests.timingMode.${mode}.title`)}</span>
                <span className="block text-sm text-muted-foreground">{t(`admin.tests.timingMode.${mode}.text`)}</span>
              </span>
            </label>
          ))}
        </div>
      </fieldset>

      {timingMode === 'sectional' ? (
        <div className="space-y-2">
          <p className="text-sm font-semibold">{t('admin.tests.sectionTimes')}</p>
          <ul className="grid gap-3 sm:grid-cols-3">
            {sections.map((section) => {
              const missing = missingTimes.includes(section.name);
              const inputId = `section-time-${section.id}`;
              return (
                <li key={section.id} className="space-y-1.5">
                  <Label htmlFor={inputId}>{t('admin.tests.sectionTime', { section: section.name })}</Label>
                  <Input
                    id={inputId}
                    type="number"
                    inputMode="numeric"
                    min={1}
                    max={360}
                    value={section.durationMinutes ?? ''}
                    disabled={disabled}
                    invalid={missing}
                    aria-describedby={missing ? `${inputId}-error` : undefined}
                    onChange={(event) => onSectionTime(section.id, event.target.value === '' ? undefined : Number(event.target.value))}
                  />
                  {missing ? (
                    <p id={`${inputId}-error`} role="alert" className="text-sm font-semibold text-destructive-text">
                      {t('admin.tests.blocker.sectionTime', { section: section.name })}
                    </p>
                  ) : null}
                </li>
              );
            })}
          </ul>
        </div>
      ) : null}
    </Card>
  );
}
