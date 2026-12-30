import { STORAGE_KEYS } from '@/config/constants';
import { readJson, writeJson } from '@/lib/storage';
import type { Id, PlatformKind, TeacherApplication, User } from '@/types';

/** What the super admin deleted in this browser, and who signed up in it. Kept apart from the stores, so each of them can ask. */
/** An application to teach, with the person it belongs to. */
export interface StoredApplication extends TeacherApplication {
  userId: Id;
}

interface PlatformStore {
  applications: StoredApplication[];
  deleted: Record<string, string>;
  signedUp: User[];
}

export function platformStore(): PlatformStore {
  return { applications: [], deleted: {}, signedUp: [], ...readJson<Partial<PlatformStore>>(STORAGE_KEYS.mockPlatform, {}) };
}

export function savePlatformStore(store: PlatformStore): void {
  writeJson(STORAGE_KEYS.mockPlatform, store);
}

const keyOf = (kind: PlatformKind, id: Id): string => `${kind}:${id}`;

export function deletedAt(kind: PlatformKind, id: Id): string | null {
  return platformStore().deleted[keyOf(kind, id)] ?? null;
}

/** The ids of one kind that are deleted, for a store that filters a long list. */
export function deletedIds(kind: PlatformKind): Set<Id> {
  const prefix = `${kind}:`;
  return new Set(Object.keys(platformStore().deleted).filter((key) => key.startsWith(prefix)).map((key) => key.slice(prefix.length)));
}

export function markDeleted(kind: PlatformKind, id: Id): void {
  const store = platformStore();
  savePlatformStore({ ...store, deleted: { ...store.deleted, [keyOf(kind, id)]: new Date().toISOString() } });
}

export function markRestored(kind: PlatformKind, id: Id): void {
  const store = platformStore();
  const { [keyOf(kind, id)]: _gone, ...deleted } = store.deleted;
  savePlatformStore({ ...store, deleted });
}
