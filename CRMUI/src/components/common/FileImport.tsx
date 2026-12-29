import { useId, useRef, useState, type DragEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { FileSpreadsheet, Loader2, UploadCloud } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { cn } from '@/lib/cn';

export interface FileImportProps {
  /** File endings that are allowed, for example [".xlsx", ".csv"]. */
  accept: readonly string[];
  maxSizeBytes: number;
  /** Called with a file that passed the checks. The parent uploads it. */
  onFile: (file: File) => void;
  /** True while the file is being sent and checked. The zone shows a spinner and cannot take another file. */
  isBusy?: boolean;
  /** An error from the server for the last file, for example "The sheet is missing these columns". */
  serverError?: string | null;
  className?: string;
}

/**
 * A drop zone for one spreadsheet. Dragging a file onto it works, and so does the "Choose a file" button,
 * which is a real button so it can be reached and used with the keyboard.
 */
export function FileImport({ accept, maxSizeBytes, onFile, isBusy = false, serverError, className }: FileImportProps) {
  const { t } = useTranslation();
  const inputRef = useRef<HTMLInputElement>(null);
  const messageId = useId();
  const [isOver, setIsOver] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);

  const types = accept.join(', ');
  const sizeMb = Math.round(maxSizeBytes / (1024 * 1024));
  const shownProblem = problem ?? serverError ?? null;

  function take(file: File | undefined): void {
    if (!file) return;
    const name = file.name.toLowerCase();
    if (!accept.some((ending) => name.endsWith(ending.toLowerCase()))) {
      setProblem(t('common.fileImport.wrongType', { types }));
    } else if (file.size === 0) {
      setProblem(t('common.fileImport.empty'));
    } else if (file.size > maxSizeBytes) {
      setProblem(t('common.fileImport.tooLarge', { size: sizeMb }));
    } else {
      setProblem(null);
      onFile(file);
    }
    // The same file can be chosen again after a fix, because the input is cleared.
    if (inputRef.current) inputRef.current.value = '';
  }

  function onDrop(event: DragEvent<HTMLDivElement>): void {
    event.preventDefault();
    setIsOver(false);
    if (!isBusy) take(event.dataTransfer.files[0]);
  }

  return (
    <div className={className}>
      <div
        onDragOver={(event) => {
          event.preventDefault();
          if (!isBusy) setIsOver(true);
        }}
        onDragLeave={() => setIsOver(false)}
        onDrop={onDrop}
        className={cn(
          'flex flex-col items-center gap-3 rounded-2xl border-2 border-dashed px-4 py-10 text-center transition-colors',
          isOver ? 'border-primary bg-primary-soft' : 'border-input bg-card',
          shownProblem && 'border-destructive',
        )}
      >
        <span aria-hidden="true" className="flex size-12 items-center justify-center rounded-full bg-primary-soft text-primary-text">
          {isBusy ? <Loader2 className="size-6 animate-spin" /> : <UploadCloud className="size-6" />}
        </span>
        <div className="space-y-1">
          <p className="text-base font-bold">{isBusy ? t('common.fileImport.busy') : t('common.fileImport.drop')}</p>
          <p className="text-sm text-muted-foreground">{t('common.fileImport.rules', { types, size: sizeMb })}</p>
        </div>
        <input
          ref={inputRef}
          type="file"
          accept={accept.join(',')}
          className="sr-only"
          tabIndex={-1}
          aria-hidden="true"
          onChange={(event) => take(event.target.files?.[0])}
        />
        <Button type="button" variant="secondary" disabled={isBusy} onClick={() => inputRef.current?.click()} aria-describedby={shownProblem ? messageId : undefined}>
          <FileSpreadsheet aria-hidden="true" />
          {t('common.fileImport.choose')}
        </Button>
      </div>
      {shownProblem ? (
        <p id={messageId} role="alert" className="mt-2 text-sm text-destructive-text">
          {shownProblem}
        </p>
      ) : null}
    </div>
  );
}
