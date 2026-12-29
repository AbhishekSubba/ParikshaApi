import { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import type { TFunction } from 'i18next';
import { useTranslation } from 'react-i18next';
import { Plus } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { DataTable, type DataColumn } from '@/components/common/DataTable';
import { EmptyState } from '@/components/common/EmptyState';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Skeleton } from '@/components/ui/skeleton';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { cn } from '@/lib/cn';
import { formatDate, formatDateTime, formatDay, formatNumber } from '@/lib/format';
import { todayIst } from '@/lib/ist';
import type { Campaign, WhatsAppOverview, WhatsAppTemplate } from '@/types';
import { CampaignDialog, type CampaignPreset } from './components/CampaignDialog';
import { CampaignStatusBadge, TemplateStatusBadge, TemplateText } from './components/TemplateParts';
import { TemplateDialog } from './components/TemplateDialog';
import { audienceLabel } from './components/text';
import { useCreateCampaign, useWhatsAppOverview } from './queries';

/** WhatsApp reviews a template for a day or two. The demo checks again every few seconds so you can watch it change. */
const REVIEW_POLL_MS = 10_000;

function PageSkeleton() {
  return (
    <div className="space-y-4">
      <div className="grid gap-4 lg:grid-cols-[minmax(0,22rem)_minmax(0,1fr)]">
        <Skeleton className="h-96 w-full rounded-2xl" />
        <Skeleton className="h-96 w-full rounded-2xl" />
      </div>
      <Skeleton className="h-56 w-full rounded-2xl" />
    </div>
  );
}

function templateNote(t: TFunction, template: WhatsAppTemplate): string {
  if (template.status === 'approved') return t('crm.whatsapp.used', { count: template.usedCount });
  if (template.status === 'in-review') return template.submittedOn ? t('crm.whatsapp.waitingSince', { date: formatDay(template.submittedOn) }) : t('crm.whatsapp.waiting');
  return t('crm.whatsapp.changesNeeded');
}

interface BodyProps {
  overview: WhatsAppOverview;
  onNewTemplate: () => void;
  onEditTemplate: (template: WhatsAppTemplate) => void;
}

function WhatsAppBody({ overview, onNewTemplate, onEditTemplate }: BodyProps) {
  const { t } = useTranslation();
  const createCampaign = useCreateCampaign();
  const [selectedId, setSelectedId] = useState('');
  const [confirmOpen, setConfirmOpen] = useState(false);

  const selected = overview.templates.find((template) => template.id === selectedId) ?? overview.templates[0];
  const audience = selected?.suggestedAudience ? overview.audiences.find((item) => item.key === selected.suggestedAudience) : undefined;
  const canSend = selected?.status === 'approved' && audience !== undefined && audience.recipients > 0;

  async function sendNow(): Promise<void> {
    if (!selected || !audience) return;
    try {
      await createCampaign.mutateAsync({
        name: t('crm.whatsapp.autoName', { template: selected.name, date: formatDay(todayIst()) }),
        templateId: selected.id,
        audience: audience.key,
        when: 'now',
      });
      toast.success(t('crm.campaign.done.sent', { name: selected.name }));
    } catch (error) {
      toast.error(errorMessage(error));
      throw error;
    }
  }

  const columns: DataColumn<Campaign>[] = [
    {
      id: 'name',
      header: t('crm.whatsapp.col.campaign'),
      className: 'min-w-48',
      cell: (row) => (
        <div className="min-w-0">
          <p className="font-semibold">{row.name}</p>
          <p className="text-xs text-muted-foreground">{row.templateName}</p>
        </div>
      ),
    },
    {
      id: 'audience',
      header: t('crm.whatsapp.col.audience'),
      cell: (row) => (
        <div>
          {audienceLabel(t, row.audienceKey, row.audienceName)}
          <p className="text-xs text-muted-foreground">{t('crm.whatsapp.students', { count: row.recipients })}</p>
        </div>
      ),
    },
    { id: 'sent', header: t('crm.whatsapp.col.sent'), cell: (row) => <span className="whitespace-nowrap">{formatDateTime(row.scheduledAt)}</span> },
    { id: 'delivered', header: t('crm.whatsapp.col.delivered'), align: 'right', cell: (row) => <span className="tabular">{row.delivered === undefined ? '–' : formatNumber(row.delivered)}</span> },
    { id: 'read', header: t('crm.whatsapp.col.read'), align: 'right', cell: (row) => <span className="tabular">{row.read === undefined ? '–' : formatNumber(row.read)}</span> },
    { id: 'replied', header: t('crm.whatsapp.col.replied'), align: 'right', cell: (row) => <span className="tabular">{row.replied === undefined ? '–' : formatNumber(row.replied)}</span> },
    { id: 'status', header: t('crm.whatsapp.col.status'), cell: (row) => <CampaignStatusBadge status={row.status} /> },
  ];

  return (
    <div className="space-y-4">
      <div className="grid items-start gap-4 lg:grid-cols-[minmax(0,22rem)_minmax(0,1fr)]">
        <Card className="p-4" aria-labelledby="templates-title">
          <h2 id="templates-title" className="mb-2 text-base font-bold">
            {t('crm.whatsapp.templates')}
          </h2>
          {overview.templates.length === 0 ? (
            <EmptyState
              title={t('crm.whatsapp.noTemplatesTitle')}
              description={t('crm.whatsapp.noTemplatesText')}
              action={
                <Button onClick={onNewTemplate}>
                  <Plus aria-hidden="true" />
                  {t('crm.whatsapp.newTemplate')}
                </Button>
              }
              className="py-6"
            />
          ) : (
            <ul className="space-y-1.5">
              {overview.templates.map((template) => (
                <li key={template.id}>
                  <button
                    type="button"
                    aria-pressed={template.id === selected?.id}
                    onClick={() => setSelectedId(template.id)}
                    className={cn(
                      'flex min-h-14 w-full items-center justify-between gap-2 rounded-xl border px-3 py-2 text-left transition-colors',
                      template.id === selected?.id ? 'border-primary bg-primary-soft' : 'bg-card hover:bg-muted',
                    )}
                  >
                    <span className="min-w-0">
                      <span className="block text-sm font-semibold">{template.name}</span>
                      <span className="block text-xs text-muted-foreground">{templateNote(t, template)}</span>
                    </span>
                    <TemplateStatusBadge status={template.status} />
                  </button>
                </li>
              ))}
            </ul>
          )}
        </Card>

        {selected ? (
          <Card className="space-y-4 p-4" aria-labelledby="preview-title">
            <div className="flex items-start justify-between gap-2">
              <h2 id="preview-title" className="text-base font-bold">
                {selected.name}
              </h2>
              <TemplateStatusBadge status={selected.status} />
            </div>

            <div className="rounded-2xl bg-muted p-3">
              <div className="max-w-md rounded-2xl rounded-tl-sm bg-card p-3 text-sm leading-6 shadow-sm">
                <p className="whitespace-pre-line break-words">
                  <TemplateText body={selected.body} />
                </p>
                <p className="mt-1 text-right text-xs text-muted-foreground">{t('crm.whatsapp.sender')}</p>
              </div>
            </div>

            {selected.variables.length > 0 ? (
              <div className="space-y-1.5">
                <p className="text-xs font-semibold text-muted-foreground">{t('crm.whatsapp.filledFrom')}</p>
                <ul className="flex flex-wrap gap-1.5">
                  {selected.variables.map((variable) => (
                    <li key={variable}>
                      <Badge tone="primary">[{variable}]</Badge>
                    </li>
                  ))}
                </ul>
              </div>
            ) : null}

            {selected.status === 'rejected' && selected.rejectionReason ? (
              <p role="note" className="rounded-xl bg-destructive-soft p-3 text-sm text-destructive-text">
                <span className="font-semibold">{t('crm.whatsapp.rejectedBecause')}</span> {selected.rejectionReason}
              </p>
            ) : null}
            {selected.status === 'in-review' ? (
              <p role="note" className="rounded-xl bg-warning-soft p-3 text-sm text-warning-text">
                {t('crm.whatsapp.inReviewNote', { date: selected.submittedOn ? formatDate(selected.submittedOn) : '' })}
              </p>
            ) : null}

            <div className="flex flex-wrap gap-2">
              <Button variant="secondary" onClick={() => onEditTemplate(selected)} disabled={selected.status === 'in-review'}>
                {selected.status === 'rejected' ? t('crm.whatsapp.editAndResend') : t('crm.whatsapp.edit')}
              </Button>
              {canSend && audience ? (
                <Button onClick={() => setConfirmOpen(true)}>
                  {selected.suggestedAudience === 'overdue-fees'
                    ? t('crm.whatsapp.sendOverdue', { count: audience.recipients })
                    : t('crm.whatsapp.sendTo', { count: audience.recipients, audience: audienceLabel(t, audience.key, audience.name) })}
                </Button>
              ) : null}
            </div>
            <p className="text-xs text-muted-foreground">{t('crm.whatsapp.consentNote')}</p>
          </Card>
        ) : null}
      </div>

      <section aria-labelledby="campaigns-title" className="space-y-2">
        <h2 id="campaigns-title" className="text-base font-bold">
          {t('crm.whatsapp.campaigns')}
        </h2>
        <DataTable<Campaign>
          caption={t('crm.whatsapp.campaignsCaption')}
          columns={columns}
          rows={overview.campaigns}
          getRowId={(row) => row.id}
          minWidth={860}
          emptyTitle={t('crm.whatsapp.noCampaignsTitle')}
          emptyDescription={t('crm.whatsapp.noCampaignsText')}
        />
      </section>

      {selected && audience ? (
        <ConfirmDialog
          open={confirmOpen}
          onOpenChange={setConfirmOpen}
          title={t('crm.whatsapp.confirmTitle', { template: selected.name, count: audience.recipients })}
          description={t('crm.whatsapp.confirmText', { skipped: audience.skipped })}
          confirmLabel={t('crm.whatsapp.confirmSend')}
          onConfirm={sendNow}
        />
      ) : null}
    </div>
  );
}

export function WhatsAppPage() {
  const { t } = useTranslation();
  useDocumentTitle(t('nav.whatsapp'));

  const overview = useWhatsAppOverview();
  const [params, setParams] = useSearchParams();
  const [templateDialog, setTemplateDialog] = useState<{ open: boolean; template: WhatsAppTemplate | null }>({ open: false, template: null });
  const [campaignOpen, setCampaignOpen] = useState(false);
  const [preset, setPreset] = useState<CampaignPreset | null>(null);

  const data = overview.data;
  const inReview = data ? data.templates.some((template) => template.status === 'in-review') : false;
  const refetch = overview.refetch;

  // While a template is waiting for WhatsApp, look again every few seconds.
  useEffect(() => {
    if (!inReview) return undefined;
    const timer = window.setInterval(() => void refetch(), REVIEW_POLL_MS);
    return () => window.clearInterval(timer);
  }, [inReview, refetch]);

  // "Remind all overdue" on the Fees screen arrives here with the campaign already filled in.
  const asked = params.get('campaign');
  useEffect(() => {
    if (asked !== 'overdue' || !data) return;
    const template = data.templates.find((item) => item.status === 'approved' && item.suggestedAudience === 'overdue-fees');
    setPreset({
      name: t('crm.whatsapp.overdueName', { date: formatDay(todayIst()) }),
      templateId: template?.id ?? '',
      audience: data.audiences.some((item) => item.key === 'overdue-fees') ? 'overdue-fees' : '',
    });
    setCampaignOpen(true);
    const next = new URLSearchParams(params);
    next.delete('campaign');
    setParams(next, { replace: true });
  }, [asked, data]);

  function newCampaign(): void {
    setPreset(null);
    setCampaignOpen(true);
  }

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('nav.whatsapp')}
        description={t('crm.whatsapp.subtitle')}
        actions={
          <>
            <Button variant="secondary" onClick={() => setTemplateDialog({ open: true, template: null })}>
              <Plus aria-hidden="true" />
              {t('crm.whatsapp.newTemplate')}
            </Button>
            <Button onClick={newCampaign} disabled={!data}>
              <Plus aria-hidden="true" />
              {t('crm.whatsapp.newCampaign')}
            </Button>
          </>
        }
      />

      <QueryState query={overview} skeleton={<PageSkeleton />}>
        {(result) => <WhatsAppBody overview={result} onNewTemplate={() => setTemplateDialog({ open: true, template: null })} onEditTemplate={(template) => setTemplateDialog({ open: true, template })} />}
      </QueryState>

      <TemplateDialog open={templateDialog.open} onOpenChange={(open) => setTemplateDialog((current) => ({ ...current, open }))} template={templateDialog.template} />
      <CampaignDialog open={campaignOpen} onOpenChange={setCampaignOpen} templates={data?.templates ?? []} audiences={data?.audiences ?? []} preset={preset} />
    </div>
  );
}
