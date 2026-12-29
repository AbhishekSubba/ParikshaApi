import type { TFunction } from 'i18next';
import { getProgram } from '@/config/crm';
import { formatDate, formatDay, formatINR, formatTime } from '@/lib/format';
import type { LeadInterest, QuoteInstalment } from '@/types';
import type { FollowUpWhen } from '../lib/followUpWhen';

/** "JEE 2028 · Class 11", or "SSC CGL · Graduate" for an exam that runs every year. */
export function interestText(t: TFunction, interest: LeadInterest): string {
  const program = getProgram(interest.programId);
  const name = interest.targetYear === null ? program.label : `${program.label} ${interest.targetYear}`;
  return `${name} · ${t(`crm.level.${interest.level}`)}`;
}

/** "2 days late", "Today, 5:00 pm", "Tomorrow, 11:00 am" or "Mon 7 Dec, 4:00 pm". */
export function whenText(t: TFunction, when: FollowUpWhen): string {
  switch (when.kind) {
    case 'none':
      return t('crm.when.none');
    case 'late':
      return t('crm.when.late', { count: when.days });
    case 'today':
      return t('crm.when.today', { time: formatTime(when.at).toLowerCase() });
    case 'tomorrow':
      return t('crm.when.tomorrow', { time: formatTime(when.at).toLowerCase() });
    case 'later':
      return t('crm.when.later', { day: formatDay(when.at), time: formatTime(when.at).toLowerCase() });
  }
}

/** "3 instalments: ₹40,000 at admission, ₹34,000 on 15 Jan 2027, ₹34,000 on 15 Feb 2027." */
export function scheduleText(t: TFunction, schedule: QuoteInstalment[]): string {
  const first = schedule[0];
  if (!first) return '';
  if (schedule.length === 1) return t('crm.quote.single', { amount: formatINR(first.amount) });
  const parts = schedule.map((part) =>
    part.dueOn === null ? t('crm.quote.atAdmission', { amount: formatINR(part.amount) }) : t('crm.quote.onDate', { amount: formatINR(part.amount), date: formatDate(part.dueOn) }),
  );
  return t('crm.quote.parts', { count: schedule.length, list: parts.join(', ') });
}

/** "Overdue fees", "All students" or the name of one batch. */
export function audienceLabel(t: TFunction, key: string, name?: string): string {
  if (key === 'overdue-fees' || key === 'all-students') return t(`crm.whatsapp.audience.${key}`);
  return name ?? key;
}
