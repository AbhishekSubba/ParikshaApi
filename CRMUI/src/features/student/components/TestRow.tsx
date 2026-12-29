import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { Button } from '@/components/ui/button';
import { formatDateTime, formatPercentile } from '@/lib/format';
import type { StudentTest } from '@/types';
import { durationLabel } from '../lib/labels';

export interface TestRowProps {
  test: StudentTest;
  /** The test the student should take next. It gets the main button. */
  isNext: boolean;
}

function Meta({ test }: { test: StudentTest }) {
  const { t } = useTranslation();
  const duration = durationLabel(t, test.durationMinutes);

  if (test.status === 'completed') {
    return (
      <>
        {t('student.tests.scored', {
          score: test.score ?? 0,
          max: test.totalMarks,
          percentile: formatPercentile(test.percentile ?? 0),
        })}
      </>
    );
  }
  if (test.status === 'in-progress') return <>{t('student.tests.inProgressMeta', { duration })}</>;
  if (test.status === 'live') return <>{t('student.tests.openNowMeta', { duration })}</>;
  return <>{t('student.tests.live', { when: formatDateTime(test.opensAt), duration })}</>;
}

function Action({ test, isNext }: TestRowProps) {
  const { t } = useTranslation();

  if (test.status === 'completed' && test.attemptId) {
    return (
      <Button asChild variant="secondary">
        <Link to={paths.student.result(test.attemptId)}>
          {t('student.tests.viewResult')}
          <span className="sr-only">: {test.name}</span>
        </Link>
      </Button>
    );
  }
  if (test.status === 'in-progress' && test.attemptId) {
    return (
      <Button asChild>
        <Link to={paths.student.attempt(test.attemptId)}>
          {t('student.tests.resume')}
          <span className="sr-only">: {test.name}</span>
        </Link>
      </Button>
    );
  }
  if (test.status === 'live' || (test.status === 'upcoming' && isNext)) {
    return (
      <Button asChild>
        <Link to={paths.student.instructions(test.id)}>
          {t('student.tests.readInstructions')}
          <span className="sr-only">: {test.name}</span>
        </Link>
      </Button>
    );
  }
  return null;
}

export function TestRow({ test, isNext }: TestRowProps) {
  return (
    <li className="flex flex-wrap items-center gap-x-4 gap-y-2 px-4 py-3 sm:px-5">
      <div className="min-w-0 flex-1 basis-56">
        <p className="font-bold">{test.name}</p>
        <p className="tabular text-sm text-muted-foreground">
          <Meta test={test} />
        </p>
      </div>
      <Action test={test} isNext={isNext} />
    </li>
  );
}
