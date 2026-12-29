import { useTranslation } from 'react-i18next';
import { cn } from '@/lib/cn';

export interface SectionTab {
  id: string;
  name: string;
  answered: number;
  total: number;
}

export interface SectionTabsProps {
  sections: SectionTab[];
  activeId: string;
  onSelect: (id: string) => void;
}

/** Jump between sections. Each tab shows how many questions are answered, for example "Physics 10/25". */
export function SectionTabs({ sections, activeId, onSelect }: SectionTabsProps) {
  const { t } = useTranslation();

  return (
    <nav aria-label={t('exam.attempt.sections')} className="shrink-0 overflow-x-auto border-b bg-card px-2">
      <ul className="flex gap-1">
        {sections.map((section) => {
          const active = section.id === activeId;
          return (
            <li key={section.id}>
              <button
                type="button"
                onClick={() => onSelect(section.id)}
                aria-current={active ? 'true' : undefined}
                className={cn(
                  'min-h-11 whitespace-nowrap border-b-[3px] px-3 text-sm',
                  active ? 'border-primary font-semibold text-primary-text' : 'border-transparent font-medium text-foreground',
                )}
              >
                {section.name}{' '}
                <span className="tabular text-xs font-medium text-muted-foreground">
                  {section.answered}/{section.total}
                </span>
              </button>
            </li>
          );
        })}
      </ul>
    </nav>
  );
}
