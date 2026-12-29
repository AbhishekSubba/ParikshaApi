import { useTranslation } from 'react-i18next';
import { cn } from '@/lib/cn';
import { useScrollSpy } from '../hooks/useScrollSpy';
import { scrollToSection } from '../lib/scroll';

export const resultSections = [
  { id: 'result-overview', labelKey: 'result.nav.overview' },
  { id: 'result-sections', labelKey: 'result.nav.sections' },
  { id: 'result-topics', labelKey: 'result.nav.topics' },
  { id: 'result-review', labelKey: 'result.nav.review' },
] as const;

const ids = resultSections.map((section) => section.id);

/** A sticky menu that jumps within the page and shows which part is being read. */
export function ResultNav() {
  const { t } = useTranslation();
  const active = useScrollSpy(ids);

  return (
    <nav
      aria-label={t('result.nav.label')}
      className="sticky top-[61px] z-20 -mx-4 border-b bg-background/95 px-4 backdrop-blur print:hidden"
    >
      <ul className="flex gap-1 overflow-x-auto py-1.5">
        {resultSections.map((section) => {
          const current = active === section.id;
          return (
            <li key={section.id} className="shrink-0">
              <a
                href={`#${section.id}`}
                aria-current={current ? 'location' : undefined}
                onClick={(event) => {
                  event.preventDefault();
                  scrollToSection(section.id);
                }}
                className={cn(
                  'inline-flex min-h-11 items-center rounded-xl px-3.5 text-sm hover:bg-muted',
                  current ? 'bg-primary-soft font-bold text-primary-text' : 'font-medium text-foreground',
                )}
              >
                {t(section.labelKey)}
              </a>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
