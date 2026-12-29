import { useTranslation } from 'react-i18next';
import { Badge } from '@/components/ui/badge';
import type { LeadStage } from '@/types';
import { stageTone } from '../lib/stage';

export function StageBadge({ stage }: { stage: LeadStage }) {
  const { t } = useTranslation();
  return <Badge tone={stageTone(stage)}>{t(`crm.stage.${stage}`)}</Badge>;
}
