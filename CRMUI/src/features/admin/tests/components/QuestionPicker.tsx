import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { ChevronLeft, ChevronRight, Search } from 'lucide-react';
import { EmptyState } from '@/components/common/EmptyState';
import { ErrorState } from '@/components/common/ErrorState';
import { Button } from '@/components/ui/button';
import { Checkbox } from '@/components/ui/checkbox';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { getExamPreset } from '@/config/exams';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { GENERAL_STUDIES } from '@/lib/testRules';
import type { BuilderSection, ExamId, QuestionListItem } from '@/types';
import { DifficultyBadge } from '../../components/DifficultyBadge';
import { useQuestionPage } from '../../queries';

const PICKER_PAGE_SIZE = 6;

export interface QuestionPickerProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  exam: ExamId;
  sections: BuilderSection[];
  /** Every question already in the test, in any section. */
  taken: ReadonlySet<string>;
  onAdd: (sectionId: string, questions: QuestionListItem[]) => void;
}

function room(section: BuilderSection | undefined): number {
  return section ? Math.max(0, section.questionCount - section.questionIds.length) : 0;
}

function PickerBody({ onOpenChange, exam, sections, taken, onAdd }: Omit<QuestionPickerProps, 'open'>) {
  const { t } = useTranslation();
  const family = getExamPreset(exam).family;
  const firstWithRoom = sections.find((section) => room(section) > 0) ?? sections[0];

  const [sectionId, setSectionId] = useState(firstWithRoom?.id ?? '');
  const [search, setSearch] = useState('');
  const debounced = useDebouncedValue(search, 300);
  const [pageNumber, setPageNumber] = useState(1);
  const [chosen, setChosen] = useState<ReadonlyMap<string, QuestionListItem>>(new Map());

  const section = sections.find((item) => item.id === sectionId);
  const slots = room(section);
  const subject = section && section.subject !== GENERAL_STUDIES ? section.subject : undefined;

  const results = useQuestionPage({
    exam: family,
    status: 'published',
    page: pageNumber,
    pageSize: PICKER_PAGE_SIZE,
    ...(subject ? { subject } : {}),
    ...(debounced.trim() ? { search: debounced.trim() } : {}),
  });

  // A new search or section starts again from the first page.
  useEffect(() => {
    setPageNumber(1);
  }, [debounced, sectionId]);

  function chooseSection(id: string): void {
    setSectionId(id);
    // Questions picked for another section may not belong in this one.
    setChosen(new Map());
  }

  function toggle(question: QuestionListItem): void {
    const next = new Map(chosen);
    if (next.has(question.id)) next.delete(question.id);
    else if (next.size < slots) next.set(question.id, question);
    setChosen(next);
  }

  const pageCount = results.data ? Math.max(1, Math.ceil(results.data.total / PICKER_PAGE_SIZE)) : 1;
  const full = chosen.size >= slots;

  return (
    <>
      <DialogHeader>
        <DialogTitle>{t('admin.tests.picker.title')}</DialogTitle>
        <DialogDescription>{t('admin.tests.picker.hint')}</DialogDescription>
      </DialogHeader>

      <div className="grid gap-3 sm:grid-cols-2">
        <div className="space-y-1.5">
          <Label htmlFor="picker-section">{t('admin.tests.picker.section')}</Label>
          <Select id="picker-section" value={sectionId} onChange={(event) => chooseSection(event.target.value)}>
            {sections.map((item) => (
              <option key={item.id} value={item.id}>
                {t('admin.tests.picker.sectionOption', { name: item.name, added: item.questionIds.length, total: item.questionCount })}
              </option>
            ))}
          </Select>
        </div>
        <div className="space-y-1.5">
          <Label htmlFor="picker-search">{t('admin.tests.picker.search')}</Label>
          <div className="relative">
            <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
            <Input id="picker-search" type="search" className="pl-9" value={search} onChange={(event) => setSearch(event.target.value)} />
          </div>
        </div>
      </div>

      <p className="text-sm font-semibold" aria-live="polite">
        {slots === 0 ? t('admin.tests.picker.sectionFull') : t('admin.tests.picker.slots', { count: slots, selected: chosen.size })}
      </p>

      <div className="min-h-48">
        {results.isPending ? (
          <div role="status" aria-label={t('common.loading')} className="space-y-2">
            {Array.from({ length: 4 }, (_, index) => (
              <Skeleton key={index} className="h-16 rounded-xl" />
            ))}
          </div>
        ) : results.isError ? (
          <ErrorState error={results.error} onRetry={() => void results.refetch()} />
        ) : results.data.items.length === 0 ? (
          <EmptyState title={t('admin.tests.picker.noneTitle')} description={t('admin.tests.picker.noneText')} />
        ) : (
          <ul className="space-y-2" aria-busy={results.isFetching || undefined}>
            {results.data.items.map((question) => {
              const inTest = taken.has(question.id);
              const isChosen = chosen.has(question.id);
              const blocked = inTest || slots === 0 || (full && !isChosen);
              return (
                <li key={question.id}>
                  <label className={`flex cursor-pointer items-start gap-3 rounded-xl border p-3 ${isChosen ? 'border-2 border-primary bg-primary-soft' : 'border-input bg-card'} ${blocked ? 'cursor-not-allowed opacity-60' : ''}`}>
                    <Checkbox checked={isChosen || inTest} disabled={blocked} onChange={() => toggle(question)} className="mt-0.5" />
                    <span className="min-w-0 flex-1">
                      <span className="line-clamp-2 block text-sm font-medium">{question.stemPreview}</span>
                      <span className="mt-1 flex flex-wrap items-center gap-x-2 gap-y-1 text-xs text-muted-foreground">
                        <span className="tabular">{question.id}</span>
                        <span>{question.topic}</span>
                        <span>{t(`exam.questionType.${question.type}`)}</span>
                        <DifficultyBadge difficulty={question.difficulty} />
                        {inTest ? <span className="font-semibold text-primary-text">{t('admin.tests.picker.inTest')}</span> : null}
                      </span>
                    </span>
                  </label>
                </li>
              );
            })}
          </ul>
        )}
      </div>

      {results.data && results.data.total > PICKER_PAGE_SIZE ? (
        <div className="flex items-center justify-between gap-2">
          <p className="tabular text-sm text-muted-foreground">{t('admin.tests.picker.page', { page: pageNumber, pages: pageCount })}</p>
          <div className="flex gap-2">
            <Button variant="secondary" size="sm" onClick={() => setPageNumber((value) => Math.max(1, value - 1))} disabled={pageNumber <= 1}>
              <ChevronLeft aria-hidden="true" />
              {t('common.previous')}
            </Button>
            <Button variant="secondary" size="sm" onClick={() => setPageNumber((value) => Math.min(pageCount, value + 1))} disabled={pageNumber >= pageCount}>
              {t('common.next')}
              <ChevronRight aria-hidden="true" />
            </Button>
          </div>
        </div>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={() => onOpenChange(false)}>
          {t('common.cancel')}
        </Button>
        <Button
          disabled={chosen.size === 0 || !section}
          onClick={() => {
            if (!section) return;
            onAdd(section.id, [...chosen.values()]);
            onOpenChange(false);
          }}
        >
          {t('admin.tests.picker.add', { count: chosen.size })}
        </Button>
      </DialogFooter>
    </>
  );
}

/** Choose published questions from the bank and put them into a section of the test being built. */
export function QuestionPicker({ open, onOpenChange, ...rest }: QuestionPickerProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-2xl">
        {/* The body is only built while the dialog is open, so each opening starts with nothing chosen. */}
        {open ? <PickerBody onOpenChange={onOpenChange} {...rest} /> : null}
      </DialogContent>
    </Dialog>
  );
}
