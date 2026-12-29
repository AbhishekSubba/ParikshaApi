import { useTranslation } from 'react-i18next';
import { Card } from '@/components/ui/card';
import { Progress } from '@/components/ui/progress';
import type { SubjectAverage } from '@/types';

export interface SubjectAveragesProps {
  subjects: SubjectAverage[];
}

/** The average marks in each subject, as a bar against the marks the subject carries. */
export function SubjectAverages({ subjects }: SubjectAveragesProps) {
  const { t } = useTranslation();

  return (
    <Card role="region" aria-labelledby="subjects-title" className="space-y-4 p-4 sm:p-5">
      <h2 id="subjects-title" className="text-base font-bold">
        {t('admin.analytics.subjects.title')}
      </h2>

      {subjects.length === 0 ? (
        <p className="py-4 text-center text-sm text-muted-foreground">{t('admin.analytics.subjects.empty')}</p>
      ) : (
        <ul className="space-y-4">
          {subjects.map((subject) => {
            const percent = subject.max === 0 ? 0 : (subject.average / subject.max) * 100;
            return (
              <li key={subject.name} className="space-y-1.5">
                <div className="flex items-baseline justify-between gap-3 text-sm">
                  <span className="font-semibold">{subject.name}</span>
                  <span className="tabular text-muted-foreground">{t('admin.analytics.subjects.value', { average: subject.average, max: subject.max })}</span>
                </div>
                <Progress value={percent} label={t('admin.analytics.subjects.bar', { name: subject.name })} barClassName="bg-primary" />
              </li>
            );
          })}
        </ul>
      )}
    </Card>
  );
}
