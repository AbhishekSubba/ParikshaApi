import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Search } from 'lucide-react';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { examFamilies } from '@/config/exams';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import type { TaxonomyExam } from '@/types';
import { subjectsOf, topicsOf } from '../../lib/taxonomy';
import { difficulties, questionTypes, type BankFilters } from '../lib/filters';

export interface QuestionFiltersProps {
  filters: BankFilters;
  taxonomy: TaxonomyExam[] | undefined;
  onChange: (patch: Partial<BankFilters>) => void;
}

/** The search box and the five drop-downs above the question table. Choosing a broader one clears the narrower ones under it. */
export function QuestionFilters({ filters, taxonomy, onChange }: QuestionFiltersProps) {
  const { t } = useTranslation();
  const [text, setText] = useState(filters.search);
  const debounced = useDebouncedValue(text, 350);
  const latest = useRef(filters.search);
  latest.current = filters.search;

  // Send the search to the address once typing pauses. Skip it when the address already says the same.
  useEffect(() => {
    if (debounced.trim() !== latest.current.trim()) onChange({ search: debounced, page: 1 });
    // onChange is new on every render of the parent, and only the debounced text should start a search.
  }, [debounced]);

  // The address changed from outside, for example "Clear filters" or the back button.
  useEffect(() => {
    setText(filters.search);
  }, [filters.search]);

  const subjects = subjectsOf(taxonomy ?? [], filters.exam);
  const topics = topicsOf(taxonomy ?? [], filters.exam, filters.subject);

  return (
    <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-6">
      <div className="space-y-1.5 sm:col-span-2 lg:col-span-2">
        <Label htmlFor="bank-search">{t('admin.questions.search')}</Label>
        <div className="relative">
          <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
          <Input
            id="bank-search"
            type="search"
            className="pl-9"
            value={text}
            placeholder={t('admin.questions.searchPlaceholder')}
            onChange={(event) => setText(event.target.value)}
          />
        </div>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="bank-exam">{t('admin.questions.exam')}</Label>
        <Select
          id="bank-exam"
          value={filters.exam}
          onChange={(event) => {
            const exam = examFamilies.find((family) => family === event.target.value) ?? '';
            // A subject or topic of another exam may not exist in this one, so they start again.
            onChange({ exam, subject: '', topic: '', page: 1 });
          }}
        >
          <option value="">{t('exam.all')}</option>
          {examFamilies.map((family) => (
            <option key={family} value={family}>
              {t(`exam.family.${family}`)}
            </option>
          ))}
        </Select>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="bank-subject">{t('admin.questions.subject')}</Label>
        <Select id="bank-subject" value={filters.subject} onChange={(event) => onChange({ subject: event.target.value, topic: '', page: 1 })} disabled={!taxonomy}>
          <option value="">{t('admin.questions.allSubjects')}</option>
          {subjects.map((subject) => (
            <option key={subject} value={subject}>
              {subject}
            </option>
          ))}
        </Select>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="bank-topic">{t('admin.questions.topic')}</Label>
        <Select id="bank-topic" value={filters.topic} onChange={(event) => onChange({ topic: event.target.value, page: 1 })} disabled={!filters.subject}>
          <option value="">{filters.subject ? t('admin.questions.allTopics') : t('admin.questions.chooseSubjectFirst')}</option>
          {topics.map((topic) => (
            <option key={topic} value={topic}>
              {topic}
            </option>
          ))}
        </Select>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="bank-type">{t('admin.questions.type')}</Label>
        <Select
          id="bank-type"
          value={filters.type}
          onChange={(event) => onChange({ type: questionTypes.find((type) => type === event.target.value) ?? '', page: 1 })}
        >
          <option value="">{t('admin.questions.allTypes')}</option>
          {questionTypes.map((type) => (
            <option key={type} value={type}>
              {t(`exam.questionType.${type}`)}
            </option>
          ))}
        </Select>
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="bank-difficulty">{t('admin.questions.difficulty')}</Label>
        <Select
          id="bank-difficulty"
          value={filters.difficulty}
          onChange={(event) => onChange({ difficulty: difficulties.find((level) => level === event.target.value) ?? '', page: 1 })}
        >
          <option value="">{t('admin.questions.allDifficulties')}</option>
          {difficulties.map((level) => (
            <option key={level} value={level}>
              {t(`result.difficulty.${level}`)}
            </option>
          ))}
        </Select>
      </div>
    </div>
  );
}
