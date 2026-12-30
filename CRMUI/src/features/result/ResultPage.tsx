import { useState } from 'react';
import { Link, Navigate, useParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FileQuestion } from 'lucide-react';
import { isApiError } from '@/api/errors';
import { paths } from '@/app/paths';
import { EmptyState } from '@/components/common/EmptyState';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { GuestNotice } from '@/features/guest/GuestNotice';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useExitPath } from '@/hooks/useExitPath';
import type { ResultReport } from '@/types';
import { AutoSubmitNotice } from './components/AutoSubmitNotice';
import { OutcomeSummary } from './components/OutcomeSummary';
import { QuestionReview } from './components/QuestionReview';
import { ResultHeader } from './components/ResultHeader';
import { ResultNav } from './components/ResultNav';
import { ResultSection } from './components/ResultSection';
import { ResultSkeleton } from './components/ResultSkeleton';
import { ResultStats } from './components/ResultStats';
import { SectionScores } from './components/SectionScores';
import { TimePerQuestion } from './components/TimePerQuestion';
import { TopicInsights } from './components/TopicInsights';
import { usePrintMode } from './hooks/usePrintMode';
import { scrollToSection } from './lib/scroll';
import type { OutcomeFilter, TopicFilter } from './lib/outcome';
import { useResult } from './queries';

function ResultBody({ report }: { report: ResultReport }) {
  const { t } = useTranslation();
  const { printing, print } = usePrintMode();
  const [outcome, setOutcome] = useState<OutcomeFilter>('all');
  const [topic, setTopic] = useState<TopicFilter | null>(null);

  /** "Review N questions" under a topic: show only that topic and take the student to the list. */
  function reviewTopic(next: TopicFilter): void {
    setOutcome('all');
    setTopic(next);
    window.setTimeout(() => scrollToSection('result-review'), 0);
  }

  return (
    <div className="space-y-6 print:space-y-4">
      <ResultHeader report={report} onPrint={print} />
      <AutoSubmitNotice reason={report.submitReason} tabSwitchCount={report.tabSwitchCount} />
      <GuestNotice />
      <ResultNav />

      <ResultSection id="result-overview" title={t('result.nav.overview')}>
        <ResultStats report={report} />
        <OutcomeSummary report={report} />
      </ResultSection>

      <ResultSection id="result-sections" title={t('result.sections.title')} description={t('result.sections.hint')}>
        <SectionScores sections={report.sections} />
        <TimePerQuestion questions={report.questions} />
      </ResultSection>

      <ResultSection id="result-topics" title={t('result.topics.title')} description={t('result.topics.hint')}>
        <TopicInsights strong={report.strongTopics} weak={report.weakTopics} onReview={reviewTopic} />
      </ResultSection>

      <ResultSection id="result-review" title={t('result.review.title')} description={t('result.review.hint')}>
        <QuestionReview
          attemptId={report.attemptId}
          questions={report.questions}
          passages={report.passages}
          outcome={outcome}
          topic={topic}
          printing={printing}
          onOutcomeChange={setOutcome}
          onTopicChange={setTopic}
        />
      </ResultSection>
    </div>
  );
}

function NotFound() {
  const { t } = useTranslation();
  const exit = useExitPath();
  return (
    <EmptyState
      icon={<FileQuestion />}
      title={t('result.notFoundTitle')}
      description={t('result.notFoundText')}
      action={
        <Button asChild>
          <Link to={exit}>{t('result.notFoundAction')}</Link>
        </Button>
      }
    />
  );
}

/** The result of one submitted attempt. Route: /app/results/:attemptId */
export function ResultPage() {
  const { t } = useTranslation();
  const { attemptId } = useParams<{ attemptId: string }>();
  const query = useResult(attemptId);

  useDocumentTitle(query.data ? t('result.title', { test: query.data.testName }) : t('result.pageTitle'));

  if (query.isError && isApiError(query.error)) {
    // The test is still running: the right place to be is the test, not an error.
    if (query.error.code === 'NOT_SUBMITTED' && attemptId) return <Navigate to={paths.student.attempt(attemptId)} replace />;
    if (query.error.code === 'RESULT_NOT_FOUND') return <NotFound />;
  }

  return (
    <QueryState query={query} skeleton={<ResultSkeleton />}>
      {(report) => <ResultBody report={report} />}
    </QueryState>
  );
}
