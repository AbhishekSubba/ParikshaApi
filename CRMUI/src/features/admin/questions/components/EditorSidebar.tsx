import { useMemo } from 'react';
import { useWatch, type Control } from 'react-hook-form';
import { checklistFor } from '@/lib/questionRules';
import type { QuestionForm } from '@/schemas/question.schema';
import { inputFromForm } from '../lib/questionForm';
import { PublishChecklist } from './PublishChecklist';
import { QuestionPreview } from './QuestionPreview';

export interface EditorSidebarProps {
  control: Control<QuestionForm>;
  highlightMissing: boolean;
}

/**
 * The phone preview and the checklist. They read the whole form, so they live in one place that watches it,
 * and the form around it does not redraw on every key press.
 */
export function EditorSidebar({ control, highlightMissing }: EditorSidebarProps) {
  const values = useWatch({ control }) as QuestionForm;
  const question = useMemo(() => inputFromForm(values), [values]);
  const items = useMemo(() => checklistFor(question), [question]);

  return (
    <div className="space-y-6">
      <QuestionPreview question={question} />
      <PublishChecklist items={items} highlightMissing={highlightMissing} />
    </div>
  );
}
