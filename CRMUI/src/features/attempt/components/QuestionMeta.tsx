import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { Badge } from '@/components/ui/badge';
import { formatMarks } from '@/lib/format';
import type { AttemptMarking, QuestionType } from '@/types';

export interface QuestionMetaProps {
  type: QuestionType;
  marking: AttemptMarking;
}

/** "+4 / −1" in words the student can trust, for example "+4 · partial +1 each · −2". */
export function markingText(t: TFunction, type: QuestionType, marking: AttemptMarking): string {
  const right = formatMarks(marking.correct);
  if (type === 'multiple') {
    const partial = marking.partialPerOption ? ` · ${t('exam.attempt.partial', { marks: formatMarks(marking.partialPerOption) })}` : '';
    return `${right}${partial} · ${formatMarks(marking.wrong)}`;
  }
  return marking.wrong === 0 ? `${right} · ${t('exam.attempt.noNegative')}` : `${right} · ${formatMarks(marking.wrong)}`;
}

/** The two chips above the question: what kind it is and how it is marked. */
export function QuestionMeta({ type, marking }: QuestionMetaProps) {
  const { t } = useTranslation();
  return (
    <div className="flex flex-wrap gap-2">
      <Badge tone="primary">{t(`exam.questionType.${type}`)}</Badge>
      <Badge tone="neutral" className="tabular">
        {markingText(t, type, marking)}
      </Badge>
    </div>
  );
}
