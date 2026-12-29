import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { FileSpreadsheet, Plus } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { FilterChips } from '@/components/common/FilterChips';
import { PageHeader } from '@/components/common/PageHeader';
import { Button } from '@/components/ui/button';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatDate, formatNumber } from '@/lib/format';
import { schemeText } from '@/lib/testRules';
import type { ExamFamily, QuestionBankCounts, QuestionListItem } from '@/types';
import { DifficultyBadge } from '../components/DifficultyBadge';
import { QuestionStatusBadge } from '../components/StatusBadge';
import { useBulkQuestions, useQuestionPage, useTaxonomy } from '../queries';
import { AddToTestDialog } from './components/AddToTestDialog';
import { ChangeTopicDialog } from './components/ChangeTopicDialog';
import { QuestionFilters } from './components/QuestionFilters';
import { SelectionBar } from './components/SelectionBar';
import { filtersFromParams, hasActiveFilters, paramsFromFilters, queryFromFilters, type BankFilters } from './lib/filters';

type StatusChoice = BankFilters['status'];

function statusCount(counts: QuestionBankCounts | undefined, status: StatusChoice): string {
  if (!counts) return '';
  const value =
    status === 'all' ? counts.total : status === 'published' ? counts.published : status === 'draft' ? counts.draft : status === 'in-review' ? counts.inReview : counts.archived;
  return ` · ${formatNumber(value)}`;
}

export function QuestionBankPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.questionBank'));

  const [params, setParams] = useSearchParams();
  const filters = filtersFromParams(params);
  const page = useQuestionPage(queryFromFilters(filters));
  const taxonomy = useTaxonomy();
  const bulk = useBulkQuestions();

  const [selected, setSelected] = useState<Set<string>>(new Set());
  const [addOpen, setAddOpen] = useState(false);
  const [archiveOpen, setArchiveOpen] = useState(false);
  const [topicExam, setTopicExam] = useState<{ exam: ExamFamily | null } | null>(null);

  // Every row seen so far, so the selection can say which exams it covers even after the person turns the page.
  const seen = useRef(new Map<string, QuestionListItem>());
  useEffect(() => {
    page.data?.items.forEach((item) => seen.current.set(item.id, item));
  }, [page.data]);

  function change(patch: Partial<BankFilters>): void {
    setParams(paramsFromFilters({ ...filters, ...patch }), { replace: true });
    // A different list means a different selection.
    if (Object.keys(patch).some((key) => key !== 'page')) setSelected(new Set());
  }

  const counts = page.data?.counts;
  const ids = [...selected];

  async function runBulk(action: 'duplicate' | 'archive'): Promise<void> {
    try {
      const result = await bulk.mutateAsync({ ids, action });
      toast.success(t(action === 'duplicate' ? 'admin.questions.selection.duplicated' : 'admin.questions.selection.archived', { count: result.affected }));
      setSelected(new Set());
    } catch (error) {
      toast.error(errorMessage(error));
      throw error;
    }
  }

  function openChangeTopic(): void {
    const exams = new Set<ExamFamily>();
    for (const id of ids) {
      const row = seen.current.get(id);
      if (row) exams.add(row.exam);
    }
    const [only] = [...exams];
    setTopicExam({ exam: exams.size === 1 && only ? only : null });
  }

  async function changeTopic(subject: string, topic: string): Promise<void> {
    try {
      const result = await bulk.mutateAsync({ ids, action: 'change-topic', subject, topic });
      toast.success(t('admin.questions.changeTopic.done', { count: result.affected, topic }));
      setSelected(new Set());
    } catch (error) {
      toast.error(errorMessage(error));
      throw error;
    }
  }

  const columns: DataColumn<QuestionListItem>[] = [
    {
      id: 'question',
      header: t('admin.questions.col.question'),
      className: 'max-w-md',
      cell: (row) => (
        <div className="min-w-0">
          <Link to={paths.admin.questionEdit(row.id)} className="line-clamp-2 font-semibold hover:text-primary-text hover:underline">
            {row.stemPreview}
          </Link>
          <p className="tabular mt-0.5 text-xs text-muted-foreground">{row.id}</p>
        </div>
      ),
    },
    {
      id: 'where',
      header: t('admin.questions.col.where'),
      cell: (row) => (
        <div>
          <p className="font-medium">
            {t(`exam.family.${row.exam}`)} · {row.subject}
          </p>
          <p className="text-xs text-muted-foreground">{row.topic}</p>
        </div>
      ),
    },
    { id: 'type', header: t('admin.questions.col.type'), cell: (row) => t(`exam.questionType.${row.type}`) },
    { id: 'difficulty', header: t('admin.questions.col.difficulty'), cell: (row) => <DifficultyBadge difficulty={row.difficulty} /> },
    { id: 'marking', header: t('admin.questions.col.marking'), cell: (row) => <span className="tabular whitespace-nowrap">{schemeText(row.marking)}</span> },
    { id: 'used', header: t('admin.questions.col.used'), align: 'right', cell: (row) => <span className="tabular">{formatNumber(row.usedInTests)}</span> },
    { id: 'updated', header: t('admin.questions.col.updated'), cell: (row) => <span className="whitespace-nowrap">{formatDate(row.updatedAt)}</span> },
    { id: 'status', header: t('admin.questions.col.status'), cell: (row) => <QuestionStatusBadge status={row.status} /> },
  ];

  const filtered = hasActiveFilters(filters);

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.questionBank')}
        description={counts ? t('admin.questions.summary', { total: formatNumber(counts.total), published: formatNumber(counts.published), drafts: formatNumber(counts.draft) }) : undefined}
        actions={
          <>
            <Button asChild variant="secondary">
              <Link to={paths.admin.questionImport}>
                <FileSpreadsheet aria-hidden="true" />
                {t('admin.questions.import')}
              </Link>
            </Button>
            <Button asChild>
              <Link to={paths.admin.questionNew}>
                <Plus aria-hidden="true" />
                {t('admin.questions.new')}
              </Link>
            </Button>
          </>
        }
      />

      <FilterChips<StatusChoice>
        label={t('admin.questions.statusFilter')}
        value={filters.status}
        onChange={(status) => change({ status, page: 1 })}
        options={[
          { value: 'published', label: `${t('admin.questions.status.published')}${statusCount(counts, 'published')}` },
          { value: 'draft', label: `${t('admin.questions.status.draft')}${statusCount(counts, 'draft')}` },
          { value: 'in-review', label: `${t('admin.questions.status.in-review')}${statusCount(counts, 'in-review')}` },
          { value: 'archived', label: `${t('admin.questions.status.archived')}${statusCount(counts, 'archived')}` },
          { value: 'all', label: `${t('admin.questions.status.all')}${statusCount(counts, 'all')}` },
        ]}
      />

      <QuestionFilters filters={filters} taxonomy={taxonomy.data} onChange={change} />

      {selected.size > 0 ? (
        <SelectionBar
          count={selected.size}
          busy={bulk.isPending}
          onAddToTest={() => setAddOpen(true)}
          onChangeTopic={openChangeTopic}
          onDuplicate={() => void runBulk('duplicate').catch(() => undefined)}
          onArchive={() => setArchiveOpen(true)}
          onClear={() => setSelected(new Set())}
        />
      ) : null}

      <DataTable<QuestionListItem>
        caption={t('admin.questions.caption')}
        columns={columns}
        rows={page.data?.items}
        getRowId={(row) => row.id}
        isLoading={page.isPending}
        error={page.isError ? page.error : undefined}
        onRetry={() => void page.refetch()}
        selectable
        selectedIds={selected}
        onSelectedIdsChange={setSelected}
        minWidth={980}
        emptyTitle={filtered ? t('admin.questions.noMatchTitle') : t('admin.questions.emptyTitle')}
        emptyDescription={filtered ? t('admin.questions.noMatchText') : t('admin.questions.emptyText')}
        emptyAction={
          filtered ? (
            <Button variant="secondary" onClick={() => { setParams(new URLSearchParams(), { replace: true }); setSelected(new Set()); }}>
              {t('admin.questions.clearFilters')}
            </Button>
          ) : (
            <Button asChild>
              <Link to={paths.admin.questionNew}>{t('admin.questions.new')}</Link>
            </Button>
          )
        }
        server={{
          page: filters.page,
          pageSize: page.data?.pageSize ?? 10,
          total: page.data?.total ?? 0,
          onPageChange: (next) => change({ page: next }),
          isFetching: page.isFetching && !page.isPending,
        }}
      />

      <AddToTestDialog
        open={addOpen}
        onOpenChange={setAddOpen}
        questionIds={ids}
        onAdded={() => setSelected(new Set())}
      />

      <ConfirmDialog
        open={archiveOpen}
        onOpenChange={setArchiveOpen}
        tone="destructive"
        title={t('admin.questions.archiveConfirm.title', { count: selected.size })}
        description={t('admin.questions.archiveConfirm.text')}
        confirmLabel={t('admin.questions.archiveConfirm.confirm')}
        onConfirm={() => runBulk('archive')}
      />

      <ChangeTopicDialog
        open={topicExam !== null}
        onOpenChange={(open) => {
          if (!open) setTopicExam(null);
        }}
        count={selected.size}
        exam={topicExam?.exam ?? null}
        taxonomy={taxonomy.data}
        onSubmit={changeTopic}
      />
    </div>
  );
}
