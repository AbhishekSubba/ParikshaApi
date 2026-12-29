import { useMemo, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Bookmark as BookmarkIcon, Search, SearchX } from 'lucide-react';
import { toast } from 'sonner';
import { errorMessage } from '@/api/errors';
import { ConfirmDialog } from '@/components/common/ConfirmDialog';
import { EmptyState } from '@/components/common/EmptyState';
import { FilterChips, type FilterOption } from '@/components/common/FilterChips';
import { PageHeader } from '@/components/common/PageHeader';
import { QueryState } from '@/components/common/QueryState';
import { Button } from '@/components/ui/button';
import { Card } from '@/components/ui/card';
import { Input } from '@/components/ui/input';
import { Label } from '@/components/ui/label';
import { Skeleton } from '@/components/ui/skeleton';
import { useDebouncedValue } from '@/hooks/useDebouncedValue';
import { useDocumentTitle } from '@/hooks/useDocumentTitle';
import type { Bookmark } from '@/types';
import { BookmarkCard } from './components/BookmarkCard';
import { SolutionDialog } from './components/SolutionDialog';
import { useBookmarks, useRemoveBookmark } from './queries';

const ALL = 'all';

function ListSkeleton() {
  return (
    <div aria-hidden="true" className="space-y-3">
      {Array.from({ length: 3 }, (_, index) => (
        <Skeleton key={index} className="h-36 rounded-2xl" />
      ))}
    </div>
  );
}

function BookmarksBody({ bookmarks }: { bookmarks: Bookmark[] }) {
  const { t } = useTranslation();
  const [search, setSearch] = useState('');
  const [subject, setSubject] = useState<string>(ALL);
  const [viewing, setViewing] = useState<Bookmark | null>(null);
  const [removing, setRemoving] = useState<Bookmark | null>(null);
  const remove = useRemoveBookmark();
  const debouncedSearch = useDebouncedValue(search, 200);

  const subjects = useMemo(() => Array.from(new Set(bookmarks.map((bookmark) => bookmark.subject))), [bookmarks]);
  const options: FilterOption<string>[] = [{ value: ALL, label: t('student.bookmarks.allSubjects') }, ...subjects.map((name) => ({ value: name, label: name }))];

  // If the chosen subject has no saved question left (the last one was removed), fall back to All.
  const activeSubject = subject === ALL || subjects.includes(subject) ? subject : ALL;

  const visible = useMemo(() => {
    const needle = debouncedSearch.trim().toLowerCase();
    return bookmarks.filter((bookmark) => {
      if (activeSubject !== ALL && bookmark.subject !== activeSubject) return false;
      if (!needle) return true;
      return [bookmark.stemPreview, bookmark.topic, bookmark.source].some((text) => text.toLowerCase().includes(needle));
    });
  }, [bookmarks, activeSubject, debouncedSearch]);

  async function confirmRemove(): Promise<void> {
    if (!removing) return;
    try {
      await remove.mutateAsync(removing.id);
      toast.success(t('student.bookmarks.removed'));
    } catch (error) {
      toast.error(errorMessage(error));
      // Throwing keeps the dialog open, so the person can try again.
      throw error;
    }
  }

  function clearFilters(): void {
    setSearch('');
    setSubject(ALL);
  }

  return (
    <div className="space-y-4">
      <div className="space-y-1.5">
        <Label htmlFor="bookmark-search">{t('student.bookmarks.search')}</Label>
        <div className="relative">
          <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" aria-hidden="true" />
          <Input id="bookmark-search" type="search" className="pl-9" value={search} onChange={(event) => setSearch(event.target.value)} />
        </div>
      </div>

      <FilterChips label={t('student.bookmarks.filterLabel')} options={options} value={activeSubject} onChange={setSubject} />

      {visible.length === 0 ? (
        <Card>
          <EmptyState
            icon={<SearchX />}
            title={t('student.bookmarks.noMatchTitle')}
            description={t('student.bookmarks.noMatchText')}
            action={
              <Button variant="secondary" onClick={clearFilters}>
                {t('student.bookmarks.clear')}
              </Button>
            }
          />
        </Card>
      ) : (
        <ul className="space-y-3">
          {visible.map((bookmark) => (
            <li key={bookmark.id}>
              <BookmarkCard bookmark={bookmark} onViewSolution={setViewing} onRemove={setRemoving} />
            </li>
          ))}
        </ul>
      )}

      <SolutionDialog bookmark={viewing} onClose={() => setViewing(null)} />
      <ConfirmDialog
        open={removing !== null}
        onOpenChange={(open) => (open ? undefined : setRemoving(null))}
        tone="destructive"
        title={t('student.bookmarks.removeTitle')}
        description={t('student.bookmarks.removeText')}
        confirmLabel={t('student.bookmarks.removeConfirm')}
        onConfirm={confirmRemove}
      />
    </div>
  );
}

export function BookmarksPage() {
  const { t } = useTranslation();
  const query = useBookmarks();
  useDocumentTitle(t('student.bookmarks.title'));

  return (
    <div className="space-y-4">
      <PageHeader
        title={t('student.bookmarks.title')}
        description={query.data ? t('student.bookmarks.count', { count: query.data.length }) : undefined}
      />
      <QueryState
        query={query}
        skeleton={<ListSkeleton />}
        isEmpty={(items) => items.length === 0}
        empty={
          <Card>
            <EmptyState icon={<BookmarkIcon />} title={t('student.bookmarks.emptyTitle')} description={t('student.bookmarks.emptyText')} />
          </Card>
        }
      >
        {(items) => <BookmarksBody bookmarks={items} />}
      </QueryState>
    </div>
  );
}
