import { useMemo } from 'react';
import { useTranslation } from 'react-i18next';
import { Bar, BarChart, LabelList, ResponsiveContainer, Tooltip, XAxis, YAxis, type TooltipProps } from 'recharts';
import { Card } from '@/components/ui/card';
import { useChartColors } from '@/hooks/useChartColors';
import { formatNumber } from '@/lib/format';
import type { ScoreBucket } from '@/types';

export interface ScoreDistributionProps {
  buckets: ScoreBucket[];
  totalMarks: number;
}

interface Point {
  label: string;
  count: number;
}

function isPoint(value: unknown): value is Point {
  return typeof value === 'object' && value !== null && 'label' in value && 'count' in value;
}

function DistributionTooltip({ active, payload }: TooltipProps<number, string>) {
  const { t } = useTranslation();
  const point: unknown = payload?.[0]?.payload;
  if (!active || !isPoint(point)) return null;
  return (
    <div className="rounded-lg border bg-card px-3 py-2 text-xs shadow-md">
      <p className="tabular font-bold">{t('admin.analytics.distribution.marks', { range: point.label })}</p>
      <p className="tabular">{t('admin.analytics.distribution.tooltip', { count: point.count, formatted: formatNumber(point.count) })}</p>
    </div>
  );
}

/** How many students scored in each band of marks. */
export function ScoreDistribution({ buckets, totalMarks }: ScoreDistributionProps) {
  const { t } = useTranslation();
  const colors = useChartColors();

  const points = useMemo<Point[]>(() => buckets.map((bucket) => ({ label: `${bucket.from}–${bucket.to}`, count: bucket.count })), [buckets]);
  const top = Math.max(1, ...points.map((point) => point.count));
  const size = Math.round(totalMarks / Math.max(1, buckets.length));

  return (
    <Card role="region" aria-labelledby="distribution-title" className="space-y-3 p-4 sm:p-5">
      <div>
        <h2 id="distribution-title" className="text-base font-bold">
          {t('admin.analytics.distribution.title')}
        </h2>
        <p className="text-sm text-muted-foreground">{t('admin.analytics.distribution.note', { total: totalMarks, size })}</p>
      </div>

      {points.length === 0 ? (
        <p className="py-8 text-center text-sm text-muted-foreground">{t('admin.analytics.distribution.empty')}</p>
      ) : (
        <>
          {/* On a narrow screen the chart scrolls sideways instead of squeezing ten labels together. */}
          <div className="overflow-x-auto" aria-hidden="true">
            <div className="h-56 min-w-[520px]">
              <ResponsiveContainer width="100%" height="100%">
                <BarChart data={points} margin={{ top: 20, right: 4, left: 4, bottom: 0 }} barCategoryGap="12%">
                  <XAxis dataKey="label" interval={0} tickLine={false} axisLine={{ stroke: colors.grid }} tick={{ fontSize: 11, fill: colors.text }} />
                  <YAxis hide domain={[0, top * 1.1]} />
                  <Tooltip cursor={{ fill: colors.grid, opacity: 0.4 }} content={<DistributionTooltip />} />
                  <Bar dataKey="count" fill={colors.primary} radius={[4, 4, 0, 0]} isAnimationActive={false}>
                    <LabelList dataKey="count" position="top" fontSize={11} fill={colors.text} />
                  </Bar>
                </BarChart>
              </ResponsiveContainer>
            </div>
          </div>

          <table className="sr-only">
            <caption>{t('admin.analytics.distribution.table')}</caption>
            <thead>
              <tr>
                <th scope="col">{t('admin.analytics.distribution.colMarks')}</th>
                <th scope="col">{t('admin.analytics.distribution.colStudents')}</th>
              </tr>
            </thead>
            <tbody>
              {points.map((point) => (
                <tr key={point.label}>
                  <th scope="row">{point.label}</th>
                  <td>{formatNumber(point.count)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </Card>
  );
}
