import { useRef, useState, type DragEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Select } from '@/components/ui/select';
import { cn } from '@/lib/cn';

export interface KanbanColumn<T> {
  id: string;
  title: string;
  /** A short line on the right of the column heading, for example the total fee in the column. */
  summary?: string;
  items: T[];
}

export interface KanbanCardControls {
  columnId: string;
  /** True while someone is dragging this card. */
  dragging: boolean;
  /** Moves the card to another column. This is the way to move a card with the keyboard or on a phone. */
  moveTo: (columnId: string) => void;
  /** Every column the card can go to, including the one it is in. */
  targets: { id: string; title: string }[];
}

export interface KanbanBoardProps<T> {
  /** Names the board for screen readers, for example "Leads by stage". */
  label: string;
  columns: KanbanColumn<T>[];
  getId: (item: T) => string;
  renderCard: (item: T, controls: KanbanCardControls) => ReactNode;
  /** Called when a card is dropped in another column, or moved with the move control. */
  onMove: (item: T, fromColumnId: string, toColumnId: string) => void;
  /** Cards that must stay where they are. They cannot be dragged and are offered no move control. */
  isLocked?: (item: T, columnId: string) => boolean;
  /** Columns cards may not be dropped into. */
  isColumnClosed?: (columnId: string, item: T) => boolean;
  /** Said under a column that has no cards. */
  emptyText: string;
  /** What a screen reader hears after a move, for example "Rohan Mehta moved to Contacted". */
  announce: (item: T, column: { id: string; title: string }) => string;
}

interface DragState<T> {
  item: T;
  from: string;
}

/**
 * Columns of cards that can be dragged from one column to another.
 *
 * A mouse drags. A keyboard or a phone cannot, so every card is given `moveTo` and the list of targets:
 * put a `KanbanMove` in the card and the same move is one select away.
 */
export function KanbanBoard<T>({ label, columns, getId, renderCard, onMove, isLocked, isColumnClosed, emptyText, announce }: KanbanBoardProps<T>) {
  const { t } = useTranslation();
  const drag = useRef<DragState<T> | null>(null);
  const [draggingId, setDraggingId] = useState<string | null>(null);
  const [overColumn, setOverColumn] = useState<string | null>(null);
  const [message, setMessage] = useState('');

  const targets = columns.map((column) => ({ id: column.id, title: column.title }));

  function move(item: T, from: string, to: string): void {
    if (from === to) return;
    onMove(item, from, to);
    const column = targets.find((target) => target.id === to);
    if (column) setMessage(announce(item, column));
  }

  function canDropOn(columnId: string): boolean {
    const current = drag.current;
    if (!current || current.from === columnId) return false;
    return !isColumnClosed?.(columnId, current.item);
  }

  function onDragStart(event: DragEvent<HTMLLIElement>, item: T, columnId: string): void {
    drag.current = { item, from: columnId };
    setDraggingId(getId(item));
    event.dataTransfer.effectAllowed = 'move';
    // Firefox only starts a drag when something is set.
    event.dataTransfer.setData('text/plain', getId(item));
  }

  function onDragEnd(): void {
    drag.current = null;
    setDraggingId(null);
    setOverColumn(null);
  }

  function onDragOver(event: DragEvent<HTMLElement>, columnId: string): void {
    if (!canDropOn(columnId)) return;
    event.preventDefault();
    event.dataTransfer.dropEffect = 'move';
    if (overColumn !== columnId) setOverColumn(columnId);
  }

  function onDrop(event: DragEvent<HTMLElement>, columnId: string): void {
    const current = drag.current;
    if (!current || !canDropOn(columnId)) return;
    event.preventDefault();
    const { item, from } = current;
    onDragEnd();
    move(item, from, columnId);
  }

  return (
    <>
      <div
        role="region"
        aria-label={label}
        // The board is wider than most screens. Making it focusable lets a keyboard scroll it.
        tabIndex={0}
        className="flex items-start gap-3.5 overflow-x-auto pb-3 focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-ring"
      >
        {columns.map((column) => (
          <section
            key={column.id}
            aria-label={t('common.kanban.columnLabel', { title: column.title, count: column.items.length })}
            onDragOver={(event) => onDragOver(event, column.id)}
            onDragLeave={(event) => {
              // Only when the pointer leaves the column itself, not when it moves over a card inside it.
              if (!event.currentTarget.contains(event.relatedTarget as Node | null)) setOverColumn((current) => (current === column.id ? null : current));
            }}
            onDrop={(event) => onDrop(event, column.id)}
            className={cn(
              'flex w-[17rem] flex-none flex-col gap-2.5 rounded-2xl bg-muted p-2.5 transition-shadow',
              overColumn === column.id && 'ring-2 ring-primary',
            )}
          >
            <header className="flex items-center gap-2 px-1 pt-0.5">
              <h3 className="text-sm font-bold">{column.title}</h3>
              <span className="tabular rounded-full border bg-card px-2 text-xs font-bold">{column.items.length}</span>
              {column.summary ? <span className="tabular ml-auto text-xs text-muted-foreground">{column.summary}</span> : null}
            </header>

            {column.items.length === 0 ? (
              <p className="rounded-xl border border-dashed border-input px-3 py-6 text-center text-xs text-muted-foreground">{emptyText}</p>
            ) : (
              <ul className="flex flex-col gap-2.5">
                {column.items.map((item) => {
                  const id = getId(item);
                  const locked = isLocked?.(item, column.id) ?? false;
                  return (
                    <li
                      key={id}
                      draggable={!locked}
                      onDragStart={locked ? undefined : (event) => onDragStart(event, item, column.id)}
                      onDragEnd={onDragEnd}
                      className={cn(!locked && 'cursor-grab active:cursor-grabbing', draggingId === id && 'opacity-50')}
                    >
                      {renderCard(item, {
                        columnId: column.id,
                        dragging: draggingId === id,
                        moveTo: (columnId) => move(item, column.id, columnId),
                        targets: locked ? [] : targets.filter((target) => target.id === column.id || !isColumnClosed?.(target.id, item)),
                      })}
                    </li>
                  );
                })}
              </ul>
            )}
          </section>
        ))}
      </div>
      <p role="status" aria-live="polite" className="sr-only">
        {message}
      </p>
    </>
  );
}

export interface KanbanMoveProps {
  /** For example "Move Rohan Mehta to another stage". */
  label: string;
  controls: KanbanCardControls;
  className?: string;
}

/**
 * The keyboard and phone way to move a card. It is hidden from the eye until it has focus, or on a touch screen
 * where nothing can be dragged, so cards stay clean for people with a mouse.
 */
export function KanbanMove({ label, controls, className }: KanbanMoveProps) {
  if (controls.targets.length <= 1) return null;
  return (
    <div className={cn('sr-only focus-within:not-sr-only [@media(hover:none)]:not-sr-only', className)}>
      <Select
        aria-label={label}
        value={controls.columnId}
        onChange={(event) => controls.moveTo(event.target.value)}
        className="min-h-9 py-1 text-xs"
      >
        {controls.targets.map((target) => (
          <option key={target.id} value={target.id}>
            {target.title}
          </option>
        ))}
      </Select>
    </div>
  );
}
