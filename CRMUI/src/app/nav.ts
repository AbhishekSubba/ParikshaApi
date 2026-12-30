import {
  ArchiveRestore,
  BarChart3,
  Bookmark,
  CalendarClock,
  ClipboardList,
  FileQuestion,
  Globe,
  Home,
  IndianRupee,
  Layers,
  LayoutDashboard,
  MessageCircle,
  ScrollText,
  Tag,
  Trophy,
  User as UserIcon,
  UserCog,
  UserPlus,
  Users,
  type LucideIcon,
} from 'lucide-react';
import { adminRoles, rolesWith, testMakerRoles } from '@/lib/permissions';
import type { Role } from '@/types';
import { paths } from './paths';

export interface NavItem {
  id: string;
  /** Key in the "nav" group of the i18n files. */
  labelKey: string;
  to: string;
  icon: LucideIcon;
  /** Roles that can see this item. */
  roles: readonly Role[];
  /** Highlight only on an exact match. Needed for "/app" and "/admin", which are parents of other routes. */
  end?: boolean;
}

export interface NavSection {
  id: string;
  labelKey: string;
  items: NavItem[];
}

/** The five tabs of the student app. They sit at the bottom on phones and at the top on desktop. */
export const studentNav: NavItem[] = [
  { id: 'home', labelKey: 'nav.home', to: paths.student.dashboard, icon: Home, roles: ['student'], end: true },
  { id: 'tests', labelKey: 'nav.tests', to: paths.student.mySeries, icon: ClipboardList, roles: ['student'] },
  { id: 'rank', labelKey: 'nav.rank', to: paths.student.leaderboard, icon: Trophy, roles: ['student'] },
  { id: 'saved', labelKey: 'nav.saved', to: paths.student.bookmarks, icon: Bookmark, roles: ['student'] },
  { id: 'profile', labelKey: 'nav.profile', to: paths.student.profile, icon: UserIcon, roles: ['student'] },
];

/** The sidebar of the staff app. Each person sees only the items their role allows. */
export const staffNav: NavSection[] = [
  {
    id: 'platform',
    labelKey: 'nav.platform',
    items: [
      { id: 'overview', labelKey: 'nav.overview', to: paths.platform.overview, icon: Globe, roles: ['superadmin'], end: true },
      { id: 'manage', labelKey: 'nav.manageAll', to: paths.platform.manage, icon: ArchiveRestore, roles: ['superadmin'] },
      { id: 'audit', labelKey: 'nav.audit', to: paths.platform.audit, icon: ScrollText, roles: adminRoles },
    ],
  },
  {
    id: 'admin',
    labelKey: 'nav.admin',
    items: [
      { id: 'dashboard', labelKey: 'nav.dashboard', to: paths.admin.dashboard, icon: LayoutDashboard, roles: testMakerRoles, end: true },
      { id: 'questions', labelKey: 'nav.questionBank', to: paths.admin.questions, icon: FileQuestion, roles: testMakerRoles },
      { id: 'tests', labelKey: 'nav.testsAdmin', to: paths.admin.tests, icon: ClipboardList, roles: testMakerRoles },
      { id: 'series', labelKey: 'nav.seriesAndPricing', to: paths.admin.series, icon: Tag, roles: adminRoles },
      { id: 'students', labelKey: 'nav.students', to: paths.admin.students, icon: Users, roles: adminRoles },
      { id: 'batches', labelKey: 'nav.batches', to: paths.admin.batches, icon: Layers, roles: testMakerRoles },
      { id: 'analytics', labelKey: 'nav.analytics', to: paths.admin.analytics, icon: BarChart3, roles: testMakerRoles },
    ],
  },
  {
    id: 'crm',
    labelKey: 'nav.crm',
    items: [
      { id: 'leads', labelKey: 'nav.leads', to: paths.crm.leads, icon: UserPlus, roles: rolesWith('view-leads') },
      { id: 'followUps', labelKey: 'nav.followUps', to: paths.crm.followUps, icon: CalendarClock, roles: rolesWith('view-leads') },
      { id: 'fees', labelKey: 'nav.fees', to: paths.crm.fees, icon: IndianRupee, roles: rolesWith('collect-fees', 'see-revenue') },
      { id: 'whatsapp', labelKey: 'nav.whatsapp', to: paths.crm.whatsapp, icon: MessageCircle, roles: rolesWith('send-whatsapp') },
      { id: 'staff', labelKey: 'nav.staff', to: paths.crm.staff, icon: UserCog, roles: rolesWith('manage-staff') },
    ],
  },
];

/** The sidebar for one role. Sections with no visible items are dropped. */
export function staffNavFor(role: Role): NavSection[] {
  return staffNav
    .map((section) => ({ ...section, items: section.items.filter((item) => item.roles.includes(role)) }))
    .filter((section) => section.items.length > 0);
}
