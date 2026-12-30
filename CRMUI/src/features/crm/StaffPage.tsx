import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Check, Minus, Plus } from 'lucide-react';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { PageHeader } from '@/components/common/PageHeader';
import { Avatar } from '@/components/ui/avatar';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { staffRoles } from '@/config/crm';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { formatDate, formatTime } from '@/lib/format';
import { can, permissionList } from '@/lib/permissions';
import type { StaffMember, StaffRole } from '@/types';
import { lastActiveOf } from '../admin/students/lib/lastActive';
import { ApplicationsPanel } from './components/ApplicationsPanel';
import { StaffDialog } from './components/StaffDialog';
import { useStaff } from './queries';

const roleTone = { admin: 'primary', teacher: 'neutral', counsellor: 'marked', accounts: 'success' } as const satisfies Record<StaffRole, string>;

/** The roles shown as columns of the table below. The student has no staff permissions, so it has no column. */
const matrixRoles: readonly StaffRole[] = ['teacher', 'counsellor', 'accounts', 'admin'];

function LastActive({ iso }: { iso: string | null }) {
  const { t } = useTranslation();
  const value = lastActiveOf(iso, new Date());
  switch (value.kind) {
    case 'never':
      return <span className="text-muted-foreground">{t('crm.staff.lastActive.never')}</span>;
    case 'today':
      return <span className="whitespace-nowrap">{t('crm.staff.lastActive.today', { time: formatTime(value.at).toLowerCase() })}</span>;
    case 'yesterday':
      return <span className="whitespace-nowrap">{t('crm.staff.lastActive.yesterday')}</span>;
    case 'days':
      return <span className="whitespace-nowrap">{t('crm.staff.lastActive.days', { count: value.days })}</span>;
    case 'date':
      return <span className="whitespace-nowrap">{formatDate(value.at)}</span>;
  }
}

function PermissionMatrix() {
  const { t } = useTranslation();
  return (
    <Card className="p-4" aria-labelledby="matrix-title">
      <h2 id="matrix-title" className="mb-3 text-base font-bold">
        {t('crm.staff.matrixTitle')}
      </h2>
      <div className="overflow-x-auto">
        <table className="w-full min-w-[34rem] border-collapse text-sm">
          <caption className="sr-only">{t('crm.staff.matrixCaption')}</caption>
          <thead>
            <tr className="border-b text-left">
              <th scope="col" className="py-2 pr-3 font-semibold">
                {t('crm.staff.permission')}
              </th>
              {matrixRoles.map((role) => (
                <th key={role} scope="col" className="px-3 py-2 text-center font-semibold">
                  {t(`crm.staff.roles.${role}`)}
                </th>
              ))}
            </tr>
          </thead>
          <tbody>
            {permissionList.map((permission) => (
              <tr key={permission} className="border-b last:border-b-0">
                <th scope="row" className="py-2 pr-3 text-left font-medium">
                  {t(`crm.staff.permissions.${permission}`)}
                </th>
                {matrixRoles.map((role) => {
                  const allowed = can(role, permission);
                  return (
                    <td key={role} className="px-3 py-2 text-center">
                      {allowed ? <Check className="mx-auto size-4 text-success-text" aria-hidden="true" /> : <Minus className="mx-auto size-4 text-muted-foreground" aria-hidden="true" />}
                      <span className="sr-only">{allowed ? t('crm.staff.allowed') : t('crm.staff.notAllowed')}</span>
                    </td>
                  );
                })}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </Card>
  );
}

export function StaffPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.staff'));

  const { user } = useAuth();
  const staff = useStaff();
  const [dialog, setDialog] = useState<{ open: boolean; member: StaffMember | null }>({ open: false, member: null });

  const columns: DataColumn<StaffMember>[] = [
    {
      id: 'name',
      header: t('crm.staff.col.name'),
      className: 'min-w-56',
      sortValue: (row) => row.name.toLowerCase(),
      cell: (row) => (
        <div className="flex items-center gap-3">
          <Avatar name={row.name} />
          <div className="min-w-0">
            <p className="font-semibold">
              {row.name}
              {row.isYou ? <span className="ml-1.5 text-xs font-medium text-muted-foreground">{t('crm.staff.you')}</span> : null}
            </p>
            <p className="break-all text-xs text-muted-foreground">{row.email}</p>
          </div>
        </div>
      ),
    },
    {
      id: 'role',
      header: t('crm.staff.col.role'),
      sortValue: (row) => staffRoles.indexOf(row.role),
      cell: (row) => (
        <div>
          <Badge tone={roleTone[row.role]}>{t(`crm.staff.roles.${row.role}`)}</Badge>
          {row.area ? <p className="mt-0.5 text-xs text-muted-foreground">{row.area}</p> : null}
        </div>
      ),
    },
    { id: 'last', header: t('crm.staff.col.lastActive'), sortValue: (row) => row.lastActiveAt ?? '', cell: (row) => <LastActive iso={row.lastActiveAt} /> },
    {
      id: 'actions',
      header: t('crm.staff.col.actions'),
      hideHeader: true,
      align: 'right',
      cell: (row) =>
        row.role === 'admin' && user?.role !== 'superadmin' ? (
          <span className="text-xs text-muted-foreground">{t('crm.staff.onlySuperAdmin')}</span>
        ) : (
          <Button variant="secondary" size="sm" onClick={() => setDialog({ open: true, member: row })}>
            {t('crm.staff.edit')}
            <span className="sr-only"> {row.name}</span>
          </Button>
        ),
    },
  ];

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('crm.staff.title')}
        {...(staff.data ? { description: t('crm.staff.subtitle', { count: staff.data.length }) } : {})}
        actions={
          <Button onClick={() => setDialog({ open: true, member: null })}>
            <Plus aria-hidden="true" />
            {t('crm.staff.invite')}
          </Button>
        }
      />

      <ApplicationsPanel />

      <DataTable<StaffMember>
        caption={t('crm.staff.caption')}
        columns={columns}
        rows={staff.data}
        getRowId={(row) => row.id}
        isLoading={staff.isPending}
        error={staff.isError ? staff.error : undefined}
        onRetry={() => void staff.refetch()}
        minWidth={640}
        emptyTitle={t('crm.staff.emptyTitle')}
        emptyDescription={t('crm.staff.emptyText')}
      />

      <PermissionMatrix />

      <StaffDialog open={dialog.open} onOpenChange={(open) => setDialog((current) => ({ ...current, open }))} member={dialog.member} />
    </div>
  );
}
