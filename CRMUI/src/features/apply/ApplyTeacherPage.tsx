import { useEffect, useRef, useState, type FormEvent } from 'react';
import { Link, Navigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { Clock, FileCheck2, GraduationCap, XCircle } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage, isApiError } from '@/api/errors';
import { homePathFor } from '@/app/guards';
import { paths } from '@/app/paths';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Skeleton } from '@/components/ui/skeleton';
import { Textarea } from '@/components/ui/textarea';
import { Field } from '@/features/admin/components/Field';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { DEGREE_ACCEPT, DEGREE_MAX_MB, degreeProblem } from '@/lib/degreeFile';
import { formatDateTime } from '@/lib/format';
import type { MyTeacherApplication } from '@/types';
import { useApplyAsTeacher, useMyApplication } from './queries';

type FieldName = 'qualification' | 'subjects' | 'experience' | 'phone' | 'document';

function ApplyForm({ previous }: { previous: MyTeacherApplication }) {
  const { t } = useTranslation();
  const { renew } = useAuth();
  const apply = useApplyAsTeacher();
  const [values, setValues] = useState({ qualification: previous.qualification, subjects: previous.subjects, experience: '', phone: '' });
  const [file, setFile] = useState<File | null>(null);
  const [errors, setErrors] = useState<Partial<Record<FieldName, string>>>({});

  function check(): Partial<Record<FieldName, string>> {
    const found: Partial<Record<FieldName, string>> = {};
    if (values.qualification.trim().length < 2) found.qualification = t('apply.problem.qualification');
    if (values.subjects.trim().length < 2) found.subjects = t('apply.problem.subjects');
    if (values.phone.trim() && !/^[6-9]\d{9}$/.test(values.phone.replace(/\D/g, '').slice(-10))) found.phone = t('apply.problem.phone');
    const problem = degreeProblem(file);
    if (problem) found.document = t(problem, { size: DEGREE_MAX_MB });
    return found;
  }

  function submit(event: FormEvent): void {
    event.preventDefault();
    const found = check();
    setErrors(found);
    if (Object.keys(found).length > 0 || !file) return;
    apply.mutate(
      { ...values, document: file },
      {
        onSuccess: () => {
          toast.success(t('apply.sent'));
          void renew();
        },
        onError: (error) => {
          if (isApiError(error) && error.details) {
            setErrors(Object.fromEntries(Object.entries(error.details).map(([key, messages]) => [key, messages[0] ?? ''])));
          }
          toast.error(errorMessage(error));
        },
      },
    );
  }

  const text = (name: 'qualification' | 'subjects' | 'phone') => ({
    value: values[name],
    onChange: (event: { target: { value: string } }) => setValues((current) => ({ ...current, [name]: event.target.value })),
  });

  return (
    <Card className="p-4 sm:p-5">
      <form noValidate onSubmit={submit} className="space-y-4">
        <Field id="apply-qualification" label={t('apply.qualification')} error={errors.qualification} hint={t('apply.qualificationHint')}>
          {(control) => <Input {...control} maxLength={120} {...text('qualification')} />}
        </Field>
        <Field id="apply-document" label={t('apply.document')} error={errors.document} hint={t('apply.documentHint', { size: DEGREE_MAX_MB })}>
          {(control) => (
            <input
              {...control}
              type="file"
              accept={DEGREE_ACCEPT}
              onChange={(event) => {
                const next = event.target.files?.[0] ?? null;
                setFile(next);
                const problem = next ? degreeProblem(next) : null;
                setErrors((current) => ({ ...current, document: problem ? t(problem, { size: DEGREE_MAX_MB }) : undefined }));
              }}
              className="block min-h-11 w-full rounded-xl border border-input bg-card p-2 text-sm file:mr-3 file:min-h-9 file:rounded-lg file:border-0 file:bg-primary-soft file:px-3 file:font-semibold file:text-primary-text"
            />
          )}
        </Field>
        <Field id="apply-subjects" label={t('apply.subjects')} error={errors.subjects} hint={t('apply.subjectsHint')}>
          {(control) => <Input {...control} maxLength={200} {...text('subjects')} />}
        </Field>
        <Field id="apply-experience" label={t('apply.experience')} error={errors.experience}>
          {(control) => <Textarea {...control} rows={3} maxLength={1000} value={values.experience} onChange={(event) => setValues((current) => ({ ...current, experience: event.target.value }))} />}
        </Field>
        <Field id="apply-phone" label={t('apply.phone')} error={errors.phone}>
          {(control) => <Input {...control} type="tel" inputMode="tel" autoComplete="tel" maxLength={16} {...text('phone')} />}
        </Field>
        <p role="note" className="rounded-xl bg-muted p-3 text-sm text-muted-foreground">
          {t('apply.note')}
        </p>
        <Button type="submit" size="lg" loading={apply.isPending}>
          {t('apply.submit')}
        </Button>
      </form>
    </Card>
  );
}

function Waiting({ mine, onCheck, checking }: { mine: MyTeacherApplication; onCheck: () => void; checking: boolean }) {
  const { t } = useTranslation();
  return (
    <Card role="status" className="space-y-3 p-5">
      <p className="flex items-center gap-2 text-lg font-bold">
        <Clock className="size-5 text-warning-text" aria-hidden="true" />
        {t('apply.waitingTitle')}
      </p>
      <p className="text-sm text-muted-foreground">{t('apply.waitingText')}</p>
      <p className="flex items-center gap-2 text-sm">
        <FileCheck2 className="size-4 text-success-text" aria-hidden="true" />
        {t('apply.waitingMeta', { qualification: mine.qualification, when: mine.appliedAt ? formatDateTime(mine.appliedAt) : '' })}
      </p>
      <Button variant="secondary" loading={checking} onClick={onCheck}>
        {t('apply.checkAgain')}
      </Button>
    </Card>
  );
}

/** Applying to teach. The account waits as an applicant, with no tests, until an admin answers. Route: /teach */
export function ApplyTeacherPage() {
  const { t } = useTranslation();
  const { user, renew } = useAuth();
  useDocumentTitle(t('apply.title'));
  const canApply = user?.role === 'student' || user?.role === 'applicant';
  const mine = useMyApplication(canApply);

  // The answer is there but this browser still holds the old role: fetch the new one, once for each answer.
  const status = mine.data?.status;
  const renewedFor = useRef<string | null>(null);
  useEffect(() => {
    const decided = user?.role === 'applicant' && (status === 'approved' || status === 'rejected');
    const justSent = user?.role === 'student' && (status === 'pending' || status === 'approved');
    if ((decided || justSent) && renewedFor.current !== `${user?.role}:${status}`) {
      renewedFor.current = `${user?.role}:${status}`;
      void renew();
    }
  }, [status, user?.role, renew]);

  if (user && !canApply) return <Navigate to={homePathFor(user.role)} replace />;

  return (
    <div className="mx-auto max-w-2xl space-y-5 px-4 py-7">
      <PageHeader title={t('apply.title')} description={t('apply.subtitle')} />
      {!user ? (
        <Card className="space-y-3 p-5">
          <p className="flex items-center gap-2 font-bold">
            <GraduationCap className="size-5 text-primary-text" aria-hidden="true" />
            {t('apply.signInFirst')}
          </p>
          <p className="text-sm text-muted-foreground">{t('apply.signInText')}</p>
          <Button asChild size="lg">
            <Link to={paths.login} state={{ from: paths.teach }}>
              {t('auth.continueWithGoogle')}
            </Link>
          </Button>
        </Card>
      ) : (
        <QueryState query={mine} skeleton={<Skeleton className="h-72 rounded-2xl" />}>
          {(application) =>
            application.status === 'pending' || user.role === 'applicant' ? (
              <Waiting mine={application} checking={mine.isFetching} onCheck={() => void mine.refetch()} />
            ) : (
              <div className="space-y-4">
                {application.status === 'rejected' ? (
                  <Card role="alert" className="space-y-1 p-4">
                    <p className="flex items-center gap-2 font-bold text-destructive-text">
                      <XCircle className="size-5" aria-hidden="true" />
                      {t('apply.rejectedTitle')}
                    </p>
                    {application.note ? <p className="text-sm">{application.note}</p> : null}
                    <p className="text-sm text-muted-foreground">{t('apply.rejectedText')}</p>
                  </Card>
                ) : null}
                <ApplyForm previous={application} />
              </div>
            )
          }
        </QueryState>
      )}
    </div>
  );
}
