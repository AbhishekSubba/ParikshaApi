import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { errorMessage } from '@/api/errors';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Textarea } from '@/components/ui/textarea';

export interface NoteDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  title: string;
  description: string;
  label: string;
  /** Shown when the note is empty. */
  emptyMessage: string;
  confirmLabel: string;
  tone?: 'primary' | 'destructive';
  /** Throws when it fails. The dialog then stays open with the reason. */
  onConfirm: (note: string) => Promise<void>;
}

function Body({ label, emptyMessage, confirmLabel, tone = 'primary', onConfirm, onOpenChange }: Omit<NoteDialogProps, 'open' | 'title' | 'description'>) {
  const { t } = useTranslation();
  const [note, setNote] = useState('');
  const [problem, setProblem] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function submit(event: FormEvent): Promise<void> {
    event.preventDefault();
    if (!note.trim()) {
      setProblem(emptyMessage);
      return;
    }
    setBusy(true);
    try {
      await onConfirm(note.trim());
      onOpenChange(false);
    } catch (error) {
      setProblem(errorMessage(error));
    } finally {
      setBusy(false);
    }
  }

  return (
    <form noValidate onSubmit={(event) => void submit(event)} className="space-y-4">
      <div className="space-y-1.5">
        <Label htmlFor="note-text">{label}</Label>
        <Textarea id="note-text" rows={4} maxLength={1000} value={note} aria-invalid={Boolean(problem)} aria-describedby={problem ? 'note-problem' : undefined} onChange={(event) => setNote(event.target.value)} />
        {problem ? (
          <p id="note-problem" role="alert" className="text-sm font-semibold text-destructive-text">
            {problem}
          </p>
        ) : null}
      </div>
      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" disabled={busy} onClick={() => onOpenChange(false)}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" variant={tone} loading={busy}>
          {confirmLabel}
        </Button>
      </DialogFooter>
    </form>
  );
}

/** Asks for a short text the other person will read, for example why something was sent back. */
export function NoteDialog({ open, onOpenChange, title, description, ...body }: NoteDialogProps) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        {open ? <Body onOpenChange={onOpenChange} {...body} /> : null}
      </DialogContent>
    </Dialog>
  );
}
