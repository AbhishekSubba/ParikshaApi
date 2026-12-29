import { ArrowRight } from 'lucide-react';
import { useTranslation } from 'react-i18next';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { cn } from '@/lib/cn';
import { formatPercent } from '@/lib/format';
import type { ResultTopic } from '@/types';
import type { TopicFilter } from '../lib/outcome';

export interface TopicInsightsProps {
  strong: ResultTopic[];
  weak: ResultTopic[];
  onReview: (topic: TopicFilter) => void;
}

interface TopicListProps {
  title: string;
  hint: string;
  topics: ResultTopic[];
  tone: 'strong' | 'weak';
  onReview: (topic: TopicFilter) => void;
}

function TopicList({ title, hint, topics, tone, onReview }: TopicListProps) {
  const { t } = useTranslation();

  return (
    <Card className="space-y-3 p-4 sm:p-5">
      <div>
        <h3 className="text-base font-bold">{title}</h3>
        <p className="text-sm text-muted-foreground">{hint}</p>
      </div>

      {topics.length === 0 ? (
        <p className="py-4 text-center text-sm text-muted-foreground">{t('result.topics.none')}</p>
      ) : (
        <ul className="divide-y">
          {topics.map((topic) => (
            <li key={`${topic.subject}-${topic.topic}`} className="space-y-1.5 py-3 first:pt-0 last:pb-0">
              <div className="flex items-start justify-between gap-3">
                <div className="min-w-0">
                  <p className="text-sm font-semibold">{topic.topic}</p>
                  <p className="text-xs text-muted-foreground">{topic.subject}</p>
                </div>
                <p className={cn('tabular shrink-0 text-sm font-bold', tone === 'strong' ? 'text-success-text' : 'text-warning-text')}>
                  {formatPercent(topic.accuracy)}
                </p>
              </div>
              <span aria-hidden="true" className="block h-2 overflow-hidden rounded-full bg-muted">
                <span
                  className={cn('block h-full rounded-full', tone === 'strong' ? 'bg-success' : 'bg-warning')}
                  style={{ width: `${Math.min(100, Math.max(0, topic.accuracy))}%` }}
                />
              </span>
              <div className="flex flex-wrap items-center justify-between gap-2">
                <p className="tabular text-xs text-muted-foreground">{t('result.topics.score', { correct: topic.correct, total: topic.total })}</p>
                <Button
                  variant="ghost"
                  size="sm"
                  className="-mr-2 text-primary-text"
                  onClick={() => onReview({ subject: topic.subject, topic: topic.topic })}
                  aria-label={t('result.topics.reviewLabel', { count: topic.total, topic: topic.topic })}
                >
                  {t('result.topics.review', { count: topic.total })}
                  <ArrowRight aria-hidden="true" />
                </Button>
              </div>
            </li>
          ))}
        </ul>
      )}
    </Card>
  );
}

export function TopicInsights({ strong, weak, onReview }: TopicInsightsProps) {
  const { t } = useTranslation();

  return (
    <div className="grid gap-3 md:grid-cols-2">
      <TopicList title={t('result.topics.strongTitle')} hint={t('result.topics.strongHint')} topics={strong} tone="strong" onReview={onReview} />
      <TopicList title={t('result.topics.weakTitle')} hint={t('result.topics.weakHint')} topics={weak} tone="weak" onReview={onReview} />
    </div>
  );
}
