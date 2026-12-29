import { useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { BarChart3, Clock, Download, FileBarChart, Trophy, Users } from 'lucide-react';
import { toast } from 'sonner';
import { isApiError } from '@/api/errors';
import { EmptyState } from '@/components/common/EmptyState';
import { ErrorState } from '@/components/common/ErrorState';
import { PageHeader } from '@/components/common/PageHeader';
import { StatCard } from '@/components/common/StatCard';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { cn } from '@/lib/cn';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { toCsv } from '@/lib/csv';
import { downloadTextFile } from '@/lib/download';
import { formatDate, formatDuration, formatNumber } from '@/lib/format';
import type { AnalyticsQuery, TestAnalytics } from '@/types';
import { useAnalyticsTests, useBatches, useTestAnalytics } from '../queries';
import { HardestQuestions } from './components/HardestQuestions';
import { ScoreDistribution } from './components/ScoreDistribution';
import { SubjectAverages } from './components/SubjectAverages';
import { attemptedPercent, summaryRows, summaryFileName, type SummaryLabels } from './lib/summaryCsv';

function ResultsSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-4">
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        {Array.from({ length: 4 }, (_, index) => (
          <Skeleton key={index} className="h-28 rounded-2xl" />
        ))}
      </div>
      <div className="grid gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,380px)]">
        <Skeleton className="h-72 rounded-2xl" />
        <Skeleton className="h-72 rounded-2xl" />
      </div>
      <Skeleton className="h-56 rounded-2xl" />
    </div>
  );
}

export function AnalyticsPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.analytics'));

  const [params, setParams] = useSearchParams();
  const tests = useAnalyticsTests();
  const batches = useBatches();

  const testList = tests.data ?? [];
  const wantedTest = params.get('test');
  const testId = testList.find((row) => row.id === wantedTest)?.id ?? testList[0]?.id;

  const batchList = batches.data?.items ?? [];
  const wantedBatch = params.get('batch');
  const batchId = batchList.find((batch) => batch.id === wantedBatch)?.id;

  const query: AnalyticsQuery | undefined = testId ? { testId, ...(batchId ? { batchId } : {}) } : undefined;
  const results = useTestAnalytics(query);

  function change(next: { test?: string; batch?: string }): void {
    const merged = new URLSearchParams(params);
    if (next.test !== undefined) merged.set('test', next.test);
    if (next.batch !== undefined) {
      if (next.batch) merged.set('batch', next.batch);
      else merged.delete('batch');
    }
    setParams(merged, { replace: true });
  }

  function exportSummary(data: TestAnalytics): void {
    const labels: SummaryLabels = {
      heldOn: t('admin.analytics.csv.heldOn'),
      registered: t('admin.analytics.csv.registered'),
      attempted: t('admin.analytics.csv.attempted'),
      averageScore: t('admin.analytics.csv.averageScore'),
      medianScore: t('admin.analytics.csv.medianScore'),
      highestScore: t('admin.analytics.csv.highestScore'),
      topper: t('admin.analytics.csv.topper'),
      medianTimeMinutes: t('admin.analytics.csv.medianTimeMinutes'),
      totalMarks: t('admin.analytics.csv.totalMarks'),
      distribution: t('admin.analytics.csv.distribution'),
      marks: t('admin.analytics.csv.marks'),
      students: t('admin.analytics.csv.students'),
      subjects: t('admin.analytics.csv.subjects'),
      subject: t('admin.analytics.csv.subject'),
      average: t('admin.analytics.csv.average'),
      outOf: t('admin.analytics.csv.outOf'),
      hardest: t('admin.analytics.csv.hardest'),
      question: t('admin.analytics.csv.question'),
      topic: t('admin.analytics.csv.topic'),
      correctPercent: t('admin.analytics.csv.correctPercent'),
      averageTimeSeconds: t('admin.analytics.csv.averageTimeSeconds'),
    };
    const fileName = summaryFileName(data.testName);
    downloadTextFile(fileName, toCsv(summaryRows(data, labels)));
    toast.success(t('admin.analytics.exported', { file: fileName }));
  }

  const data = results.data;
  const stale = results.isPlaceholderData;

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.analytics')}
        {...(data ? { description: t('admin.analytics.subtitle', { test: data.testName, date: formatDate(data.heldOn) }) } : {})}
        actions={
          <Button variant="secondary" disabled={!data || stale} onClick={() => data && exportSummary(data)}>
            <Download aria-hidden="true" />
            {t('admin.analytics.export')}
          </Button>
        }
      />

      {tests.isPending ? (
        <div role="status" aria-label={t('common.loading')}>
          <Skeleton className="h-20 rounded-2xl" />
        </div>
      ) : tests.isError ? (
        <Card>
          <ErrorState error={tests.error} onRetry={() => void tests.refetch()} />
        </Card>
      ) : testList.length === 0 ? (
        <Card>
          <EmptyState icon={<FileBarChart />} title={t('admin.analytics.noTestsTitle')} description={t('admin.analytics.noTestsText')} />
        </Card>
      ) : (
        <>
          <Card className="grid gap-3 p-4 sm:grid-cols-2">
            <div className="space-y-1.5">
              <Label htmlFor="analytics-test">{t('admin.analytics.testLabel')}</Label>
              <Select id="analytics-test" value={testId ?? ''} onChange={(event) => change({ test: event.target.value })}>
                {testList.map((row) => (
                  <option key={row.id} value={row.id}>
                    {row.name}
                  </option>
                ))}
              </Select>
            </div>
            <div className="space-y-1.5">
              <Label htmlFor="analytics-batch">{t('admin.analytics.batchLabel')}</Label>
              <Select id="analytics-batch" value={batchId ?? ''} onChange={(event) => change({ batch: event.target.value })}>
                <option value="">{t('admin.analytics.allBatches')}</option>
                {batchList.map((batch) => (
                  <option key={batch.id} value={batch.id}>
                    {batch.name}
                  </option>
                ))}
              </Select>
            </div>
          </Card>

          {results.isPending ? (
            <div role="status" aria-label={t('common.loading')}>
              <ResultsSkeleton />
            </div>
          ) : results.isError ? (
            <Card>
              {isApiError(results.error) && results.error.code === 'TEST_NOT_FINISHED' ? (
                <EmptyState icon={<Clock />} title={t('admin.analytics.notFinishedTitle')} description={results.error.message} />
              ) : (
                <ErrorState title={t('admin.analytics.loadFailed')} error={results.error} onRetry={() => void results.refetch()} />
              )}
            </Card>
          ) : data ? (
            <div className={cn('space-y-4 transition-opacity', stale && 'opacity-60')} aria-busy={stale}>
              <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
                <StatCard
                  label={t('admin.analytics.stat.attempted')}
                  value={formatNumber(data.attempted)}
                  hint={t('admin.analytics.stat.attemptedHint', { percent: attemptedPercent(data), registered: formatNumber(data.registered) })}
                  icon={<Users />}
                />
                <StatCard
                  label={t('admin.analytics.stat.average')}
                  value={t('admin.analytics.stat.averageValue', { score: data.averageScore, total: data.totalMarks })}
                  hint={t('admin.analytics.stat.median', { score: data.medianScore })}
                  icon={<BarChart3 />}
                />
                <StatCard
                  label={t('admin.analytics.stat.highest')}
                  value={String(data.highestScore)}
                  hint={t('admin.analytics.stat.topper', { name: data.topperName, city: data.topperCity })}
                  icon={<Trophy />}
                />
                <StatCard
                  label={t('admin.analytics.stat.time')}
                  value={formatDuration(data.medianTimeSeconds)}
                  hint={t('admin.analytics.stat.timeHint', { duration: formatDuration(data.durationMinutes * 60) })}
                  icon={<Clock />}
                />
              </div>

              <div className="grid items-start gap-4 xl:grid-cols-[minmax(0,1fr)_minmax(0,380px)]">
                <ScoreDistribution buckets={data.distribution} totalMarks={data.totalMarks} />
                <SubjectAverages subjects={data.subjectAverages} />
              </div>

              <HardestQuestions questions={data.hardest} />
            </div>
          ) : null}
        </>
      )}
    </div>
  );
}
