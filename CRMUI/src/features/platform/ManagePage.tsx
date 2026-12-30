import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { FilterChips } from '@/components/common/FilterChips';
import { PageHeader } from '@/components/common/PageHeader';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatDateTime } from '@/lib/format';
import type { PlatformItem, PlatformKind } from '@/types';
import { useChangeItem, usePlatformItems } from './queries';

const kinds: readonly PlatformKind[] = ['people', 'tests', 'series', 'questions', 'batches', 'leads', 'coupons'];
const PAGE_SIZE = 20;

/** Where the super admin deletes anything, and brings it back. */
export function ManagePage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.manageAll'));
  const [kind, setKind] = useState<PlatformKind>('people');
  const [deleted, setDeleted] = useState(false);
  const [text, setText] = useState('');
  const [page, setPage] = useState(1);
  const search = useDebouncedValue(text.trim(), 350);
  const query = usePlatformItems(kind, { page, pageSize: PAGE_SIZE, deleted, ...(search ? { search } : {}) });
  const remove = useChangeItem('delete');
  const restore = useChangeItem('restore');
  const [target, setTarget] = useState<PlatformItem | null>(null);

  useEffect(() => setPage(1), [search]);

  async function confirm(): Promise<void> {
    if (!target) return;
    try {
      await (deleted ? restore : remove).mutateAsync({ kind, id: target.id });
      toast.success(t(deleted ? 'platform.manage.restored' : 'platform.manage.deleted', { name: target.title }));
    } catch (error) {
      toast.error(errorMessage(error));
      throw error;
    }
  }

  const columns: DataColumn<PlatformItem>[] = [
    {
      id: 'title',
      header: t('platform.manage.col.name'),
      className: 'min-w-56',
      cell: (row) => (
        <div>
          <p className="line-clamp-2 font-semibold">{row.title}</p>
          {row.detail ? <p className="break-words text-xs text-muted-foreground">{row.detail}</p> : null}
        </div>
      ),
    },
    { id: 'tag', header: t('platform.manage.col.tag'), cell: (row) => (row.tag ? <Badge tone="neutral">{t(`platform.tag.${row.tag}`, { defaultValue: row.tag })}</Badge> : null) },
    {
      id: 'when',
      header: t(deleted ? 'platform.manage.col.deleted' : 'platform.manage.col.created'),
      cell: (row) => <span className="whitespace-nowrap">{formatDateTime(deleted && row.deletedAt ? row.deletedAt : row.createdAt)}</span>,
    },
    {
      id: 'actions',
      header: t('platform.manage.col.actions'),
      hideHeader: true,
      align: 'right',
      cell: (row) =>
        deleted || row.canDelete ? (
          <Button variant={deleted ? 'secondary' : 'ghost'} size="sm" className={deleted ? 'min-h-11' : 'min-h-11 text-destructive-text'} onClick={() => setTarget(row)}>
            {t(deleted ? 'platform.manage.restore' : 'platform.manage.delete')}
            <span className="sr-only"> {row.title}</span>
          </Button>
        ) : (
          <span className="text-xs text-muted-foreground">{t('platform.manage.protected')}</span>
        ),
    },
  ];

  return (
    <div className="space-y-4">
      <PageHeader title={t('nav.manageAll')} description={t('platform.manage.description')} />
      <FilterChips<PlatformKind>
        label={t('platform.manage.kindLabel')}
        value={kind}
        onChange={(next) => {
          setKind(next);
          setPage(1);
        }}
        options={kinds.map((value) => ({ value, label: t(`platform.manage.kind.${value}`) }))}
      />
      <div className="flex flex-wrap items-end gap-3">
        <div className="min-w-60 flex-1 space-y-1.5 sm:max-w-sm">
          <Label htmlFor="manage-search">{t('platform.manage.search')}</Label>
          <Input id="manage-search" type="search" value={text} onChange={(event) => setText(event.target.value)} />
        </div>
        <FilterChips<'current' | 'deleted'>
          label={t('platform.manage.showLabel')}
          value={deleted ? 'deleted' : 'current'}
          onChange={(next) => {
            setDeleted(next === 'deleted');
            setPage(1);
          }}
          options={[
            { value: 'current', label: t('platform.manage.current') },
            { value: 'deleted', label: t('platform.manage.trash') },
          ]}
        />
      </div>
      <DataTable<PlatformItem>
        caption={t('platform.manage.caption')}
        columns={columns}
        rows={query.data?.items}
        getRowId={(row) => row.id}
        isLoading={query.isPending}
        error={query.isError ? query.error : undefined}
        onRetry={() => void query.refetch()}
        minWidth={720}
        emptyTitle={t(deleted ? 'platform.manage.trashEmpty' : 'platform.manage.empty')}
        emptyDescription={t('platform.manage.emptyText')}
        server={{ page, pageSize: query.data?.pageSize ?? PAGE_SIZE, total: query.data?.total ?? 0, onPageChange: setPage, isFetching: query.isFetching && !query.isPending }}
      />
      <p className="text-xs text-muted-foreground">{t('platform.manage.kept')}</p>
      <ConfirmDialog
        open={target !== null}
        onOpenChange={(open) => (open ? undefined : setTarget(null))}
        tone={deleted ? 'default' : 'destructive'}
        title={t(deleted ? 'platform.manage.restoreTitle' : 'platform.manage.deleteTitle', { name: target?.title ?? '' })}
        description={t(deleted ? 'platform.manage.restoreText' : `platform.manage.effect.${kind}`)}
        confirmLabel={t(deleted ? 'platform.manage.restore' : 'platform.manage.delete')}
        onConfirm={confirm}
      />
    </div>
  );
}
