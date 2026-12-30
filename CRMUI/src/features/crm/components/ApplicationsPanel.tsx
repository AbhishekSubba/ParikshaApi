import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Check, FileText, GraduationCap, X } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { ErrorState } from '@/components/common/ErrorState';
import { NoteDialog } from '@/components/common/NoteDialog';
import { Badge } from '@/components/ui/badge';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { useDecideApplication, useOpenDocument, useTeacherApplications } from '@/features/apply/queries';
import { formatDateTime } from '@/lib/format';
import type { Id, TeacherApplication } from '@/types';
import { SubjectPicker } from './SubjectPicker';

function fileSize(bytes: number): string {
  return bytes >= 1024 * 1024 ? `${(bytes / 1024 / 1024).toFixed(1)} MB` : `${Math.max(1, Math.round(bytes / 1024))} KB`;
}

/** Saves the file on this computer. It is never opened inside the app, because it comes from someone we do not know yet. */
function saveFile(blob: Blob, name: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  window.setTimeout(() => URL.revokeObjectURL(url), 10_000);
}

function ApproveBody({ application, onClose }: { application: TeacherApplication; onClose: () => void }) {
  const { t } = useTranslation();
  const { approve } = useDecideApplication();
  const [subjects, setSubjects] = useState<Id[]>([]);
  return (
    <div className="space-y-4">
      <p className="rounded-xl bg-muted p-3 text-sm">{t('crm.applications.asksFor', { subjects: application.subjects })}</p>
      <SubjectPicker value={subjects} onChange={setSubjects} disabled={approve.isPending} />
      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" disabled={approve.isPending} onClick={onClose}>
          {t('common.cancel')}
        </Button>
        <Button
          loading={approve.isPending}
          onClick={() =>
            approve.mutate(
              { id: application.id, subjectIds: subjects },
              {
                onSuccess: () => {
                  toast.success(t('crm.applications.approved', { name: application.name }));
                  onClose();
                },
                onError: (error) => toast.error(errorMessage(error)),
              },
            )
          }
        >
          {t('crm.applications.approve')}
        </Button>
      </DialogFooter>
    </div>
  );
}

/** People who applied to teach. An admin opens the degree, then approves with subjects or rejects with a reason. */
export function ApplicationsPanel() {
  const { t } = useTranslation();
  const query = useTeacherApplications();
  const { reject } = useDecideApplication();
  const open = useOpenDocument();
  const [approving, setApproving] = useState<TeacherApplication | null>(null);
  const [rejecting, setRejecting] = useState<TeacherApplication | null>(null);
  const [showDecided, setShowDecided] = useState(false);

  if (query.isError) return <ErrorState error={query.error} title={t('crm.applications.loadFailed')} onRetry={() => void query.refetch()} />;
  const all = query.data ?? [];
  if (all.length === 0) return null;
  const waiting = all.filter((item) => item.status === 'pending');
  const shown = showDecided ? all : waiting;

  return (
    <Card className="space-y-3 p-4" aria-labelledby="applications-title">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 id="applications-title" className="flex items-center gap-2 text-base font-bold">
          <GraduationCap className="size-5" aria-hidden="true" />
          {t('crm.applications.title')}
          <Badge tone={waiting.length > 0 ? 'warning' : 'neutral'}>{t('crm.applications.waiting', { count: waiting.length })}</Badge>
        </h2>
        {all.length > waiting.length ? (
          <Button variant="ghost" size="sm" aria-pressed={showDecided} onClick={() => setShowDecided((current) => !current)}>
            {t(showDecided ? 'crm.applications.hideDecided' : 'crm.applications.showDecided')}
          </Button>
        ) : null}
      </div>

      {shown.length === 0 ? <p className="text-sm text-muted-foreground">{t('crm.applications.none')}</p> : null}
      <ul className="divide-y">
        {shown.map((item) => (
          <li key={item.id} className="flex flex-wrap items-start justify-between gap-3 py-3">
            <div className="min-w-0 flex-1 basis-72 space-y-0.5 text-sm">
              <p className="font-semibold">
                {item.name} <span className="break-all font-normal text-muted-foreground">{item.email}</span>
              </p>
              <p>{t('crm.applications.qualification', { text: item.qualification })}</p>
              <p>{t('crm.applications.subjects', { text: item.subjects })}</p>
              {item.experience ? <p className="whitespace-pre-line text-muted-foreground">{item.experience}</p> : null}
              <p className="text-xs text-muted-foreground">
                {t('crm.applications.applied', { when: formatDateTime(item.appliedAt) })}
                {item.phone ? ` · ${item.phone}` : ''}
              </p>
              {item.status !== 'pending' ? (
                <p className="flex flex-wrap items-center gap-2 pt-1">
                  <Badge tone={item.status === 'approved' ? 'success' : 'neutral'}>{t(`crm.applications.status.${item.status}`)}</Badge>
                  <span className="text-xs text-muted-foreground">
                    {item.decidedBy}
                    {item.note ? ` · ${item.note}` : ''}
                  </span>
                </p>
              ) : null}
            </div>
            <div className="flex flex-wrap gap-2">
              <Button
                variant="secondary"
                size="sm"
                className="min-h-11"
                loading={open.isPending && open.variables === item.id}
                onClick={() => open.mutate(item.id, { onSuccess: (blob) => saveFile(blob, item.fileName), onError: (error) => toast.error(errorMessage(error)) })}
              >
                <FileText aria-hidden="true" />
                {t('crm.applications.document', { size: fileSize(item.fileSize) })}
                <span className="sr-only"> {item.name}</span>
              </Button>
              {item.status === 'pending' ? (
                <>
                  <Button size="sm" className="min-h-11" onClick={() => setApproving(item)}>
                    <Check aria-hidden="true" />
                    {t('crm.applications.approve')}
                    <span className="sr-only"> {item.name}</span>
                  </Button>
                  <Button variant="ghost" size="sm" className="min-h-11 text-destructive-text" onClick={() => setRejecting(item)}>
                    <X aria-hidden="true" />
                    {t('crm.applications.reject')}
                    <span className="sr-only"> {item.name}</span>
                  </Button>
                </>
              ) : null}
            </div>
          </li>
        ))}
      </ul>

      <Dialog open={approving !== null} onOpenChange={(next) => (next ? undefined : setApproving(null))}>
        <DialogContent>
          <DialogHeader>
            <DialogTitle>{t('crm.applications.approveTitle', { name: approving?.name ?? '' })}</DialogTitle>
            <DialogDescription>{t('crm.applications.approveText')}</DialogDescription>
          </DialogHeader>
          {approving ? <ApproveBody key={approving.id} application={approving} onClose={() => setApproving(null)} /> : null}
        </DialogContent>
      </Dialog>
      <NoteDialog
        open={rejecting !== null}
        onOpenChange={(next) => (next ? undefined : setRejecting(null))}
        title={t('crm.applications.rejectTitle', { name: rejecting?.name ?? '' })}
        description={t('crm.applications.rejectText')}
        label={t('crm.applications.reason')}
        emptyMessage={t('crm.applications.reasonEmpty')}
        confirmLabel={t('crm.applications.reject')}
        tone="destructive"
        onConfirm={async (note) => {
          if (!rejecting) return;
          await reject.mutateAsync({ id: rejecting.id, note });
          toast.success(t('crm.applications.rejected', { name: rejecting.name }));
        }}
      />
    </Card>
  );
}
