import { useTranslation } from 'react-i18next';
import { Check, Clock, X } from 'lucide-react';
import { Badge } from '@/components/ui/badge';
import { templateParts } from '@/lib/templates';
import type { CampaignStatus, TemplateStatus } from '@/types';

export function TemplateStatusBadge({ status }: { status: TemplateStatus }) {
  const { t } = useTranslation();
  const label = t(`crm.whatsapp.templateStatus.${status}`);
  if (status === 'approved') {
    return (
      <Badge tone="success">
        <Check className="size-3" aria-hidden="true" />
        {label}
      </Badge>
    );
  }
  if (status === 'rejected') {
    return (
      <Badge tone="destructive">
        <X className="size-3" aria-hidden="true" />
        {label}
      </Badge>
    );
  }
  return (
    <Badge tone="warning">
      <Clock className="size-3" aria-hidden="true" />
      {label}
    </Badge>
  );
}

export function CampaignStatusBadge({ status }: { status: CampaignStatus }) {
  const { t } = useTranslation();
  const label = t(`crm.whatsapp.campaignStatus.${status}`);
  if (status === 'sent') {
    return (
      <Badge tone="success">
        <Check className="size-3" aria-hidden="true" />
        {label}
      </Badge>
    );
  }
  return <Badge tone={status === 'scheduled' ? 'warning' : 'neutral'}>{label}</Badge>;
}

/** A template's words with the [Variables] in bold, the way the family will see the message with the blanks to be filled. */
export function TemplateText({ body }: { body: string }) {
  return (
    <>
      {templateParts(body).map((part, index) =>
        part.variable ? (
          <strong key={index} className="font-bold">
            {part.text}
          </strong>
        ) : (
          <span key={index}>{part.text}</span>
        ),
      )}
    </>
  );
}
