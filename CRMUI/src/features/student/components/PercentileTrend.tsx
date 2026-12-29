import { useTranslation } from 'react-i18next';
import { Bar, BarChart, LabelList, ResponsiveContainer, XAxis, YAxis } from 'recharts';
import { ArrowDown, ArrowUp, Minus } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { Card } from '@/components/ui/card';
import { useChartColors } from '@/hooks/useChartColors';
import type { PercentilePoint } from '@/types';

export interface PercentileTrendProps {
  points: PercentilePoint[];
  /** Last point minus the one before it. Null with fewer than two points. */
  change: number | null;
}

function ChangeBadge({ change }: { change: number | null }) {
  const { t } = useTranslation();
  if (change === null) return null;
  const value = Math.abs(change).toFixed(1);
  if (Math.abs(change) < 0.05) {
    return (
      <Badge tone="neutral">
        <Minus className="size-3" aria-hidden="true" />
        {t('student.dashboard.trendFlat')}
      </Badge>
    );
  }
  return change > 0 ? (
    <Badge tone="success">
      <ArrowUp className="size-3" aria-hidden="true" />
      {t('student.dashboard.trendUp', { value })}
    </Badge>
  ) : (
    <Badge tone="warning">
      <ArrowDown className="size-3" aria-hidden="true" />
      {t('student.dashboard.trendDown', { value })}
    </Badge>
  );
}

export function PercentileTrend({ points, change }: PercentileTrendProps) {
  const { t } = useTranslation();
  const colors = useChartColors();

  return (
    <Card className="space-y-3 p-4 sm:p-5">
      <div className="flex flex-wrap items-center justify-between gap-2">
        <h2 className="text-base font-bold">{t('student.dashboard.trendTitle', { count: points.length })}</h2>
        <ChangeBadge change={change} />
      </div>

      {points.length === 0 ? (
        <p className="py-6 text-center text-sm text-muted-foreground">{t('student.dashboard.trendEmpty')}</p>
      ) : (
        <>
          {/* The bars are a picture of the table below, so screen readers get the numbers once, from the table. */}
          <div className="h-44" aria-hidden="true">
            <ResponsiveContainer width="100%" height="100%">
              <BarChart data={points} margin={{ top: 18, right: 4, left: 4, bottom: 0 }}>
                <XAxis dataKey="label" tickLine={false} axisLine={false} tick={{ fontSize: 12, fill: colors.text }} />
                <YAxis hide domain={[60, 100]} />
                <Bar dataKey="value" fill={colors.primary} radius={[6, 6, 0, 0]} isAnimationActive={false}>
                  <LabelList
                    dataKey="value"
                    position="top"
                    fontSize={11}
                    fill={colors.text}
                    formatter={(value: unknown) => (typeof value === 'number' ? value.toFixed(1) : '')}
                  />
                </Bar>
              </BarChart>
            </ResponsiveContainer>
          </div>
          <table className="sr-only">
            <caption>{t('student.dashboard.trendTable')}</caption>
            <tbody>
              {points.map((point) => (
                <tr key={point.label}>
                  <th scope="row">{point.label}</th>
                  <td>{point.value.toFixed(2)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </>
      )}
    </Card>
  );
}
