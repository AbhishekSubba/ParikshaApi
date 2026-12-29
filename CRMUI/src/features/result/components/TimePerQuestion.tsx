import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { Bar, BarChart, Cell, ReferenceLine, ResponsiveContainer, Tooltip, XAxis, YAxis, type TooltipProps } from 'recharts';
import { Card } from '@/components/ui/card';
import { useChartColors } from '@/hooks/useChartColors';
import { formatMinSec } from '@/lib/format';
import type { ReviewQuestion } from '@/types';

/** A question that took longer than this is drawn in orange. */
export const SLOW_QUESTION_SECONDS = 180;

export interface TimePerQuestionProps {
  questions: ReviewQuestion[];
}

interface TimePoint {
  number: number;
  seconds: number;
  outcome: ReviewQuestion['outcome'];
}

function isTimePoint(value: unknown): value is TimePoint {
  return typeof value === 'object' && value !== null && 'number' in value && 'seconds' in value && 'outcome' in value;
}

function TimeTooltip({ active, payload }: TooltipProps<number, string>) {
  const { t } = useTranslation();
  const point: unknown = payload?.[0]?.payload;
  if (!active || !isTimePoint(point)) return null;
  return (
    <div className="rounded-lg border bg-card px-3 py-2 text-xs shadow-md">
      <p className="font-bold">{t('exam.attempt.qShort', { number: point.number })}</p>
      <p className="tabular">
        {formatMinSec(point.seconds)} · {t(`result.outcome.${point.outcome}`)}
      </p>
    </div>
  );
}

interface SectionSpan {
  id: string;
  name: string;
  count: number;
}

/** Walks the questions in order and groups neighbours that share a section. */
function sectionSpans(questions: ReviewQuestion[]): SectionSpan[] {
  const spans: SectionSpan[] = [];
  for (const question of questions) {
    const last = spans[spans.length - 1];
    if (last && last.id === question.sectionId) last.count += 1;
    else spans.push({ id: question.sectionId, name: question.subject, count: 1 });
  }
  return spans;
}

export function TimePerQuestion({ questions }: TimePerQuestionProps) {
  const { t } = useTranslation();
  const colors = useChartColors();

  const points = useMemo<TimePoint[]>(
    () => questions.map((question) => ({ number: question.number, seconds: question.timeSeconds, outcome: question.outcome })),
    [questions],
  );
  const spans = useMemo(() => sectionSpans(questions), [questions]);
  const ticks = useMemo(() => points.map((point) => point.number).filter((number) => number === 1 || number % 5 === 0), [points]);

  const total = points.reduce((sum, point) => sum + point.seconds, 0);
  const average = points.length > 0 ? total / points.length : 0;
  const slowest = points.reduce<TimePoint | null>((best, point) => (best === null || point.seconds > best.seconds ? point : best), null);
  const slowCount = points.filter((point) => point.seconds > SLOW_QUESTION_SECONDS).length;
  const top = Math.max(SLOW_QUESTION_SECONDS + 30, ...points.map((point) => point.seconds));

  if (points.length === 0) {
    return (
      <Card className="p-5">
        <p className="text-center text-sm text-muted-foreground">{t('result.time.empty')}</p>
      </Card>
    );
  }

  return (
    <Card className="space-y-3 p-4 sm:p-5">
      <h3 className="text-base font-bold">{t('result.time.title')}</h3>
      <div className="flex flex-wrap items-baseline justify-between gap-x-4 gap-y-1">
        <p className="tabular text-sm">
          {t('result.time.average')} <strong className="text-base">{formatMinSec(average)}</strong>
        </p>
        {slowest ? (
          <p className="tabular text-sm text-muted-foreground">
            {t('result.time.slowest', { number: slowest.number, time: formatMinSec(slowest.seconds) })}
          </p>
        ) : null}
      </div>

      {/* The chart is a picture of the table that follows it, so screen readers read the numbers once, from the table. */}
      <div className="h-44" aria-hidden="true">
        <ResponsiveContainer width="100%" height="100%">
          <BarChart data={points} margin={{ top: 8, right: 4, left: 0, bottom: 0 }} barCategoryGap={1}>
            <XAxis dataKey="number" ticks={ticks} interval={0} tickLine={false} axisLine={{ stroke: colors.grid }} tick={{ fontSize: 11, fill: colors.text }} />
            <YAxis hide domain={[0, top]} />
            <Tooltip cursor={{ fill: colors.grid, opacity: 0.4 }} content={<TimeTooltip />} />
            <ReferenceLine
              y={SLOW_QUESTION_SECONDS}
              stroke={colors.warning}
              strokeDasharray="4 3"
              label={{ value: t('result.time.limitLine'), position: 'insideTopRight', fontSize: 11, fill: colors.warning }}
            />
            <Bar dataKey="seconds" radius={[2, 2, 0, 0]} isAnimationActive={false}>
              {points.map((point) => (
                <Cell key={point.number} fill={point.seconds > SLOW_QUESTION_SECONDS ? colors.warning : colors.primary} />
              ))}
            </Bar>
          </BarChart>
        </ResponsiveContainer>
      </div>

      <div aria-hidden="true" className="flex gap-0.5 text-[11px] font-semibold text-muted-foreground">
        {spans.map((span) => (
          <span key={`${span.id}-${span.name}`} style={{ flexGrow: span.count, flexBasis: 0 }} className="truncate rounded bg-muted px-1.5 py-0.5 text-center">
            {span.name}
          </span>
        ))}
      </div>

      <ul className="flex flex-wrap gap-x-4 gap-y-1 text-xs text-muted-foreground">
        <li className="flex items-center gap-1.5">
          <span aria-hidden="true" className="size-2.5 rounded-sm bg-primary" />
          {t('result.time.legendNormal')}
        </li>
        <li className="flex items-center gap-1.5">
          <span aria-hidden="true" className="size-2.5 rounded-sm" style={{ backgroundColor: colors.warning }} />
          {t('result.time.legendSlow', { count: slowCount })}
        </li>
      </ul>

      <table className="sr-only">
        <caption>{t('result.time.table')}</caption>
        <thead>
          <tr>
            <th scope="col">{t('result.time.colQuestion')}</th>
            <th scope="col">{t('result.time.colTime')}</th>
            <th scope="col">{t('result.time.colResult')}</th>
          </tr>
        </thead>
        <tbody>
          {points.map((point) => (
            <tr key={point.number}>
              <th scope="row">{point.number}</th>
              <td>{formatMinSec(point.seconds)}</td>
              <td>{t(`result.outcome.${point.outcome}`)}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </Card>
  );
}
