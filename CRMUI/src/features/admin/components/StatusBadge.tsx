import { useTranslation } from 'react-i18next';
import { Archive, CheckCircle2, CircleDashed, Clock, Eye, Mail, MessageSquareWarning, Moon, Radio, Timer } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import type { QuestionStatus, ReviewStatus, SeriesStatus, StudentStatus, TestStatus } from '@/types';

/** A question's state, as a word with a symbol. Colour alone never carries the meaning. */
export function QuestionStatusBadge({ status }: { status: QuestionStatus }) {
  const { t } = useTranslation();
  const label = t(`admin.questions.status.${status}`);
  switch (status) {
    case 'published':
      return (
        <Badge tone="success">
          <CheckCircle2 className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'draft':
      return (
        <Badge tone="neutral">
          <CircleDashed className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'in-review':
      return (
        <Badge tone="warning">
          <Eye className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'archived':
      return (
        <Badge tone="neutral">
          <Archive className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
  }
}

/** A test's state. A draft shows how far the checking is, because that is what matters until it goes live. */
export function TestStatusBadge({ status, review = 'draft' }: { status: TestStatus; review?: ReviewStatus }) {
  const { t } = useTranslation();
  if (status === 'draft' && review !== 'draft') {
    const Icon = review === 'approved' ? CheckCircle2 : review === 'submitted' ? Eye : MessageSquareWarning;
    return (
      <Badge tone={review === 'approved' ? 'success' : 'warning'}>
        <Icon className="size-3" aria-hidden="true" />
        {t(`admin.tests.review.${review}`)}
      </Badge>
    );
  }
  const label = t(`admin.tests.status.${status}`);
  switch (status) {
    case 'live':
      return (
        <Badge tone="destructive">
          <Radio className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'scheduled':
      return (
        <Badge tone="primary">
          <Clock className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'draft':
      return (
        <Badge tone="neutral">
          <CircleDashed className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
    case 'ended':
      return (
        <Badge tone="success">
          <Timer className="size-3" aria-hidden="true" />
          {label}
        </Badge>
      );
  }
}

const seriesTones = { published: 'success', draft: 'warning', archived: 'neutral' } as const;

/** A test series' state. Published series are on sale, drafts are not shown to students. */
export function SeriesStatusBadge({ status }: { status: SeriesStatus }) {
  const { t } = useTranslation();
  const Icon = status === 'published' ? CheckCircle2 : status === 'draft' ? CircleDashed : Archive;
  return (
    <Badge tone={seriesTones[status]}>
      <Icon className="size-3" aria-hidden="true" />
      {t(`admin.series.status.${status}`)}
    </Badge>
  );
}

/** A student's state: active in the last weeks, invited but not signed in yet, or gone quiet. */
export function StudentStatusBadge({ status }: { status: StudentStatus }) {
  const { t } = useTranslation();
  const label = t(`admin.students.status.${status}`);
  if (status === 'active') {
    return (
      <Badge tone="success">
        <CheckCircle2 className="size-3" aria-hidden="true" />
        {label}
      </Badge>
    );
  }
  if (status === 'invited') {
    return (
      <Badge tone="primary">
        <Mail className="size-3" aria-hidden="true" />
        {label}
      </Badge>
    );
  }
  return (
    <Badge tone="neutral">
      <Moon className="size-3" aria-hidden="true" />
      {label}
    </Badge>
  );
}
