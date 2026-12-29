import { useTranslation } from 'react-i18next';
import { Badge } from '@/components/ui/badge';
import type { Difficulty } from '@/types';

const tones = { easy: 'success', medium: 'warning', hard: 'destructive' } as const;

export function DifficultyBadge({ difficulty }: { difficulty: Difficulty }) {
  const { t } = useTranslation();
  return <Badge tone={tones[difficulty]}>{t(`result.difficulty.${difficulty}`)}</Badge>;
}
