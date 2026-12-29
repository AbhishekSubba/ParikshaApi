import { useTranslation } from 'react-i18next';
import { ComingSoon } from '@/components/common/ComingSoon';

export interface SoonProps {
  /** Key in the i18n files, for example "nav.dashboard". */
  titleKey: string;
  module: number;
  designBoard: string;
}

/** A routed placeholder that translates its own title. Each later module replaces these one by one. */
export function Soon({ titleKey, module, designBoard }: SoonProps) {
  const { t } = useTranslation();
  return <ComingSoon title={t(titleKey)} module={module} designBoard={designBoard} />;
}
