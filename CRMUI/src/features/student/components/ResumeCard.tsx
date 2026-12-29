import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { paths } from '@/app/paths';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import type { DashboardResume } from '@/types';

export function ResumeCard({ resume }: { resume: DashboardResume }) {
  const { t } = useTranslation();
  const percent = (resume.answered / resume.totalQuestions) * 100;

  return (
    <Card className="space-y-3 p-4 sm:p-5">
      <h2 className="text-base font-bold">{t('student.dashboard.continueTitle')}</h2>
      <div className="flex flex-wrap items-center gap-2">
        <Badge tone="warning">{t('student.dashboard.inProgress')}</Badge>
        <p className="font-semibold">{resume.testName}</p>
      </div>
      <Progress value={percent} label={resume.testName} />
      <p className="tabular text-sm text-muted-foreground">
        {t('student.dashboard.resumeProgress', { answered: resume.answered, total: resume.totalQuestions, minutes: resume.minutesLeft })}
      </p>
      <Button asChild className="w-full sm:w-auto">
        <Link to={paths.student.attempt(resume.attemptId)}>{t('student.dashboard.resume')}</Link>
      </Button>
    </Card>
  );
}
