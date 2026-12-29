import { useRef, useState, type ReactNode } from 'react';
import { Link, useParams, useSearchParams } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Check, MessageCircle, Pencil, Phone } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { QueryState } from '@/components/common/QueryState';
import { Avatar } from '@/components/ui/avatar';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { QUOTE_TEMPLATE_ID, isOpenStage, leadStages, pathStages } from '@/config/crm';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { cn } from '@/lib/cn';
import { formatINR } from '@/lib/format';
import { can } from '@/lib/permissions';
import type { LeadDetail, LeadStage } from '@/types';
import { LeadComposer, type ComposerTab } from './components/LeadComposer';
import { LeadTimeline } from './components/LeadTimeline';
import { LostReasonDialog } from './components/LostReasonDialog';
import { QuoteDialog } from './components/QuoteDialog';
import { interestText, scheduleText, whenText } from './components/text';
import { followUpWhen, whenTone } from './lib/followUpWhen';
import { useCompleteFollowUp, useLead, useMoveLead, useRevealPhone, useSendLeadWhatsApp } from './queries';

function Row({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="flex items-start justify-between gap-4 border-b py-2 last:border-b-0">
      <dt className="text-sm text-muted-foreground">{label}</dt>
      <dd className="min-w-0 break-words text-right text-sm font-medium">{children}</dd>
    </div>
  );
}

function formatPhone(digits: string): string {
  return `+91 ${digits.slice(0, 5)} ${digits.slice(5)}`;
}

function DetailSkeleton() {
  return (
    <div className="space-y-4">
      <Skeleton className="h-24 w-full rounded-2xl" />
      <Skeleton className="h-12 w-full rounded-2xl" />
      <div className="grid gap-4 lg:grid-cols-[minmax(0,22rem)_minmax(0,1fr)]">
        <Skeleton className="h-96 w-full rounded-2xl" />
        <Skeleton className="h-96 w-full rounded-2xl" />
      </div>
    </div>
  );
}

function StagePath({ stage }: { stage: LeadStage }) {
  const { t } = useTranslation();
  const index = pathStages.indexOf(stage);
  return (
    <ol aria-label={t('crm.detail.pipeline')} className="flex flex-1 basis-96 flex-wrap gap-2">
      {pathStages.map((step, position) => {
        const current = step === stage;
        const passed = index >= 0 && position < index;
        return (
          <li
            key={step}
            aria-current={current ? 'step' : undefined}
            className={cn(
              'flex min-h-11 flex-1 basis-32 items-center gap-1.5 rounded-xl border px-3 text-sm',
              current ? 'border-2 border-primary bg-primary-soft font-bold text-primary-text' : passed ? 'bg-card font-medium text-foreground' : 'bg-card text-muted-foreground',
            )}
          >
            {passed ? <Check className="size-4 text-success-text" aria-hidden="true" /> : null}
            {t(`crm.stage.${step}`)}
            {passed ? <span className="sr-only">{t('crm.detail.stepDone')}</span> : null}
          </li>
        );
      })}
    </ol>
  );
}

function LeadDetailBody({ lead, initialTab }: { lead: LeadDetail; initialTab: ComposerTab }) {
  const { t } = useTranslation();
  const { user } = useAuth();
  const canEdit = user ? can(user.role, 'edit-leads') : false;
  const canWhatsApp = user ? can(user.role, 'send-whatsapp') : false;
  const open = isOpenStage(lead.stage);

  const reveal = useRevealPhone();
  const move = useMoveLead();
  const complete = useCompleteFollowUp();
  const sendQuote = useSendLeadWhatsApp(lead.id);

  const [phone, setPhone] = useState<string | null>(null);
  const [tab, setTab] = useState<ComposerTab>(initialTab === 'whatsapp' && !canWhatsApp ? 'note' : initialTab);
  const [quoteOpen, setQuoteOpen] = useState(false);
  const [lostOpen, setLostOpen] = useState(false);
  const composer = useRef<HTMLDivElement>(null);

  function showNumber(): void {
    reveal.mutate(lead.id, { onSuccess: setPhone, onError: (error) => toast.error(errorMessage(error)) });
  }

  function call(): void {
    const dial = (digits: string): void => {
      setTab('call');
      window.location.assign(`tel:+91${digits}`);
    };
    if (phone) dial(phone);
    else
      reveal.mutate(lead.id, {
        onSuccess: (digits) => {
          setPhone(digits);
          dial(digits);
        },
        onError: (error) => toast.error(errorMessage(error)),
      });
  }

  function openTab(next: ComposerTab): void {
    setTab(next);
    composer.current?.scrollIntoView({ behavior: 'smooth', block: 'start' });
    composer.current?.focus({ preventScroll: true });
  }

  function changeStage(to: string): void {
    const stage = leadStages.find((item) => item === to);
    if (!stage || stage === lead.stage) return;
    if (stage === 'lost') {
      setLostOpen(true);
      return;
    }
    move.mutate(
      { id: lead.id, request: { stage } },
      {
        onSuccess: () => toast.success(t('crm.board.moved', { name: lead.name, stage: t(`crm.stage.${stage}`) })),
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  function markDone(): void {
    const next = lead.nextFollowUp;
    if (!next) return;
    complete.mutate(
      { id: next.id, leadId: lead.id },
      {
        onSuccess: () => toast.success(t('crm.detail.followUpDone')),
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  function sendQuoteMessage(): void {
    sendQuote.mutate(
      { templateId: QUOTE_TEMPLATE_ID },
      {
        onSuccess: () => toast.success(t('crm.quote.sent', { name: lead.name })),
        onError: (error) => toast.error(errorMessage(error)),
      },
    );
  }

  const next = lead.nextFollowUp;
  const nextWhen = next ? followUpWhen(next.dueAt) : null;
  const nextTone = nextWhen ? whenTone(nextWhen) : 'neutral';
  const discount = lead.quote.courseFee - lead.quote.payable;

  return (
    <div className="space-y-4">
      <Card className="flex flex-wrap items-center gap-4 p-4">
        <Avatar name={lead.name} className="size-14 text-xl" />
        <div className="min-w-0 flex-1 basis-64">
          <h1 className="break-words text-2xl font-bold leading-8">{lead.name}</h1>
          <p className="mt-0.5 flex flex-wrap items-center gap-x-1.5 text-sm text-muted-foreground">
            <span>{interestText(t, lead.interest)}</span>
            {lead.city ? <span>· {lead.city}</span> : null}
            <span className="tabular">· {phone ? formatPhone(phone) : lead.phoneMasked}</span>
            {phone ? (
              <button type="button" onClick={() => setPhone(null)} className="min-h-6 font-semibold text-primary-text underline-offset-2 hover:underline">
                {t('crm.detail.hideNumber')}
              </button>
            ) : (
              <button type="button" onClick={showNumber} disabled={reveal.isPending} className="min-h-6 font-semibold text-primary-text underline-offset-2 hover:underline disabled:opacity-50">
                {t('crm.detail.showNumber')}
              </button>
            )}
          </p>
        </div>
        <div className="flex flex-wrap gap-2">
          <Button onClick={call} loading={reveal.isPending && phone === null}>
            <Phone aria-hidden="true" />
            {t('crm.detail.call')}
          </Button>
          {canWhatsApp ? (
            <Button variant="secondary" onClick={() => openTab('whatsapp')}>
              <MessageCircle aria-hidden="true" />
              {t('crm.detail.whatsapp')}
            </Button>
          ) : null}
          {canEdit && open ? (
            <Button variant="secondary" onClick={() => openTab('follow-up')}>
              {t('crm.detail.schedule')}
            </Button>
          ) : null}
        </div>
      </Card>

      <div className="flex flex-wrap items-center gap-3">
        <StagePath stage={lead.stage} />
        {canEdit ? (
          <div className="w-full sm:w-52">
            <Select aria-label={t('crm.detail.changeStage')} value={lead.stage} disabled={lead.stage === 'admitted' || move.isPending} onChange={(event) => changeStage(event.target.value)}>
              {leadStages.map((stage) => (
                <option key={stage} value={stage}>
                  {t(`crm.stage.${stage}`)}
                </option>
              ))}
            </Select>
          </div>
        ) : null}
      </div>

      {lead.stage === 'lost' ? (
        <p role="status" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {lead.lostReason ? t('crm.detail.lostBecause', { reason: t(`crm.lostReason.${lead.lostReason}`) }) : t('crm.detail.lost')}
          {lead.lostNote ? <span className="mt-0.5 block font-normal">{lead.lostNote}</span> : null}
        </p>
      ) : null}
      {lead.stage === 'admitted' ? (
        <p role="status" className="rounded-xl bg-success-soft p-3 text-sm font-semibold text-success-text">
          {t('crm.detail.admitted')}
        </p>
      ) : null}

      <div className="grid items-start gap-4 lg:grid-cols-[minmax(0,22rem)_minmax(0,1fr)]">
        <div className="space-y-4">
          <Card className="p-4">
            <h2 className="mb-1 text-base font-bold">{t('crm.detail.details')}</h2>
            <dl>
              <Row label={t('crm.detail.source')}>
                {t(`crm.source.${lead.source}`)}
                {lead.referredBy ? ` · ${lead.referredBy}` : ''}
              </Row>
              <Row label={t('crm.detail.counsellor')}>{lead.counsellorName}</Row>
              <Row label={t('crm.detail.interestedIn')}>{interestText(t, lead.interest)}</Row>
              {lead.parentName ? <Row label={t('crm.detail.parent')}>{lead.parentName}</Row> : null}
              {lead.email ? <Row label={t('crm.detail.email')}><span className="break-all">{lead.email}</span></Row> : null}
              {lead.preferredBatch ? <Row label={t('crm.detail.preferredBatch')}>{lead.preferredBatch}</Row> : null}
              <Row label={t('crm.detail.whatsappConsent')}>
                <Badge tone={lead.whatsappOptIn ? 'success' : 'neutral'}>{lead.whatsappOptIn ? t('crm.detail.consentYes') : t('crm.detail.consentNo')}</Badge>
              </Row>
            </dl>
          </Card>

          <Card className="p-4">
            <div className="mb-1 flex items-center justify-between gap-2">
              <h2 className="text-base font-bold">{t('crm.quote.title')}</h2>
              {canEdit && open ? (
                <Button variant="ghost" size="sm" onClick={() => setQuoteOpen(true)}>
                  <Pencil aria-hidden="true" />
                  {t('crm.quote.edit')}
                </Button>
              ) : null}
            </div>
            <dl>
              <Row label={t('crm.quote.courseFee')}>
                <span className="tabular">{formatINR(lead.quote.courseFee)}</span>
              </Row>
              <Row label={t('crm.quote.scholarshipRow', { percent: lead.quote.scholarshipPercent })}>
                <span className="tabular">{discount > 0 ? `−${formatINR(discount)}` : formatINR(0)}</span>
              </Row>
              <Row label={t('crm.quote.payable')}>
                <span className="tabular text-base font-bold">{formatINR(lead.quote.payable)}</span>
              </Row>
            </dl>
            <p className="mt-2 text-sm leading-5 text-muted-foreground">{scheduleText(t, lead.quote.schedule)}</p>
            {canWhatsApp && open ? (
              <Button variant="secondary" className="mt-3 w-full" onClick={sendQuoteMessage} loading={sendQuote.isPending} disabled={!lead.whatsappOptIn}>
                <MessageCircle aria-hidden="true" />
                {t('crm.quote.send')}
              </Button>
            ) : null}
            {canWhatsApp && open && !lead.whatsappOptIn ? <p className="mt-1.5 text-xs text-muted-foreground">{t('crm.quote.noConsent')}</p> : null}
          </Card>
        </div>

        <div className="min-w-0 space-y-4">
          {next && nextWhen ? (
            <div
              role="status"
              className={cn(
                'flex flex-wrap items-center gap-3 rounded-2xl border p-3 px-4',
                nextTone === 'destructive' && 'border-destructive bg-destructive-soft text-destructive-text',
                nextTone === 'warning' && 'border-warning bg-warning-soft text-warning-text',
                nextTone === 'neutral' && 'border-primary bg-primary-soft text-primary-text',
              )}
            >
              <div className="min-w-0 flex-1 basis-56">
                <p className="font-bold">{t('crm.detail.nextFollowUp', { kind: t(`crm.kind.${next.kind}`), when: whenText(t, nextWhen) })}</p>
                {next.note ? <p className="text-sm">{next.note}</p> : null}
              </div>
              {canEdit ? (
                <Button variant="secondary" onClick={markDone} loading={complete.isPending}>
                  {t('crm.detail.markDone')}
                </Button>
              ) : null}
            </div>
          ) : open ? (
            <p role="status" className="rounded-2xl border border-dashed p-3 px-4 text-sm text-muted-foreground">
              {t('crm.detail.noFollowUp')}
            </p>
          ) : null}

          {canEdit ? <LeadComposer ref={composer} lead={lead} tab={tab} onTabChange={setTab} canWhatsApp={canWhatsApp} /> : null}

          <Card className="p-4">
            <h2 className="mb-3 text-base font-bold">{t('crm.timeline.title')}</h2>
            <LeadTimeline leadId={lead.id} />
          </Card>
        </div>
      </div>

      <QuoteDialog open={quoteOpen} onOpenChange={setQuoteOpen} leadId={lead.id} quote={lead.quote} />
      <LostReasonDialog lead={lostOpen ? { id: lead.id, name: lead.name } : null} onClose={() => setLostOpen(false)} />
    </div>
  );
}

export function LeadDetailPage() {
  const { t } = useTranslation();
  const { leadId } = useParams();
  const [params] = useSearchParams();
  const lead = useLead(leadId);
  // The Follow-ups screen links straight to the Call log or WhatsApp tab.
  const asked = params.get('tab');
  const initialTab: ComposerTab = asked === 'call' || asked === 'whatsapp' || asked === 'follow-up' ? asked : 'note';
  useDocumentTitle(lead.data?.name ?? t('nav.leads'));

  return (
    <div className="space-y-4">
      <nav aria-label={t('crm.detail.breadcrumb')} className="text-sm text-muted-foreground">
        <Link to={paths.crm.leads} className="font-semibold text-primary-text hover:underline">
          {t('nav.leads')}
        </Link>
        {lead.data ? <span> › {lead.data.name}</span> : null}
      </nav>
      <QueryState query={lead} skeleton={<DetailSkeleton />}>
        {(data) => <LeadDetailBody lead={data} initialTab={initialTab} />}
      </QueryState>
    </div>
  );
}
