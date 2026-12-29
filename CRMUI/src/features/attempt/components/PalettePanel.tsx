import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { PaletteLegend, QuestionPalette, type PaletteItem } from '@/components/exam/QuestionPalette';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/cn';
import type { StatusCounts } from '../state/attemptReducer';

export interface PaletteSection {
  id: string;
  name: string;
  total: number;
  answered: number;
  items: PaletteItem[];
  counts: StatusCounts;
}

export interface PalettePanelProps {
  sections: PaletteSection[];
  /** The section the current question is in. The panel opens on it. Give the panel a new key when this changes. */
  activeSectionId: string;
  currentId: string;
  onSelect: (questionId: string) => void;
  onOpenInstructions: () => void;
  onSubmit: () => void;
}

/** Section buttons, the legend with counts, the number grid, and the two buttons that end or explain the test. */
export function PalettePanel({ sections, activeSectionId, currentId, onSelect, onOpenInstructions, onSubmit }: PalettePanelProps) {
  const { t } = useTranslation();
  const [pickedId, setPickedId] = useState(activeSectionId);
  const shown = sections.find((section) => section.id === pickedId) ?? sections[0];
  if (!shown) return null;

  return (
    <div className="flex flex-col gap-3">
      {sections.length > 1 ? (
        <div role="group" aria-label={t('exam.attempt.sections')} className="flex gap-1.5">
          {sections.map((section) => {
            const picked = section.id === shown.id;
            return (
              <button
                key={section.id}
                type="button"
                aria-pressed={picked}
                onClick={() => setPickedId(section.id)}
                className={cn(
                  'min-h-11 flex-1 rounded-xl border-2 px-1 text-[13px] leading-tight',
                  picked ? 'border-primary bg-primary-soft font-semibold text-primary-text' : 'border-input bg-card font-medium',
                )}
              >
                {section.name}
                <br />
                <span className="tabular text-[11px] font-medium text-muted-foreground">
                  {section.answered}/{section.total}
                </span>
              </button>
            );
          })}
        </div>
      ) : null}

      <PaletteLegend counts={shown.counts} />
      <QuestionPalette items={shown.items} currentId={currentId} onSelect={onSelect} label={t('exam.palette.group', { section: shown.name })} />

      <div className="flex gap-2">
        <Button variant="secondary" size="lg" className="flex-1" onClick={onOpenInstructions}>
          {t('exam.attempt.instructions')}
        </Button>
        <Button size="lg" className="flex-1" onClick={onSubmit}>
          {t('exam.attempt.submit')}
        </Button>
      </div>
    </div>
  );
}
