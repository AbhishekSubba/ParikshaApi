import { Link } from 'react-router-dom';
import { useTranslation } from 'react-i18next';
import { ChevronRight, HelpCircle, LogOut, Receipt } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { paths } from '@/app/paths';
import { QueryState } from '@/components/common/QueryState';
import { PageHeader } from '@/components/common/PageHeader';
import { Avatar } from '@/components/ui/avatar';
import { Card } from '@/components/ui/card';
import { Select } from '@/components/ui/select';
import { Skeleton } from '@/components/ui/skeleton';
import { Switch } from '@/components/ui/switch';
import { SUPPORT_EMAIL } from '@/config/constants';
import { useAuth } from '@/hooks/useAuth';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import { useTheme } from '@/hooks/useTheme';
import type { ThemeChoice } from '@/app/ThemeProvider';
import type { QuestionLanguage, StudentPreferences, StudentProfile } from '@/types';
import { PreferenceRow } from './components/PreferenceRow';
import { useProfile, useUpdatePreferences } from './queries';

const themeChoices: readonly ThemeChoice[] = ['light', 'dark', 'system'];

function ProfileSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-4">
      <Skeleton className="h-24 rounded-2xl" />
      <Skeleton className="h-64 rounded-2xl" />
      <Skeleton className="h-40 rounded-2xl" />
    </div>
  );
}

const rowLink =
  'flex min-h-14 w-full items-center gap-3 px-4 py-2.5 text-left text-sm font-semibold hover:bg-muted sm:px-5 [&_svg]:size-4 [&_svg]:shrink-0';

function ProfileBody({ profile }: { profile: StudentProfile }) {
  const { t } = useTranslation();
  const { signOut } = useAuth();
  const { choice, setChoice } = useTheme();
  const update = useUpdatePreferences();

  function save(patch: Partial<StudentPreferences>): void {
    update.mutate(patch, {
      onSuccess: () => toast.success(t('student.profile.saved')),
      onError: (error) => toast.error(`${t('student.profile.saveFailed')} ${errorMessage(error)}`),
    });
  }

  const { preferences } = profile;

  return (
    <div className="space-y-4">
      <Card className="flex items-center gap-4 p-4 sm:p-5">
        <Avatar name={profile.name} className="size-14 text-lg" />
        <div className="min-w-0">
          <h2 className="truncate text-lg font-bold">{profile.name}</h2>
          <p className="truncate text-sm text-muted-foreground">{profile.email}</p>
          <p className="text-sm text-muted-foreground">
            {profile.batchName ? t('student.profile.signedIn', { batch: profile.batchName }) : t('student.profile.signedInNoBatch')}
          </p>
        </div>
      </Card>

      <section aria-labelledby="prefs-title" className="space-y-2">
        <h2 id="prefs-title" className="text-base font-bold">
          {t('student.profile.preferences')}
        </h2>
        <Card className="overflow-hidden">
          <ul className="divide-y">
            <PreferenceRow labelId="pref-language" label={t('student.profile.questionLanguage')}>
              <Select
                aria-labelledby="pref-language"
                className="min-w-40"
                value={preferences.questionLanguage}
                onChange={(event) => {
                  const questionLanguage: QuestionLanguage = event.target.value === 'hi' ? 'hi' : 'en';
                  save({ questionLanguage });
                }}
              >
                <option value="en">English</option>
                <option value="hi">हिन्दी</option>
              </Select>
            </PreferenceRow>

            <PreferenceRow labelId="pref-theme" label={t('student.profile.appearance')}>
              <Select
                aria-labelledby="pref-theme"
                className="min-w-40"
                value={choice}
                onChange={(event) => {
                  const next = themeChoices.find((value) => value === event.target.value);
                  if (next) setChoice(next);
                }}
              >
                {themeChoices.map((value) => (
                  <option key={value} value={value}>
                    {t(`student.profile.theme.${value}`)}
                  </option>
                ))}
              </Select>
            </PreferenceRow>

            <PreferenceRow labelId="pref-whatsapp" label={t('student.profile.whatsapp')}>
              <Switch aria-labelledby="pref-whatsapp" checked={preferences.whatsappReminders} onCheckedChange={(checked) => save({ whatsappReminders: checked })} />
            </PreferenceRow>

            <PreferenceRow labelId="pref-show-name" label={t('student.profile.showName')}>
              <Switch
                aria-labelledby="pref-show-name"
                checked={preferences.showNameOnLeaderboard}
                onCheckedChange={(checked) => save({ showNameOnLeaderboard: checked })}
              />
            </PreferenceRow>

            <PreferenceRow labelId="pref-weekly" label={t('student.profile.weeklyEmail')}>
              <Switch aria-labelledby="pref-weekly" checked={preferences.weeklyEmail} onCheckedChange={(checked) => save({ weeklyEmail: checked })} />
            </PreferenceRow>
          </ul>
        </Card>
      </section>

      <section aria-labelledby="account-title" className="space-y-2">
        <h2 id="account-title" className="text-base font-bold">
          {t('student.profile.account')}
        </h2>
        <Card className="overflow-hidden">
          <ul className="divide-y">
            <li>
              <Link to={paths.student.payments} className={rowLink}>
                <Receipt aria-hidden="true" />
                <span className="flex-1">{t('student.profile.payments')}</span>
                <ChevronRight aria-hidden="true" />
              </Link>
            </li>
            <li>
              <a href={`mailto:${SUPPORT_EMAIL}`} className={rowLink}>
                <HelpCircle aria-hidden="true" />
                <span className="flex-1">{t('student.profile.help')}</span>
                <ChevronRight aria-hidden="true" />
              </a>
            </li>
            <li>
              <button type="button" onClick={signOut} className={`${rowLink} text-destructive-text`}>
                <LogOut aria-hidden="true" />
                <span className="flex-1">{t('student.profile.logOut')}</span>
              </button>
            </li>
          </ul>
        </Card>
      </section>
    </div>
  );
}

export function ProfilePage() {
  const { t } = useTranslation();
  const query = useProfile();
  useDocumentTitle(t('student.profile.title'));

  return (
    <div className="space-y-4">
      <PageHeader title={t('student.profile.title')} />
      <QueryState query={query} skeleton={<ProfileSkeleton />}>
        {(profile) => <ProfileBody profile={profile} />}
      </QueryState>
    </div>
  );
}
