import { useForm } from 'react-hook-form';
import { zodResolver } from '@hookform/resolvers/zod';
import { useTranslation } from 'react-i18next';
import { Button } from '@/components/ui/button';
import { Dialog, DialogContent, DialogDescription, DialogFooter, DialogHeader, DialogTitle } from '@/components/ui/dialog';
import { Label } from '@/components/ui/label';
import { Select } from '@/components/ui/select';
import { changeTopicSchema, type ChangeTopicForm } from '@/schemas/question.schema';
import type { ExamFamily, TaxonomyExam } from '@/types';
import { subjectsOf, topicsOf } from '../../lib/taxonomy';

export interface ChangeTopicDialogProps {
  open: boolean;
  onOpenChange: (open: boolean) => void;
  count: number;
  /** The exam all the selected questions belong to. Null when they come from more than one. */
  exam: ExamFamily | null;
  taxonomy: TaxonomyExam[] | undefined;
  onSubmit: (subject: string, topic: string) => Promise<void>;
}

function TopicForm({ exam, taxonomy, onSubmit, onClose }: Pick<ChangeTopicDialogProps, 'taxonomy' | 'onSubmit'> & { exam: ExamFamily; onClose: () => void }) {
  const { t } = useTranslation();
  const {
    register,
    handleSubmit,
    watch,
    setValue,
    formState: { errors, isSubmitting },
  } = useForm<ChangeTopicForm>({ resolver: zodResolver(changeTopicSchema), defaultValues: { subject: '', topic: '' } });

  const subject = watch('subject');
  const subjects = subjectsOf(taxonomy ?? [], exam);
  const topics = topicsOf(taxonomy ?? [], exam, subject);
  const subjectField = register('subject');

  async function submit(values: ChangeTopicForm): Promise<void> {
    try {
      await onSubmit(values.subject, values.topic);
      onClose();
    } catch {
      // The screen has already shown the error. The dialog stays open for another try.
    }
  }

  return (
    <form noValidate onSubmit={(event) => void handleSubmit(submit)(event)} className="space-y-4">
      <div className="space-y-1.5">
        <Label htmlFor="move-subject">{t('admin.questions.subject')}</Label>
        <Select
          id="move-subject"
          invalid={Boolean(errors.subject)}
          aria-describedby={errors.subject ? 'move-subject-error' : undefined}
          {...subjectField}
          onChange={(event) => {
            void subjectField.onChange(event);
            // The old topic belongs to the old subject.
            setValue('topic', '');
          }}
        >
          <option value="">{t('admin.questions.chooseSubject')}</option>
          {subjects.map((name) => (
            <option key={name} value={name}>
              {name}
            </option>
          ))}
        </Select>
        {errors.subject?.message ? (
          <p id="move-subject-error" role="alert" className="text-sm font-semibold text-destructive-text">
            {t(errors.subject.message)}
          </p>
        ) : null}
      </div>

      <div className="space-y-1.5">
        <Label htmlFor="move-topic">{t('admin.questions.topic')}</Label>
        <Select id="move-topic" invalid={Boolean(errors.topic)} disabled={!subject} aria-describedby={errors.topic ? 'move-topic-error' : undefined} {...register('topic')}>
          <option value="">{subject ? t('admin.questions.chooseTopic') : t('admin.questions.chooseSubjectFirst')}</option>
          {topics.map((name) => (
            <option key={name} value={name}>
              {name}
            </option>
          ))}
        </Select>
        {errors.topic?.message ? (
          <p id="move-topic-error" role="alert" className="text-sm font-semibold text-destructive-text">
            {t(errors.topic.message)}
          </p>
        ) : null}
      </div>

      <DialogFooter className="gap-2 sm:gap-2">
        <Button variant="secondary" onClick={onClose} disabled={isSubmitting}>
          {t('common.cancel')}
        </Button>
        <Button type="submit" loading={isSubmitting}>
          {t('admin.questions.changeTopic.submit')}
        </Button>
      </DialogFooter>
    </form>
  );
}

export function ChangeTopicDialog({ open, onOpenChange, count, exam, taxonomy, onSubmit }: ChangeTopicDialogProps) {
  const { t } = useTranslation();

  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent>
        <DialogHeader>
          <DialogTitle>{t('admin.questions.changeTopic.title', { count })}</DialogTitle>
          <DialogDescription>{exam ? t('admin.questions.changeTopic.hint', { exam: t(`exam.family.${exam}`) }) : t('admin.questions.changeTopic.mixed')}</DialogDescription>
        </DialogHeader>
        {exam ? (
          <TopicForm exam={exam} taxonomy={taxonomy} onSubmit={onSubmit} onClose={() => onOpenChange(false)} />
        ) : (
          <DialogFooter>
            <Button variant="secondary" onClick={() => onOpenChange(false)}>
              {t('common.close')}
            </Button>
          </DialogFooter>
        )}
      </DialogContent>
    </Dialog>
  );
}
