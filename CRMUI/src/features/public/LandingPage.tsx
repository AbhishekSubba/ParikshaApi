import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Check, ChevronRight } from 'lucide-react';
import { paths } from '@/app/paths';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { examFamilies } from '@/config/exams';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { SampleResultCard } from './components/SampleResultCard';

const points = ['point1', 'point2', 'point3'] as const;
const features = ['feature1', 'feature2', 'feature3'] as const;

export function LandingPage() {
  const { t } = useTranslation();
  useDocumentTitle('');

  return (
    <>
      <section className="mx-auto flex max-w-6xl flex-wrap items-center gap-8 px-4 py-10 md:py-14">
        <div className="flex min-w-0 flex-1 basis-[26rem] flex-col gap-5">
          <p className="text-xs font-bold tracking-wider text-primary-text">{t('public.landing.eyebrow')}</p>
          <h1 className="text-4xl font-bold leading-tight md:text-[44px] md:leading-[52px]">{t('public.landing.title')}</h1>
          <p className="max-w-xl text-lg text-muted-foreground">{t('public.landing.subtitle')}</p>
          <div className="flex flex-wrap gap-3">
            <Button asChild size="lg">
              <Link to={paths.previousYearPapers}>{t('public.landing.startFree')}</Link>
            </Button>
            <Button asChild size="lg" variant="secondary">
              <Link to={paths.seriesList}>{t('public.landing.seeSeries')}</Link>
            </Button>
          </div>
          <ul className="flex flex-wrap gap-x-5 gap-y-2 text-sm text-muted-foreground">
            {points.map((key) => (
              <li key={key} className="flex items-center gap-1.5">
                <Check className="size-4 text-success-text" aria-hidden="true" />
                {t(`public.landing.${key}`)}
              </li>
            ))}
          </ul>
        </div>
        <div className="flex flex-1 basis-[22rem] justify-center">
          <SampleResultCard />
        </div>
      </section>

      <section aria-labelledby="pick-exam" className="mx-auto max-w-6xl space-y-4 px-4 pb-8">
        <h2 id="pick-exam" className="text-[22px] font-bold leading-7">
          {t('public.landing.pickExam')}
        </h2>
        <ul className="grid gap-3 sm:grid-cols-2 lg:grid-cols-5">
          {examFamilies.map((family) => (
            <li key={family}>
              <Link
                to={`${paths.seriesList}?exam=${family}`}
                className="flex h-full min-h-11 flex-col gap-1.5 rounded-2xl border bg-card p-4 text-foreground hover:border-primary"
              >
                <span className="font-bold">{t(`public.landing.exams.${family}.name`)}</span>
                <span className="text-[13px] text-muted-foreground">{t(`public.landing.exams.${family}.description`)}</span>
                <span className="mt-1.5 inline-flex items-center gap-0.5 text-[13px] font-semibold text-primary-text">
                  {t('public.landing.viewSeries')}
                  <ChevronRight className="size-4" aria-hidden="true" />
                </span>
              </Link>
            </li>
          ))}
        </ul>
      </section>

      <section aria-labelledby="why" className="mx-auto max-w-6xl space-y-4 px-4 pb-12">
        <h2 id="why" className="text-[22px] font-bold leading-7">
          {t('public.landing.featuresTitle')}
        </h2>
        <div className="grid gap-3 md:grid-cols-3">
          {features.map((key) => (
            <Card key={key} className="p-4 sm:p-5">
              <h3 className="font-bold">{t(`public.landing.${key}Title`)}</h3>
              <p className="mt-1.5 text-sm text-muted-foreground">{t(`public.landing.${key}Text`)}</p>
            </Card>
          ))}
        </div>
      </section>
    </>
  );
}
