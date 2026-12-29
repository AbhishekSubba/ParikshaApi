import { useTranslation } from 'react-i18next';
import { Card } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Switch } from '@/components/ui/switch';
import type { TestRules } from '@/types';

export interface RulesCardProps {
  rules: TestRules;
  disabled: boolean;
  onChange: (rules: TestRules) => void;
}

type SwitchKey = 'shuffleQuestions' | 'shuffleOptions' | 'warnOnTabSwitch' | 'showAnswersAfterTest' | 'allowPause';
const switches: SwitchKey[] = ['shuffleQuestions', 'shuffleOptions', 'warnOnTabSwitch', 'showAnswersAfterTest', 'allowPause'];

export function RulesCard({ rules, disabled, onChange }: RulesCardProps) {
  const { t } = useTranslation();

  return (
    <Card className="space-y-3 p-4 sm:p-5">
      <h2 className="text-base font-bold">{t('admin.tests.rules')}</h2>
      <ul className="space-y-1">
        {switches.map((key) => {
          const labelId = `rule-${key}`;
          return (
            <li key={key} className="flex min-h-11 items-center justify-between gap-3">
              <span id={labelId} className="text-sm">
                {t(`admin.tests.rule.${key}`)}
              </span>
              <Switch checked={rules[key]} disabled={disabled} aria-labelledby={labelId} onCheckedChange={(checked) => onChange({ ...rules, [key]: checked })} />
            </li>
          );
        })}
      </ul>

      {rules.warnOnTabSwitch ? (
        <div className="space-y-1.5">
          <Label htmlFor="rule-limit">{t('admin.tests.rule.limit')}</Label>
          <Input
            id="rule-limit"
            type="number"
            inputMode="numeric"
            min={0}
            max={10}
            value={rules.tabSwitchLimit}
            disabled={disabled}
            aria-describedby="rule-limit-help"
            onChange={(event) => onChange({ ...rules, tabSwitchLimit: Math.max(0, Math.min(10, Math.round(Number(event.target.value) || 0))) })}
          />
          <p id="rule-limit-help" className="text-xs text-muted-foreground">
            {t('admin.tests.rule.limitHelp')}
          </p>
        </div>
      ) : null}
    </Card>
  );
}
