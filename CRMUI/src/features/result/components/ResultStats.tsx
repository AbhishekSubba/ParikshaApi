import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Award, ListChecks, Percent, Target, Trophy } from 'lucide-react';
import { StatCard } from '@/components/common/StatCard';
import { paths } from '@/app/paths';
import { useAuth } from '@/hooks/useAuth';
import { formatNumber, formatPercent, formatPercentile } from '@/lib/format';
import type { ResultReport } from '@/types';

export interface ResultStatsProps {
  report: ResultReport;
}

/** The five numbers a student looks for first. */
export function ResultStats({ report }: ResultStatsProps) {
  const { t } = useTranslation();
  // The leaderboard is for students. A visitor sees the rank and no list.
  const { user } = useAuth();
  const beaten = Math.max(0, Math.round(report.totalStudents * (report.percentile / 100)));

  return (
    <ul aria-label={t('result.stats.label')} className="grid grid-cols-2 gap-3 lg:grid-cols-5">
      <li className="col-span-2 lg:col-span-1">
        <StatCard
          className="h-full"
          label={t('result.stats.score')}
          value={`${formatNumber(report.score)} / ${formatNumber(report.maxScore)}`}
          hint={t('result.stats.scoreNote', {
            gained: formatNumber(report.marksGained),
            lost: formatNumber(report.marksLost),
          })}
          icon={<Award />}
        />
      </li>
      <li>
        {user ? (
          <Link
            to={`${paths.student.leaderboard}?test=${encodeURIComponent(report.testId)}`}
            className="block h-full rounded-2xl focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-primary focus-visible:ring-offset-2"
          >
            <StatCard
              className="h-full transition-colors hover:bg-muted"
              label={t('result.stats.rank')}
              value={formatNumber(report.rank)}
              hint={t('result.stats.rankNote', { total: formatNumber(report.totalStudents) })}
              icon={<Trophy />}
            />
          </Link>
        ) : (
          <StatCard
            className="h-full"
            label={t('result.stats.rank')}
            value={formatNumber(report.rank)}
            hint={t('result.stats.rankOnly', { total: formatNumber(report.totalStudents) })}
            icon={<Trophy />}
          />
        )}
      </li>
      <li>
        <StatCard
          className="h-full"
          label={t('result.stats.percentile')}
          value={formatPercentile(report.percentile)}
          hint={t('result.stats.percentileNote', { count: beaten, formatted: formatNumber(beaten) })}
          icon={<Percent />}
        />
      </li>
      <li>
        <StatCard
          className="h-full"
          label={t('result.stats.accuracy')}
          value={formatPercent(report.accuracy)}
          hint={t('result.stats.accuracyNote', { correct: report.correct, attempted: report.attempted })}
          icon={<Target />}
        />
      </li>
      <li>
        <StatCard
          className="h-full"
          label={t('result.stats.attempted')}
          value={`${report.attempted} / ${report.totalQuestions}`}
          hint={t('result.stats.attemptedNote', { skipped: report.skipped })}
          icon={<ListChecks />}
        />
      </li>
    </ul>
  );
}
