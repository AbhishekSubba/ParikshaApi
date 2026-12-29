import { useEffect, useRef } from 'react';
import { useTranslation } from 'react-i18next';
import { RichText } from '@/components/exam/RichText';
import type { AttemptAnswer, AttemptQuestion, Passage, QuestionLanguage } from '@/types';
import { FigureViewer } from './FigureViewer';
import { NumericAnswer } from './NumericAnswer';
import { OptionList } from './OptionList';
import { PassageBlock, type PassageSibling } from './PassageBlock';
import { QuestionMeta } from './QuestionMeta';

export interface QuestionViewProps {
  question: AttemptQuestion;
  total: number;
  answer: AttemptAnswer;
  passage?: Passage;
  passageSiblings: PassageSibling[];
  /** The language the student chose. The question may come back in English when it has no translation. */
  language: QuestionLanguage;
  onSelect: (key: string) => void;
  onNumeric: (text: string) => void;
  onGotoQuestion: (questionId: string) => void;
}

/** One question with everything that goes with it: kind and marks, passage, figure, text and the answer controls. */
export function QuestionView({ question, total, answer, passage, passageSiblings, language, onSelect, onNumeric, onGotoQuestion }: QuestionViewProps) {
  const { t } = useTranslation();
  const heading = useRef<HTMLHeadingElement>(null);
  const first = useRef(true);

  // After moving to another question, put the screen reader on the new one. Not on the first load.
  useEffect(() => {
    if (first.current) {
      first.current = false;
      return;
    }
    heading.current?.focus({ preventScroll: true });
  }, [question.id]);

  return (
    <div className="space-y-4">
      <h2 ref={heading} tabIndex={-1} className="sr-only">
        {t('exam.attempt.questionNumber', { number: question.number, total })}
      </h2>

      <QuestionMeta type={question.type} marking={question.marking} />

      {passage ? <PassageBlock passage={passage} siblings={passageSiblings} currentId={question.id} onGoto={onGotoQuestion} /> : null}

      {question.figure ? <FigureViewer figure={question.figure} /> : null}

      <RichText value={question.stem} className="text-lg leading-7" />

      {question.language !== language ? <p className="text-sm text-muted-foreground">{t('exam.attempt.englishOnly')}</p> : null}

      {question.type === 'numerical' ? (
        <NumericAnswer value={answer.numericText} onChange={onNumeric} />
      ) : (
        <>
          {question.type === 'multiple' ? <p className="text-sm text-muted-foreground">{t('exam.attempt.hint.multiple')}</p> : null}
          <OptionList
            questionId={question.id}
            options={question.options}
            selectedKeys={answer.selectedKeys}
            multiple={question.type === 'multiple'}
            onToggle={onSelect}
          />
        </>
      )}
    </div>
  );
}
