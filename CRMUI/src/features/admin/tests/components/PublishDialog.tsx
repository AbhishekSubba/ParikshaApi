import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { errorMessage, isApiError } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { fromLocalInput } from '@/lib/ist';
import type { PublishTestRequest } from '@/types';
import { Field } from '../../components/Field';

export interface PublishDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  durationMinutes: number;
  /** Throws when the server refuses. The dialog then stays open and says why. */
  onPublish: (request: PublishTestRequest) => Promise<void>;
}

function Body({ onOpenChange, durationMinutes, onPublish }: Omit<PublishDialogProps, 'open'>) {
  const { t } = useTranslation();
  const [when, setWhen] = useState<'now' | 'later'>('now');
  const [opens, setOpens] = useState('');
  const [closes, setCloses] = useState('');
  const [errors, setErrors] = useState<{ opens?: string; closes?: string; form?: string }>({});
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent): Promise<void> {
    event.preventDefault();
    const opensAt = when === 'later' ? fromLocalInput(opens) : null;
    const closesAt = fromLocalInput(closes);
    if (when === 'later' && (!opensAt || Date.parse(opensAt) <= Date.now())) return setErrors({ opens: t('admin.tests.publish.opensProblem') });
    const start = opensAt ? Date.parse(opensAt) : Date.now();
    if (closesAt && Date.parse(closesAt) < start + durationMinutes * 60_000) return setErrors({ closes: t('admin.tests.publish.closesProblem') });

    setErrors({});
    setBusy(true);
    try {
      await onPublish({ ...(opensAt ? { opensAt } : {}), ...(closesAt ? { closesAt } : {}) });
      onOpenChange(false);
    } catch (error) {
      const closesMessage = isApiError(error) ? error.details?.closesAt?.[0] : undefined;
      setErrors(closesMessage ? { closes: closesMessage } : { form: errorMessage(error) });
    } finally {
      setBusy(false);
    }
  }

  return (
    <form noValidate onSubmit={(event) => void submit(event)} className="space-y-4">
      <fieldset className="space-y-1">
        <legend className="text-sm font-semibold">{t('admin.tests.publish.when')}</legend>
        {(['now', 'later'] as const).map((choice) => (
          <label key={choice} className="flex min-h-11 cursor-pointer items-center gap-2 text-sm">
            <input type="radio" name="publish-when" className="size-4 accent-primary" checked={when === choice} onChange={() => setWhen(choice)} />
            {t(`admin.tests.publish.${choice}`)}
          </label>
        ))}
      </fieldset>
      {when === 'later' ? (
        <Field id="publish-opens" label={t('admin.tests.publish.opens')} hint={t('admin.tests.opensHelp')} error={errors.opens}>
          {(control) => <Input {...control} type="datetime-local" value={opens} onChange={(event) => setOpens(event.target.value)} />}
        </Field>
      ) : null}
      <Field id="publish-closes" label={t('admin.tests.publish.closes')} hint={t('admin.tests.publish.closesHint')} error={errors.closes}>
        {(control) => <Input {...control} type="datetime-local" value={closes} onChange={(event) => setCloses(event.target.value)} />}
      </Field>
      {errors.form ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {errors.form}
        </p>
      ) : null}
      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" disabled={busy} onClick={() => onOpenChange(false)}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={busy}>
          {t(when === 'now' ? 'admin.tests.makeLive' : 'admin.tests.publish.schedule')}
        </Button>
      </DialogFooter>
    </form>
  );
}

/** When an approved test opens, and when it closes if it ever does. */
export function PublishDialog({ open, onOpenChange, ...body }: PublishDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('admin.tests.publish.title')}</DialogTitle>
          <DialogDescription>{t('admin.tests.publish.text')}</DialogDescription>
        </DialogHeader>
        {open ? <Body onOpenChange={onOpenChange} {...body} /> : null}
      </DialogContent>
    </Dialog>
  );
}
