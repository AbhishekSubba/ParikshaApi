import { Fragment, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { AlertTriangle, CheckCircle2, ChevronDown, ChevronRight, Plus, Trash2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { getExamPreset } from '@/config/exams';
import { cn } from '@/lib/cn';
import { formatPercent } from '@/lib/format';
import { markingSummary, marksForQuestions } from '@/lib/testRules';
import type { BuilderSection, ExamId, QuestionListItem, QuestionType } from '@/types';
import { DifficultyBadge } from '../../components/DifficultyBadge';
import { typeCounts } from '../lib/draft';
import { CountInput } from './CountInput';

export interface SectionsCardProps {
  exam: ExamId;
  sections: BuilderSection[];
  /** What is known about each question in the test: its text, type and difficulty. */
  known: ReadonlyMap<string, QuestionListItem>;
  disabled: boolean;
  onOpenPicker: () => void;
  onRemove: (sectionId: string, questionId: string) => void;
  onCountChange: (sectionId: string, count: number) => void;
  onRemoveSection: (sectionId: string) => void;
  /** Sections of the exam pattern that are not in the test and that this person may add. */
  missing: BuilderSection[];
  onAddSection: (section: BuilderSection) => void;
}

export function SectionsCard({ exam, sections, known, disabled, onOpenPicker, onRemove, onCountChange, onRemoveSection, missing, onAddSection }: SectionsCardProps) {
  const { t } = useTranslation();
  const [open, setOpen] = useState<ReadonlySet<string>>(new Set());
  const preset = getExamPreset(exam);

  const labels: Partial<Record<QuestionType, string>> = {
    single: t('admin.tests.markingLabel.single'),
    multiple: t('admin.tests.markingLabel.multiple'),
    numerical: t('admin.tests.markingLabel.numerical'),
    passage: t('admin.tests.markingLabel.passage'),
  };
  const marking = markingSummary(preset.marking, labels);

  function toggle(id: string): void {
    const next = new Set(open);
    if (next.has(id)) next.delete(id);
    else next.add(id);
    setOpen(next);
  }

  return (
    <Card className="overflow-hidden">
      <div className="flex flex-wrap items-center justify-between gap-2 p-4 sm:px-5">
        <h2 className="text-base font-bold">{t('admin.tests.sections')}</h2>
        {disabled ? null : (
          <Button variant="secondary" size="sm" onClick={onOpenPicker}>
            <Plus aria-hidden="true" />
            {t('admin.tests.addFromBank')}
          </Button>
        )}
      </div>

      <div className="overflow-x-auto">
        <table className="w-full border-collapse text-sm" style={{ minWidth: 720 }}>
          <caption className="sr-only">{t('admin.tests.sectionsCaption')}</caption>
          <thead>
            <tr className="bg-muted text-left text-xs font-semibold text-muted-foreground">
              <th scope="col" className="px-4 py-2.5">
                {t('admin.tests.col.section')}
              </th>
              <th scope="col" className="px-3 py-2.5">
                {t('admin.tests.col.questions')}
              </th>
              <th scope="col" className="px-3 py-2.5 text-right">
                {t('admin.tests.col.marks')}
              </th>
              <th scope="col" className="px-3 py-2.5">
                {t('admin.tests.col.marking')}
              </th>
              <th scope="col" className="px-3 py-2.5">
                {t('admin.tests.col.added')}
              </th>
            </tr>
          </thead>
          <tbody>
            {sections.map((section) => {
              const added = section.questionIds.length;
              const complete = added >= section.questionCount;
              const percent = section.questionCount === 0 ? 100 : (added / section.questionCount) * 100;
              const expanded = open.has(section.id);
              const panelId = `section-panel-${section.id}`;
              const counts = typeCounts(section.questionIds, (id) => known.get(id)?.type);
              const mix = (Object.entries(counts) as [QuestionType, number][]).map(([type, count]) => `${count} ${t(`admin.tests.typeShort.${type}`)}`).join(' + ');

              return (
                <Fragment key={section.id}>
                  <tr className="border-t align-middle">
                    <th scope="row" className="px-4 py-3 text-left font-semibold">
                      <button
                        type="button"
                        aria-expanded={expanded}
                        aria-controls={panelId}
                        onClick={() => toggle(section.id)}
                        className="inline-flex min-h-10 items-center gap-1.5 rounded-lg pr-2 text-left hover:text-primary-text"
                      >
                        {expanded ? <ChevronDown className="size-4" aria-hidden="true" /> : <ChevronRight className="size-4" aria-hidden="true" />}
                        {section.name}
                      </button>
                    </th>
                    <td className="px-3 py-3">
                      {disabled ? (
                        <p>{t('admin.tests.sectionNeeds', { count: section.questionCount })}</p>
                      ) : (
                        <CountInput
                          label={t('admin.tests.questionCountOf', { section: section.name })}
                          value={section.questionCount}
                          min={added}
                          onChange={(count) => onCountChange(section.id, count)}
                        />
                      )}
                      {mix ? <p className="text-xs text-muted-foreground">{mix}</p> : null}
                    </td>
                    <td className="tabular px-3 py-3 text-right">{marksForQuestions(exam, section.questionCount)}</td>
                    <td className="tabular px-3 py-3 text-muted-foreground">{marking}</td>
                    <td className="px-3 py-3">
                      <span
                        className={cn(
                          'inline-flex items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-0.5 text-xs font-semibold',
                          complete ? 'bg-success-soft text-success-text' : 'bg-warning-soft text-warning-text',
                        )}
                      >
                        {complete ? <CheckCircle2 className="size-3" aria-hidden="true" /> : <AlertTriangle className="size-3" aria-hidden="true" />}
                        <span className="tabular">{t('admin.tests.addedOf', { added, total: section.questionCount })}</span>
                        <span className="tabular">· {formatPercent(Math.min(100, percent))}</span>
                      </span>
                    </td>
                  </tr>
                  {expanded ? (
                    <tr id={panelId} className="border-t bg-muted/40">
                      <td colSpan={5} className="px-4 py-3">
                        {disabled || sections.length === 1 ? null : (
                          <Button variant="ghost" size="sm" className="mb-2 min-h-11 text-destructive-text" onClick={() => onRemoveSection(section.id)}>
                            <Trash2 aria-hidden="true" />
                            {t('admin.tests.removeSection', { section: section.name })}
                          </Button>
                        )}
                        {section.questionIds.length === 0 ? (
                          <p className="text-sm text-muted-foreground">{t('admin.tests.sectionEmpty')}</p>
                        ) : (
                          <ol className="space-y-2">
                            {section.questionIds.map((id, index) => {
                              const question = known.get(id);
                              return (
                                <li key={id} className="flex items-start gap-3 rounded-xl border bg-card p-2.5">
                                  <span className="tabular w-6 shrink-0 pt-0.5 text-right text-xs font-semibold text-muted-foreground">{index + 1}</span>
                                  <div className="min-w-0 flex-1">
                                    <p className="line-clamp-2 text-sm">{question?.stemPreview ?? id}</p>
                                    <p className="mt-0.5 flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-muted-foreground">
                                      <span className="tabular">{id}</span>
                                      {question ? (
                                        <>
                                          <span>{question.topic}</span>
                                          <span>{t(`exam.questionType.${question.type}`)}</span>
                                          <DifficultyBadge difficulty={question.difficulty} />
                                        </>
                                      ) : null}
                                    </p>
                                  </div>
                                  {disabled ? null : (
                                    <Button variant="ghost" size="sm" onClick={() => onRemove(section.id, id)} aria-label={t('admin.tests.removeQuestion', { id })}>
                                      <Trash2 aria-hidden="true" />
                                      {t('admin.tests.remove')}
                                    </Button>
                                  )}
                                </li>
                              );
                            })}
                          </ol>
                        )}
                      </td>
                    </tr>
                  ) : null}
                </Fragment>
              );
            })}
          </tbody>
        </table>
      </div>

      {disabled || missing.length === 0 ? null : (
        <div className="flex flex-wrap items-center gap-2 border-t p-4 sm:px-5">
          <span className="text-sm text-muted-foreground">{t('admin.tests.addSection')}</span>
          {missing.map((section) => (
            <Button key={section.id} variant="secondary" size="sm" className="min-h-11" onClick={() => onAddSection(section)}>
              <Plus aria-hidden="true" />
              {section.name}
            </Button>
          ))}
        </div>
      )}
    </Card>
  );
}
