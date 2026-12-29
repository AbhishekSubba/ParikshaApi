import { useMemo, useState } from 'react';
import { SearchX, X } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { EmptyState } from '@/components/common/EmptyState';
import { FilterChips, type FilterOption } from '@/components/common/FilterChips';
import { Button } from '@/components/ui/button';
import type { Passage, ReviewQuestion } from '@/types';
import { applyFilters, countOutcomes, visibleFilters, type OutcomeFilter, type TopicFilter } from '../lib/outcome';
import { ReportIssueDialog } from './ReportIssueDialog';
import { ReviewRow } from './ReviewRow';

export interface QuestionReviewProps {
  attemptId: string;
  questions: ReviewQuestion[];
  passages: Passage[];
  outcome: OutcomeFilter;
  topic: TopicFilter | null;
  printing: boolean;
  onOutcomeChange: (value: OutcomeFilter) => void;
  onTopicChange: (value: TopicFilter | null) => void;
}

export function QuestionReview({ attemptId, questions, passages, outcome, topic, printing, onOutcomeChange, onTopicChange }: QuestionReviewProps) {
  const { t } = useTranslation();
  const [openIds, setOpenIds] = useState<ReadonlySet<string>>(new Set());
  const [reporting, setReporting] = useState<ReviewQuestion | null>(null);

  const counts = useMemo(() => countOutcomes(questions), [questions]);
  const visible = useMemo(() => applyFilters(questions, outcome, topic), [questions, outcome, topic]);
  const passageById = useMemo(() => new Map(passages.map((passage) => [passage.id, passage])), [passages]);
  const siblingsByPassage = useMemo(() => {
    const groups = new Map<string, { id: string; number: number }[]>();
    for (const question of questions) {
      if (!question.passageId) continue;
      groups.set(question.passageId, [...(groups.get(question.passageId) ?? []), { id: question.id, number: question.number }]);
    }
    return groups;
  }, [questions]);

  const options: FilterOption<OutcomeFilter>[] = visibleFilters(counts).map((value) => ({
    value,
    label: t('result.review.chip', { label: t(value === 'all' ? 'result.review.filterAll' : `result.outcome.${value}`), count: counts[value] }),
  }));

  function toggleRow(id: string): void {
    setOpenIds((current) => {
      const next = new Set(current);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  }

  /** Opens a sibling question of the same passage and brings it into view. */
  function gotoQuestion(id: string): void {
    setOpenIds((current) => new Set(current).add(id));
    // The filter may hide that question. Showing everything is better than a button that does nothing.
    if (!visible.some((question) => question.id === id)) {
      onOutcomeChange('all');
      onTopicChange(null);
    }
    window.setTimeout(() => document.getElementById(`review-${id}`)?.scrollIntoView({ block: 'start' }), 50);
  }

  function clearFilters(): void {
    onOutcomeChange('all');
    onTopicChange(null);
  }

  return (
    <div className="space-y-3">
      <div className="space-y-2 print:hidden">
        <FilterChips label={t('result.review.filterLabel')} options={options} value={outcome} onChange={onOutcomeChange} />
        {topic ? (
          <div className="flex flex-wrap items-center gap-2">
            <span className="text-sm text-muted-foreground">{t('result.review.topicFilter')}</span>
            <button
              type="button"
              onClick={() => onTopicChange(null)}
              aria-label={t('result.review.clearTopic', { topic: topic.topic })}
              className="inline-flex min-h-10 items-center gap-1.5 rounded-full border-2 border-primary bg-primary-soft px-3.5 text-sm font-bold text-primary-text"
            >
              {topic.topic}
              <X className="size-4" aria-hidden="true" />
            </button>
          </div>
        ) : null}
        <p role="status" className="tabular text-sm text-muted-foreground">
          {t('result.review.showing', { shown: visible.length, total: questions.length })}
        </p>
      </div>

      {visible.length === 0 ? (
        <EmptyState
          icon={<SearchX />}
          title={t('result.review.emptyTitle')}
          description={t('result.review.emptyText')}
          action={
            <Button variant="secondary" onClick={clearFilters}>
              {t('result.review.clearFilters')}
            </Button>
          }
        />
      ) : (
        <ol aria-label={t('result.review.listLabel')} className="space-y-2">
          {visible.map((question) => (
            <ReviewRow
              key={question.id}
              attemptId={attemptId}
              question={question}
              open={openIds.has(question.id)}
              expandForPrint={printing}
              passage={question.passageId ? passageById.get(question.passageId) : undefined}
              passageSiblings={question.passageId ? (siblingsByPassage.get(question.passageId) ?? []) : []}
              onToggle={toggleRow}
              onGotoQuestion={gotoQuestion}
              onReport={setReporting}
            />
          ))}
        </ol>
      )}

      <ReportIssueDialog attemptId={attemptId} question={reporting} onClose={() => setReporting(null)} />
    </div>
  );
}
