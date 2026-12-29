import { useTranslation } from 'react-i18next';
import { ChevronDown } from 'lucide-react';
import { Card, CardHeader, CardTitle } from '@/components/ui/card';

const questions = ['faq1', 'faq2', 'faq3', 'faq4'] as const;

/** Native <details> elements: keyboard and screen-reader support come with the browser. */
export function SeriesFaq() {
  const { t } = useTranslation();

  return (
    <Card>
      <CardHeader>
        <CardTitle>{t('public.seriesDetail.faqTitle')}</CardTitle>
      </CardHeader>
      <div className="divide-y border-t">
        {questions.map((key) => (
          <details key={key} className="group px-4 sm:px-5">
            <summary className="flex min-h-12 cursor-pointer list-none items-center justify-between gap-3 py-3 font-semibold [&::-webkit-details-marker]:hidden">
              {t(`public.seriesDetail.${key}Q`)}
              <ChevronDown className="size-4 shrink-0 transition-transform group-open:rotate-180" aria-hidden="true" />
            </summary>
            <p className="pb-4 text-sm text-muted-foreground">{t(`public.seriesDetail.${key}A`)}</p>
          </details>
        ))}
      </div>
    </Card>
  );
}
