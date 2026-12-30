import type { TestBlocker } from '@/lib/testRules';

export interface BlockerMessage {
  /** A translation key. */
  key: string;
  values: Record<string, string | number>;
}

/** The sentence for something that stops a test from being sent for checking, as a translation key with its numbers and names. */
export function blockerMessage(blocker: TestBlocker): BlockerMessage {
  switch (blocker.code) {
    case 'name':
      return { key: 'admin.tests.blocker.name', values: {} };
    case 'series':
      return { key: 'admin.tests.blocker.series', values: {} };
    case 'no-sections':
      return { key: 'admin.tests.blocker.noSections', values: {} };
    case 'duration':
      return { key: 'admin.tests.blocker.duration', values: {} };
    case 'language':
      return { key: 'admin.tests.blocker.language', values: {} };
    case 'section-time':
      return { key: 'admin.tests.blocker.sectionTime', values: { section: blocker.sectionName } };
    case 'questions': {
      const only = blocker.sections.length === 1 ? blocker.sections[0] : undefined;
      return only
        ? { key: 'admin.tests.blocker.questionsOne', values: { count: blocker.missing, section: only.name } }
        : { key: 'admin.tests.blocker.questionsMany', values: { count: blocker.missing } };
    }
  }
}
