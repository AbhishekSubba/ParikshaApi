import { useTranslation } from 'react-i18next';
import { AlertCircle } from 'lucide-react';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { Badge } from '@/components/ui/badge';
import type { ImportRowError } from '@/types';

/** The rows that will be skipped, with what is wrong and how to fix it. */
export function ErrorRows({ errors }: { errors: ImportRowError[] }) {
  const { t } = useTranslation();

  const columns: DataColumn<ImportRowError>[] = [
    { id: 'row', header: t('admin.import.col.row'), sortValue: (row) => row.row, cell: (row) => <span className="tabular font-semibold">{row.row}</span> },
    { id: 'column', header: t('admin.import.col.column'), cell: (row) => <span className="whitespace-nowrap">{row.column}</span> },
    {
      id: 'problem',
      header: t('admin.import.col.problem'),
      className: 'min-w-64',
      cell: (row) => (
        <div className="flex items-start gap-2">
          <Badge tone="destructive" className="shrink-0">
            <AlertCircle className="size-3" aria-hidden="true" />
            {t('admin.import.errorChip')}
          </Badge>
          <span>{row.message}</span>
        </div>
      ),
    },
    { id: 'fix', header: t('admin.import.col.fix'), className: 'min-w-48', cell: (row) => row.fix },
  ];

  return <DataTable<ImportRowError> caption={t('admin.import.errorsCaption')} columns={columns} rows={errors} getRowId={(row) => `${row.row}-${row.column}`} pageSize={10} minWidth={720} />;
}
