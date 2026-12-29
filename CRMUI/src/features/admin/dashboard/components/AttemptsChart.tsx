import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { Bar, BarChart, LabelList, ResponsiveContainer, Tooltip, XAxis, YAxis, type TooltipProps } from 'recharts';
import { Card } from '@/components/ui/card';
import { useChartColors } from '@/hooks/useChartColors';
import { formatDay, formatNumber } from '@/lib/format';
import type { AttemptsPerDay } from '@/types';
import { dayOfMonth, shortCount } from '../lib/dayText';

export interface AttemptsChartProps {
  days: AttemptsPerDay[];
}

interface Point {
  date: string;
  day: number;
  attempts: number;
  short: string;
}

function isPoint(value: unknown): value is Point {
  return typeof value === 'object' && value !== null && 'date' in value && 'attempts' in value;
}

function AttemptsTooltip({ active, payload }: TooltipProps<number, string>) {
  const { t } = useTranslation();
  const point: unknown = payload?.[0]?.payload;
  if (!active || !isPoint(point)) return null;
  return (
    <div className="rounded-lg border bg-card px-3 py-2 text-xs shadow-md">
      <p className="font-bold">{formatDay(`${point.date}T12:00:00+05:30`)}</p>
      <p className="tabular">{t('admin.dashboard.attempts.tooltip', { count: point.attempts, formatted: formatNumber(point.attempts) })}</p>
    </div>
  );
}

/** Test attempts on each of the last days. */
export function AttemptsChart({ days }: AttemptsChartProps) {
  const { t } = useTranslation();
  const colors = useChartColors();

  const points = useMemo<Point[]>(() => days.map((item) => ({ date: item.date, day: dayOfMonth(item.date), attempts: item.attempts, short: shortCount(item.attempts) })), [days]);
  const total = points.reduce((sum, point) => sum + point.attempts, 0);
  const top = Math.max(1, ...points.map((point) => point.attempts));

  return (
    <Card role="region" aria-labelledby="attempts-title" className="space-y-3 p-4 sm:p-5">
      <div>
        <h2 id="attempts-title" className="text-base font-bold">
          {t('admin.dashboard.attempts.title')}
        </h2>
        <p className="tabular text-sm text-muted-foreground">{t('admin.dashboard.attempts.range', { count: points.length, total: formatNumber(total) })}</p>
      </div>

      {points.length === 0 ? (
        <p className="py-8 text-center text-sm text-muted-foreground">{t('admin.dashboard.attempts.empty')}</p>
      ) : (
        <>
          {/* The picture repeats the table below it, so a screen reader reads the numbers once, from the table. */}
          <div className="h-48" aria-hidden="true">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={points} margin={{ top: 20, right: 4, left: 4, bottom: 0 }} barCategoryGap="18%">
                <XAxis dataKey="day" interval={0} tickLine={false} axisLine={{ stroke: colors.grid }} tick={{ fontSize: 11, fill: colors.text }} />
                <YAxis hide domain={[0, top * 1.1]} />
                <Tooltip cursor={{ fill: colors.grid, opacity: 0.4 }} content={<AttemptsTooltip />} />
                <Bar dataKey="attempts" fill={colors.primary} radius={[4, 4, 0, 0]} isAnimationActive={false}>
                  <LabelList dataKey="short" position="top" fontSize={10} fill={colors.text} />
                </Bar>
              </BarChart>
            </ResponsiveContainer>
          </div>

          <table className="sr-only">
            <caption>{t('admin.dashboard.attempts.table')}</caption>
            <thead>
              <tr>
                <th scope="col">{t('admin.dashboard.attempts.colDay')}</th>
                <th scope="col">{t('admin.dashboard.attempts.colAttempts')}</th>
              </tr>
            </thead>
            <tbody>
              {points.map((point) => (
                <tr key={point.date}>
                  <th scope="row">{formatDay(`${point.date}T12:00:00+05:30`)}</th>
                  <td>{formatNumber(point.attempts)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </Card>
  );
}
