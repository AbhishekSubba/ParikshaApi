import { Controller, type Control, type FieldErrors } from 'react-hook-form';
import { useTranslation } from 'react-i18next';
import { RichEditor } from '@/components/common/RichEditor';
import { Badge } from '@/components/ui/badge';
import { cn } from '@/lib/cn';
import type { QuestionForm } from '@/schemas/question.schema';

export interface OptionsEditorProps {
  control: Control<QuestionForm>;
  /** True for questions with more than one right answer: check boxes instead of round buttons. */
  multiple: boolean;
  options: QuestionForm['options'];
  correctKeys: string[];
  onCorrectChange: (keys: string[]) => void;
  errors: FieldErrors<QuestionForm>;
  /** Set after a failed publish, so the missing part is marked. */
  showMissing: { options: boolean; answer: boolean };
}

/** The four answer choices. The control next to each marks the right answer. */
export function OptionsEditor({ control, multiple, options, correctKeys, onCorrectChange, showMissing }: OptionsEditorProps) {
  const { t } = useTranslation();

  function toggle(key: string): void {
    if (!multiple) {
      onCorrectChange([key]);
      return;
    }
    onCorrectChange(correctKeys.includes(key) ? correctKeys.filter((item) => item !== key) : [...correctKeys, key]);
  }

  return (
    <fieldset className="space-y-3">
      <legend className="text-sm font-semibold">{t('admin.editor.optionsTitle')}</legend>
      <p className="text-xs text-muted-foreground" id="options-help">
        {multiple ? t('admin.editor.optionsHelpMultiple') : t('admin.editor.optionsHelpSingle')}
      </p>

      <ul className="space-y-2">
        {options.map((option, index) => {
          const isCorrect = correctKeys.includes(option.key);
          const labelId = `option-label-${option.key}`;
          const blank = showMissing.options && option.html.replace(/<[^>]*>/g, '').trim().length === 0 && !/data-latex/.test(option.html);
          return (
            <li key={option.key} className={cn('flex items-start gap-3 rounded-xl border-2 p-3', isCorrect ? 'border-success bg-success-soft' : 'border-border bg-card')}>
              <div className="flex flex-col items-center gap-2 pt-1">
                <span aria-hidden="true" className={cn('flex size-7 items-center justify-center text-xs font-bold', multiple ? 'rounded-md' : 'rounded-full', isCorrect ? 'bg-success text-white' : 'bg-muted')}>
                  {option.key}
                </span>
                <input
                  type={multiple ? 'checkbox' : 'radio'}
                  name="correct-option"
                  checked={isCorrect}
                  onChange={() => toggle(option.key)}
                  aria-label={t('admin.editor.markCorrect', { key: option.key })}
                  aria-describedby="options-help"
                  className="size-5 cursor-pointer accent-[rgb(var(--success))]"
                />
              </div>
              <div className="min-w-0 flex-1 space-y-1">
                <div className="flex items-center justify-between gap-2">
                  <span id={labelId} className="text-sm font-semibold">
                    {t('admin.editor.optionLabel', { key: option.key })}
                  </span>
                  {isCorrect ? <Badge tone="success">{t('admin.editor.correct')}</Badge> : null}
                </div>
                <Controller
                  control={control}
                  name={`options.${index}.html`}
                  render={({ field }) => (
                    <RichEditor
                      value={field.value}
                      onChange={field.onChange}
                      onBlur={field.onBlur}
                      labelledBy={labelId}
                      invalid={blank}
                      minHeightClass="min-h-12"
                      placeholder={t('admin.editor.optionPlaceholder', { key: option.key })}
                    />
                  )}
                />
              </div>
            </li>
          );
        })}
      </ul>

      {showMissing.answer ? (
        <p role="alert" className="text-sm font-semibold text-destructive-text">
          {multiple ? t('admin.editor.answerMissingMultiple') : t('admin.editor.answerMissingSingle')}
        </p>
      ) : null}
    </fieldset>
  );
}
