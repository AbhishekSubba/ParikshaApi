import { useTranslation } from 'react-i18next';
import { RichText } from '@/components/exam/RichText';
import { cn } from '@/lib/cn';
import type { QuestionOption } from '@/types';

export interface OptionListProps {
  questionId: string;
  options: QuestionOption[];
  selectedKeys: string[];
  /** True for multiple-correct questions: check boxes instead of round buttons. */
  multiple: boolean;
  onToggle: (key: string) => void;
}

/**
 * The answer choices. Real radio buttons or check boxes, so arrow keys, Space and screen readers work without extra code.
 * A chosen option shows as a coloured border, a filled letter and the checked control, never colour alone.
 */
export function OptionList({ questionId, options, selectedKeys, multiple, onToggle }: OptionListProps) {
  const { t } = useTranslation();

  return (
    <fieldset className="space-y-2">
      <legend className="sr-only">{multiple ? t('exam.attempt.hint.multiple') : t('exam.attempt.hint.single')}</legend>
      {options.map((option) => (
        <label
          key={option.key}
          className={cn(
            'flex min-h-14 cursor-pointer items-center gap-3 rounded-xl border-2 border-input bg-card px-3 py-2',
            'has-[:checked]:border-primary has-[:checked]:bg-primary-soft has-[:focus-visible]:ring-2 has-[:focus-visible]:ring-primary has-[:focus-visible]:ring-offset-2',
          )}
        >
          <input
            type={multiple ? 'checkbox' : 'radio'}
            name={`question-${questionId}`}
            value={option.key}
            checked={selectedKeys.includes(option.key)}
            onChange={() => onToggle(option.key)}
            className="peer size-5 shrink-0 accent-primary"
          />
          <span
            aria-hidden="true"
            className={cn(
              'flex size-[26px] shrink-0 items-center justify-center bg-muted text-xs font-semibold',
              'peer-checked:bg-primary peer-checked:text-primary-foreground',
              multiple ? 'rounded-md' : 'rounded-full',
            )}
          >
            {option.key}
          </span>
          <span className="sr-only">{option.key}. </span>
          <RichText as="span" value={option.text} className="min-w-0 flex-1 text-[15px] leading-[21px]" />
        </label>
      ))}
    </fieldset>
  );
}
