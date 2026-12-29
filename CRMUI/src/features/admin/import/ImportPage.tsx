import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { CheckCircle2, Download, FileSpreadsheet, FlaskConical, Replace } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { FileImport } from '@/components/common/FileImport';
import { PageHeader } from '@/components/common/PageHeader';
import { StatCard } from '@/components/common/StatCard';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { env } from '@/config/env';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { downloadTextFile } from '@/lib/download';
import { formatNumber } from '@/lib/format';
import type { ImportKind, ImportPreview, ImportResult } from '@/types';
import { useCancelImport, useConfirmImport, useErrorReport, useImportTemplate, useSampleSheet, useUploadImport } from '../queries';
import { ErrorRows } from './components/ErrorRows';
import { ImportSteps, type ImportStep } from './components/ImportSteps';
import { formatBytes } from './lib/formatBytes';

const MAX_BYTES = 10 * 1024 * 1024;
const ACCEPT = ['.xlsx', '.csv'] as const;

export interface ImportPageProps {
  kind: ImportKind;
}

/** Upload a sheet, see what is wrong with it, then save the good rows. One page for questions and for students. */
export function ImportPage({ kind }: ImportPageProps) {
  const { t } = useTranslation();
  const navigate = useNavigate();
  useDocumentTitle(t(`admin.import.${kind}.title`));

  const upload = useUploadImport();
  const confirm = useConfirmImport();
  const cancel = useCancelImport();
  const template = useImportTemplate();
  const errorReport = useErrorReport();
  const sample = useSampleSheet();

  const [preview, setPreview] = useState<ImportPreview | null>(null);
  const [result, setResult] = useState<ImportResult | null>(null);
  const [uploadProblem, setUploadProblem] = useState<string | null>(null);

  const step: ImportStep = result ? 'done' : preview ? 'review' : 'upload';
  const home = kind === 'questions' ? paths.admin.questions : paths.admin.students;
  const sectionName = kind === 'questions' ? t('nav.questionBank') : t('nav.students');

  function sendFile(file: File): void {
    setUploadProblem(null);
    upload.mutate(
      { kind, file },
      {
        onSuccess: (checked) => {
          setPreview(checked);
        },
        onError: (error) => {
          setUploadProblem(errorMessage(error));
          toast.error(t('admin.import.uploadFailed'));
        },
      },
    );
  }

  function loadSample(): void {
    sample.mutate(undefined, {
      onSuccess: (text) => sendFile(new File([text], 'jee-physics-batch-12.csv', { type: 'text/csv' })),
      onError: (error) => toast.error(errorMessage(error)),
    });
  }

  function downloadTemplate(): void {
    template.mutate(kind, {
      onSuccess: (text) => downloadTextFile(`${kind}-template.csv`, text),
      onError: (error) => toast.error(errorMessage(error)),
    });
  }

  function downloadErrors(current: ImportPreview): void {
    errorReport.mutate(current.importId, {
      onSuccess: (text) => downloadTextFile(`${current.fileName.replace(/\.[^.]+$/, '')}-errors.csv`, text),
      onError: (error) => toast.error(errorMessage(error)),
    });
  }

  /** The checked sheet is thrown away on the server. If that fails there is nothing the person can do, so it is not reported. */
  function discard(current: ImportPreview): void {
    cancel.mutate(current.importId);
  }

  function replaceFile(current: ImportPreview): void {
    discard(current);
    setPreview(null);
    setUploadProblem(null);
  }

  function cancelImport(current: ImportPreview): void {
    discard(current);
    navigate(home);
  }

  function runImport(current: ImportPreview): void {
    confirm.mutate(current.importId, {
      onSuccess: (done) => {
        setResult(done);
        toast.success(t(`admin.import.${kind}.imported`, { count: done.imported }));
      },
      onError: (error) => {
        toast.error(errorMessage(error));
      },
    });
  }

  function startAgain(): void {
    setPreview(null);
    setResult(null);
    setUploadProblem(null);
  }

  return (
    <div className="mx-auto max-w-5xl space-y-4">
      <nav aria-label={t('admin.editor.breadcrumb')} className="text-sm text-muted-foreground">
        <Link to={home} className="font-semibold text-primary-text hover:underline">
          {sectionName}
        </Link>
        <span aria-hidden="true"> › </span>
        <span aria-current="page">{t('admin.import.crumb')}</span>
      </nav>

      <PageHeader title={t(`admin.import.${kind}.title`)} description={t(`admin.import.${kind}.description`)} />

      <ImportSteps current={step} />

      {step === 'upload' ? (
        <Card className="space-y-4 p-4 sm:p-5">
          <FileImport accept={ACCEPT} maxSizeBytes={MAX_BYTES} onFile={sendFile} isBusy={upload.isPending || sample.isPending} serverError={uploadProblem} />
          <div className="flex flex-wrap items-center gap-2">
            <Button variant="secondary" size="sm" onClick={downloadTemplate} loading={template.isPending}>
              <Download aria-hidden="true" />
              {t('admin.import.template')}
            </Button>
            {env.useMockApi && kind === 'questions' ? (
              <Button variant="ghost" size="sm" onClick={loadSample} loading={sample.isPending} disabled={upload.isPending}>
                <FlaskConical aria-hidden="true" />
                {t('admin.import.useSample')}
              </Button>
            ) : null}
          </div>
          <p className="text-sm text-muted-foreground">{t(`admin.import.${kind}.columnsHelp`)}</p>
        </Card>
      ) : null}

      {step === 'review' && preview ? (
        <div className="space-y-4">
          <Card className="flex flex-wrap items-center gap-3 p-4">
            <span aria-hidden="true" className="flex size-11 items-center justify-center rounded-xl bg-success-soft text-success-text">
              <FileSpreadsheet className="size-6" />
            </span>
            <div className="min-w-0 flex-1 basis-60">
              <p className="break-all font-bold">{preview.fileName}</p>
              <p className="text-sm text-muted-foreground">
                {t('admin.import.fileLine', { rows: formatNumber(preview.totalRows), size: formatBytes(preview.sizeBytes), sheet: preview.sheetName })}
              </p>
            </div>
            <div className="flex flex-wrap gap-2">
              <Button variant="secondary" size="sm" onClick={downloadTemplate} loading={template.isPending}>
                <Download aria-hidden="true" />
                {t('admin.import.template')}
              </Button>
              <Button variant="secondary" size="sm" onClick={() => replaceFile(preview)} disabled={confirm.isPending}>
                <Replace aria-hidden="true" />
                {t('admin.import.replace')}
              </Button>
            </div>
          </Card>

          <div className="grid gap-3 sm:grid-cols-3">
            <StatCard label={t('admin.import.ready')} value={formatNumber(preview.validRows)} tone="success" />
            <StatCard label={t('admin.import.needFixing')} value={formatNumber(preview.errorRows)} tone={preview.errorRows > 0 ? 'danger' : 'default'} hint={preview.errorRows > 0 ? t('admin.import.skippedHint') : undefined} />
            <StatCard label={t(`admin.import.${kind}.duplicates`)} value={formatNumber(preview.duplicateRows)} />
          </div>

          <section aria-labelledby="import-errors" className="space-y-2">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <h2 id="import-errors" className="text-base font-bold">
                {t('admin.import.errorsTitle')}
              </h2>
              {preview.errorRows > 0 ? (
                <Button variant="secondary" size="sm" onClick={() => downloadErrors(preview)} loading={errorReport.isPending}>
                  <Download aria-hidden="true" />
                  {t('admin.import.downloadErrors')}
                </Button>
              ) : null}
            </div>
            {preview.errors.length > 0 ? (
              <ErrorRows errors={preview.errors} />
            ) : (
              <p className="flex items-center gap-2 rounded-xl bg-success-soft p-3 text-sm font-semibold text-success-text">
                <CheckCircle2 className="size-4 shrink-0" aria-hidden="true" />
                {t('admin.import.noErrors')}
              </p>
            )}
          </section>

          <Card className="flex flex-wrap items-center gap-3 p-4">
            <p className="min-w-0 flex-1 basis-64 text-sm text-muted-foreground" aria-live="polite">
              {preview.validRows > 0 ? t(`admin.import.${kind}.willAdd`, { count: preview.validRows }) : t('admin.import.nothingToImport')}
            </p>
            <Button variant="secondary" onClick={() => cancelImport(preview)} disabled={confirm.isPending}>
              {t('common.cancel')}
            </Button>
            <Button onClick={() => runImport(preview)} loading={confirm.isPending} disabled={preview.validRows === 0}>
              {t('admin.import.importRows', { count: preview.validRows })}
            </Button>
          </Card>
        </div>
      ) : null}

      {step === 'done' && result ? (
        <Card className="flex flex-col items-center gap-3 px-4 py-10 text-center">
          <span aria-hidden="true" className="flex size-14 items-center justify-center rounded-full bg-success-soft text-success-text">
            <CheckCircle2 className="size-8" />
          </span>
          <h2 role="status" className="text-xl font-bold">
            {t(`admin.import.${kind}.imported`, { count: result.imported })}
          </h2>
          {result.skipped > 0 ? <p className="text-sm text-muted-foreground">{t('admin.import.skipped', { count: result.skipped })}</p> : null}
          <p className="max-w-md text-sm text-muted-foreground">{t(`admin.import.${kind}.doneHint`)}</p>
          <div className="flex flex-wrap justify-center gap-2 pt-1">
            <Button asChild>
              <Link to={kind === 'questions' ? `${paths.admin.questions}?status=draft` : paths.admin.students}>{t(`admin.import.${kind}.viewAdded`)}</Link>
            </Button>
            <Button variant="secondary" onClick={startAgain}>
              {t('admin.import.another')}
            </Button>
          </div>
        </Card>
      ) : null}
    </div>
  );
}
