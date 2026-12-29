import type { Bookmark } from '@/types';
import { initialBookmarks } from './student';

/**
 * The demo keeps bookmarks in memory, so a removed or added one stays until the page is reloaded.
 * The Bookmarks screen and the result review both read and change this one list.
 */
let store: Bookmark[] = [...initialBookmarks];

export function bookmarksNow(): Bookmark[] {
  return store;
}

/** The same question is never saved twice. */
export function addBookmarkToStore(bookmark: Bookmark): Bookmark {
  const existing = store.find((item) => item.questionId === bookmark.questionId);
  if (existing) return existing;
  store = [bookmark, ...store];
  return bookmark;
}

export function removeBookmarkFromStore(id: string): void {
  store = store.filter((bookmark) => bookmark.id !== id);
}
