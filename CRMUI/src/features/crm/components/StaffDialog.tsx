import { useState } from 'react';
import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Input } from '@/components/ui/input';
import { Select } from '@/components/ui/select';
import { staffRoles } from '@/config/crm';
import { inviteSchema, staffEditSchema, type InviteForm, type StaffEditForm } from '@/schemas/crm.schema';
import { useAuth } from '@/hooks/useAuth';
import type { Id, StaffMember, StaffRole } from '@/types';
import { Field } from '../../admin/components/Field';
import { applyServerErrors } from '../../admin/lib/serverErrors';
import { useInviteStaff, useRemoveStaff, useSetTeacherSubjects, useTeacherSubjects, useUpdateStaff } from '../queries';
import { SubjectPicker } from './SubjectPicker';

function FormError({ message }: { message: string | null }) {
  if (!message) return null;
  return (
    <p role="alert" className="rounded-xl bg-destructive-soft p-3 text-sm font-semibold text-destructive-text">
      {message}
    </p>
  );
}

/** Only the super admin makes someone an admin. The server refuses it too. */
function useAssignableRoles(): readonly StaffRole[] {
  const { user } = useAuth();
  return user?.role === 'superadmin' ? staffRoles : staffRoles.filter((role) => role !== 'admin');
}

function InviteBody({ onClose }: { onClose: () => void }) {
  const { t } = useTranslation();
  const invite = useInviteStaff();
  const setSubjects = useSetTeacherSubjects();
  const [subjects, chooseSubjects] = useState<Id[]>([]);
  const roles = useAssignableRoles();
  const [formError, setFormError] = useState<string | null>(null);
  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<InviteForm>({ resolver: zodResolver(inviteSchema), defaultValues: { name: '', email: '', role: 'counsellor', area: '' } });
  const role = watch('role');

  function submit(values: InviteForm): void {
    setFormError(null);
    invite.mutate(values, {
      onSuccess: (created) => {
        toast.success(t('crm.staff.invited', { name: created.name }));
        if (values.role === 'teacher' && subjects.length > 0) {
          setSubjects.mutate({ id: created.id, subjectIds: subjects }, { onError: () => toast.error(t('crm.staff.subjectsFailed')) });
        }
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['name', 'email', 'role', 'area'])) setFormError(errorMessage(error));
        toast.error(t('crm.staff.failed'));
      },
    });
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <Field id="staff-name" label={t('crm.staff.name')} error={errors.name?.message}>
        {(control) => <Input {...control} autoComplete="off" {...register('name')} />}
      </Field>
      <Field id="staff-email" label={t('crm.staff.email')} error={errors.email?.message} hint={t('crm.staff.emailHint')}>
        {(control) => <Input {...control} type="email" inputMode="email" autoComplete="off" {...register('email')} />}
      </Field>
      <div className="grid gap-4 sm:grid-cols-2">
        <Field id="staff-role" label={t('crm.staff.role')} error={errors.role?.message}>
          {(control) => (
            <Select {...control} {...register('role')}>
              {roles.map((item) => (
                <option key={item} value={item}>
                  {t(`crm.staff.roles.${item}`)}
                </option>
              ))}
            </Select>
          )}
        </Field>
        <Field id="staff-area" label={t('crm.staff.area')} error={errors.area?.message} hint={t('crm.staff.areaHint')}>
          {(control) => <Input {...control} autoComplete="off" maxLength={60} {...register('area')} />}
        </Field>
      </div>
      <p role="note" className="rounded-xl bg-muted p-3 text-sm text-muted-foreground">
        {t(`crm.staff.roleNote.${role}`)}
      </p>
      {role === 'teacher' ? <SubjectPicker value={subjects} onChange={chooseSubjects} /> : null}
      <FormError message={formError} />
      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={invite.isPending}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={invite.isPending}>
          {t('crm.staff.sendInvite')}
        </Button>
      </DialogFooter>
    </form>
  );
}

function EditBody({ member, onClose }: { member: StaffMember; onClose: () => void }) {
  const { t } = useTranslation();
  const update = useUpdateStaff(member.id);
  const remove = useRemoveStaff();
  const roles = useAssignableRoles();
  const setSubjects = useSetTeacherSubjects();
  const current = useTeacherSubjects(member.id, member.role === 'teacher');
  /** Null until the person changes something: then the saved subjects are left alone. */
  const [chosen, setChosen] = useState<Id[] | null>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [removeOpen, setRemoveOpen] = useState(false);
  const {
    register,
    handleSubmit,
    watch,
    setError,
    formState: { errors },
  } = useForm<StaffEditForm>({ resolver: zodResolver(staffEditSchema), defaultValues: { role: member.role, area: member.area } });
  const role = watch('role');

  function submit(values: StaffEditForm): void {
    setFormError(null);
    update.mutate(values, {
      onSuccess: async () => {
        if (values.role === 'teacher' && chosen) {
          try {
            await setSubjects.mutateAsync({ id: member.id, subjectIds: chosen });
          } catch (error) {
            setFormError(errorMessage(error));
            return;
          }
        }
        toast.success(t('crm.staff.updated', { name: member.name }));
        onClose();
      },
      onError: (error) => {
        if (!applyServerErrors(error, setError, ['role', 'area'])) setFormError(errorMessage(error));
        toast.error(t('crm.staff.failed'));
      },
    });
  }

  async function removeAccess(): Promise<void> {
    try {
      await remove.mutateAsync(member.id);
      toast.success(t('crm.staff.removed', { name: member.name }));
      onClose();
    } catch (error) {
      toast.error(errorMessage(error));
      throw error;
    }
  }

  return (
    <>
      <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
        <p className="break-all rounded-xl bg-muted p-3 text-sm">
          <span className="block font-semibold">{member.name}</span>
          <span className="text-muted-foreground">{member.email}</span>
        </p>
        <div className="grid gap-4 sm:grid-cols-2">
          <Field id="staff-role" label={t('crm.staff.role')} error={errors.role?.message} hint={member.isYou ? t('crm.staff.ownRole') : undefined}>
            {(control) => (
              <Select {...control} disabled={member.isYou} {...register('role')}>
                {roles.map((item) => (
                  <option key={item} value={item}>
                    {t(`crm.staff.roles.${item}`)}
                  </option>
                ))}
              </Select>
            )}
          </Field>
          <Field id="staff-area" label={t('crm.staff.area')} error={errors.area?.message} hint={t('crm.staff.areaHint')}>
            {(control) => <Input {...control} autoComplete="off" maxLength={60} {...register('area')} />}
          </Field>
        </div>
        <p role="note" className="rounded-xl bg-muted p-3 text-sm text-muted-foreground">
          {t(`crm.staff.roleNote.${role}`)}
        </p>
        {role === 'teacher' ? (
          <SubjectPicker
            value={chosen ?? (current.data ?? []).map((subject) => subject.id)}
            onChange={setChosen}
            disabled={member.role === 'teacher' && !current.data}
          />
        ) : null}
        <FormError message={formError} />
        <DialogFooter className="gap-2 sm:gap-2">
          {!member.isYou ? (
            <Button variant="ghost" className="text-destructive-text sm:mr-auto" onClick={() => setRemoveOpen(true)} disabled={update.isPending}>
              {t('crm.staff.remove')}
            </Button>
          ) : null}
          <Button variant="secondary" onClick={onClose} disabled={update.isPending}>
            {t('common.cancel')}
          </Button>
          <Button type="submit" loading={update.isPending}>
            {t('crm.staff.save')}
          </Button>
        </DialogFooter>
      </form>
      <ConfirmDialog
        open={removeOpen}
        onOpenChange={setRemoveOpen}
        tone="destructive"
        title={t('crm.staff.removeTitle', { name: member.name })}
        description={t('crm.staff.removeText')}
        confirmLabel={t('crm.staff.removeConfirm')}
        onConfirm={removeAccess}
      />
    </>
  );
}

export interface StaffDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  /** The person being edited, or null to invite someone new. */
  member: StaffMember | null;
}

export function StaffDialog({ open, onOpenChange, member }: StaffDialogProps) {
  const { t } = useTranslation();
  const close = () => onOpenChange(false);
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{member ? t('crm.staff.editTitle', { name: member.name }) : t('crm.staff.inviteTitle')}</DialogTitle>
          <DialogDescription>{member ? t('crm.staff.editHint') : t('crm.staff.inviteHint')}</DialogDescription>
        </DialogHeader>
        {open ? member ? <EditBody member={member} onClose={close} /> : <InviteBody onClose={close} /> : null}
      </DialogContent>
    </Dialog>
  );
}
