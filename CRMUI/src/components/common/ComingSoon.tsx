import { useTranslation } from 'react-i18next';
import { Hammer } from 'lucide-react';
import { Card } from '@/components/ui/card';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { PageHeader } from './PageHeader';

export interface ComingSoonProps {
  title: string;
  /** The build module that delivers this screen, for example 2. */
  module: number;
  /** The matching board in the design file, for example "S1 · Student dashboard". */
  designBoard: string;
}

/** Placeholder for screens that a later module builds. Every route works from day one. */
export function ComingSoon({ title, module, designBoard }: ComingSoonProps) {
  const { t } = useTranslation();
  useDocumentTitle(title);

  return (
    <div className="space-y-4">
      <PageHeader title={title} />
      <Card className="flex flex-col items-center gap-3 p-8 text-center">
        <span aria-hidden="true" className="flex size-12 items-center justify-center rounded-full bg-primary-soft text-primary-text">
          <Hammer className="size-6" />
        </span>
        <p className="text-base font-bold">{t('common.comingSoon', { module })}</p>
        <p className="text-sm text-muted-foreground">{t('common.comingSoonDesign', { board: designBoard })}</p>
      </Card>
    </div>
  );
}
