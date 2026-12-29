import type { LeadStage } from '@/types';

export type StageTone = 'neutral' | 'primary' | 'success' | 'warning' | 'destructive' | 'marked';

/** The colour of a stage chip. Each chip also carries the stage's name. */
export function stageTone(stage: LeadStage): StageTone {
  switch (stage) {
    case 'new':
      return 'primary';
    case 'contacted':
      return 'neutral';
    case 'demo-booked':
      return 'marked';
    case 'negotiation':
      return 'warning';
    case 'admitted':
      return 'success';
    case 'lost':
      return 'destructive';
  }
}
