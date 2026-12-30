import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatDateTime } from '@/lib/format';
import type { AuditEntry } from '@/types';
import { useAudit } from './queries';

const PAGE_SIZE = 25;

/** Who changed what. Nobody can change or delete these lines. */
export function AuditPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.audit'));
  const [text, setText] = useState('');
  const [page, setPage] = useState(1);
  const action = useDebouncedValue(text.trim(), 350);
  const query = useAudit({ page, pageSize: PAGE_SIZE, ...(action ? { action } : {}) });
  useEffect(() => setPage(1), [action]);

  const columns: DataColumn<AuditEntry>[] = [
    { id: 'at', header: t('platform.audit.col.when'), cell: (row) => <span className="whitespace-nowrap">{formatDateTime(row.at)}</span> },
    {
      id: 'who',
      header: t('platform.audit.col.who'),
      cell: (row) => (
        <div>
          <p className="font-semibold">{row.actorName}</p>
          <p className="text-xs text-muted-foreground">{t(`platform.tag.${row.actorRole}`, { defaultValue: row.actorRole })}</p>
        </div>
      ),
    },
    {
      id: 'action',
      header: t('platform.audit.col.action'),
      className: 'min-w-56',
      cell: (row) => (
        <div>
          <p className="font-medium">{row.action}</p>
          <p className="break-all text-xs text-muted-foreground">
            {row.method} {row.path}
          </p>
        </div>
      ),
    },
    {
      id: 'result',
      header: t('platform.audit.col.result'),
      cell: (row) => <span className="tabular whitespace-nowrap">{t(row.statusCode < 400 ? 'platform.audit.done' : 'platform.audit.refused', { code: row.statusCode })}</span>,
    },
  ];

  return (
    <div className="space-y-4">
      <PageHeader title={t('nav.audit')} description={t('platform.audit.description')} />
      <div className="max-w-sm space-y-1.5">
        <Label htmlFor="audit-action">{t('platform.audit.filter')}</Label>
        <Input id="audit-action" type="search" placeholder="admin-tests" value={text} onChange={(event) => setText(event.target.value)} />
      </div>
      <DataTable<AuditEntry>
        caption={t('platform.audit.caption')}
        columns={columns}
        rows={query.data?.items}
        getRowId={(row) => row.id}
        isLoading={query.isPending}
        error={query.isError ? query.error : undefined}
        onRetry={() => void query.refetch()}
        minWidth={720}
        emptyTitle={t('platform.audit.empty')}
        emptyDescription={t('platform.audit.emptyText')}
        server={{ page, pageSize: query.data?.pageSize ?? PAGE_SIZE, total: query.data?.total ?? 0, onPageChange: setPage, isFetching: query.isFetching && !query.isPending }}
      />
    </div>
  );
}
