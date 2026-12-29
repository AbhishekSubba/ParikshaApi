import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { templateVariables } from '@/lib/templates';
import { templateSchema, type TemplateForm } from '@/schemas/crm.schema';
import type { SaveTemplateRequest, WhatsAppTemplate } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useCreateTemplate, useUpdateTemplate } from '../queries';
import { TemplateText } from './TemplateParts';

interface BodyProps {
  /** The template being edited, or null for a new one. */
  template: WhatsAppTemplate | null;
  onClose: () => void;
}

function TemplateFormBody({ template, onClose }: BodyProps) {
  const { t } = useTranslation();
  const create = useCreateTemplate();
  const update = useUpdateTemplate(template?.id ?? '');
  const [formError, setFormError] = useState<string | null>(null);
  const pending = create.isPending || update.isPending;

  const {
    register,
    handleSubmit,
    watch,
    getValues,
    setValue,
    setError,
    formState: { errors },
  } = useForm<TemplateForm>({
    resolver: zodResolver(templateSchema),
    defaultValues: { name: template?.name ?? '', body: template?.body ?? '' },
  });

  const body = watch('body');

  function submit(values: TemplateForm): void {
    setFormError(null);
    const request: SaveTemplateRequest = { name: values.name, body: values.body };
    const handlers = {
      onSuccess: () => {
        toast.success(t('crm.template.sent'));
        onClose();
      },
      onError: (error: unknown) => {
        if (!applyServerErrors(error, setError, ['name', 'body'])) setFormError(errorMessage(error));
        toast.error(t('crm.template.failed'));
      },
    };
    if (template) update.mutate(request, handlers);
    else create.mutate(request, handlers);
  }

  function insert(variable: string): void {
    const current = getValues('body');
    const spacer = current.length === 0 || current.endsWith(' ') ? '' : ' ';
    setValue('body', `${current}${spacer}[${variable}]`, { shouldDirty: true, shouldValidate: true });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="template-name" label={t('crm.template.name')} error={errors.name?.message}>
        {(control) => <Input {...control} autoComplete="off" maxLength={60} {...register('name')} />}
      </Field>
      <Field id="template-body" label={t('crm.template.body')} error={errors.body?.message} hint={t('crm.template.bodyHint', { count: body.length })}>
        {(control) => <Textarea {...control} rows={5} maxLength={600} {...register('body')} />}
      </Field>

      <div className="space-y-1.5">
        <p className="text-sm font-semibold">{t('crm.template.variables')}</p>
        <ul className="flex flex-wrap gap-2">
          {templateVariables.map((variable) => (
            <li key={variable}>
              <Button variant="secondary" size="sm" onClick={() => insert(variable)}>
                [{variable}]
              </Button>
            </li>
          ))}
        </ul>
      </div>

      {body.trim().length > 0 ? (
        <div className="rounded-xl bg-muted p-3 text-sm">
          <p className="mb-1 text-xs font-semibold text-muted-foreground">{t('crm.template.preview')}</p>
          <p className="whitespace-pre-line break-words">
            <TemplateText body={body} />
          </p>
        </div>
      ) : null}

      <p className="text-xs text-muted-foreground">{t('crm.template.reviewNote')}</p>

      {formError ? (
        <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
          {formError}
        </p>
      ) : null}

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={pending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={pending}>
          {template ? t('crm.template.submitEdit') : t('crm.template.submitNew')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export interface TemplateDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  template: WhatsAppTemplate | null;
}

export function TemplateDialog({ open, onOpenChange, template }: TemplateDialogProps) {
  const { t } = useTranslation();
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="max-w-xl">
        <DialogHeader>
          <DialogTitle>{template ? t('crm.template.editTitle') : t('crm.template.newTitle')}</DialogTitle>
          <DialogDescription>{t('crm.template.hint')}</DialogDescription>
        </DialogHeader>
        {open ? <TemplateFormBody template={template} onClose={() => onOpenChange(false)} /> : null}
      </DialogContent>
    </Dialog>
  );
}
