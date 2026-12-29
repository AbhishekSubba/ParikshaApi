import { useEffect, useMemo, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { EditorContent, useEditor, type Editor } from '@tiptap/react';
import StarterKit from '@tiptap/starter-kit';
import Placeholder from '@tiptap/extension-placeholder';
import Subscript from '@tiptap/extension-subscript';
import Superscript from '@tiptap/extension-superscript';
import Underline from '@tiptap/extension-underline';
import { Bold, Italic, List, ListOrdered, Redo2, Sigma, Subscript as SubscriptIcon, Superscript as SuperscriptIcon, Underline as UnderlineIcon, Undo2 } from 'lucide-react';
import 'katex/dist/katex.min.css';
import { cn } from '@/lib/cn';
import { Formula } from './rich-editor/FormulaNode';
import { FormulaDialog } from './rich-editor/FormulaDialog';

export interface RichEditorProps {
  /** HTML in the form the question screens read: p, strong, em, u, sub, sup, ul, ol and formula spans. */
  value: string;
  onChange: (html: string) => void;
  onBlur?: () => void;
  /** The id of the visible label, so that screen readers read it when the editor gets focus. */
  labelledBy?: string;
  ariaLabel?: string;
  describedBy?: string;
  invalid?: boolean;
  disabled?: boolean;
  placeholder?: string;
  /** For example "min-h-40". */
  minHeightClass?: string;
  className?: string;
}

interface ToolbarButtonProps {
  label: string;
  pressed?: boolean;
  disabled?: boolean;
  onClick: () => void;
  children: ReactNode;
}

function ToolbarButton({ label, pressed, disabled, onClick, children }: ToolbarButtonProps) {
  return (
    <button
      type="button"
      title={label}
      aria-label={label}
      aria-pressed={pressed}
      disabled={disabled}
      // Keep the cursor where it was in the text, so the button acts on the selection.
      onMouseDown={(event) => event.preventDefault()}
      onClick={onClick}
      className={cn(
        'inline-flex size-9 items-center justify-center rounded-lg text-foreground transition-colors hover:bg-muted disabled:cursor-not-allowed disabled:opacity-40 [&_svg]:size-4',
        pressed && 'bg-primary-soft text-primary-text',
      )}
    >
      {children}
    </button>
  );
}

function Divider() {
  return <span aria-hidden="true" className="mx-1 h-5 w-px bg-border" />;
}

interface FormulaTarget {
  /** Where the formula is in the text, or null for a new one. */
  position: number | null;
  latex: string;
}

/**
 * The editor for questions, options and solutions. It writes the same simple HTML the exam screens read, and a
 * formula is a single unit made in the formula dialog. There is no table and no inline image: a picture goes in the
 * question's figure field, which always has a description for screen readers.
 */
export function RichEditor({
  value,
  onChange,
  onBlur,
  labelledBy,
  ariaLabel,
  describedBy,
  invalid = false,
  disabled = false,
  placeholder,
  minHeightClass = 'min-h-32',
  className,
}: RichEditorProps) {
  const { t } = useTranslation();
  const [formula, setFormula] = useState<FormulaTarget | null>(null);

  const extensions = useMemo(
    () => [
      StarterKit.configure({ heading: false, blockquote: false, codeBlock: false, horizontalRule: false, strike: false, code: false }),
      Underline,
      Subscript,
      Superscript,
      Placeholder.configure({ placeholder: placeholder ?? '' }),
      Formula.configure({ onEdit: (position, latex) => setFormula({ position, latex }) }),
    ],
    [placeholder],
  );

  const attributes = useMemo(
    () => ({
      role: 'textbox',
      'aria-multiline': 'true',
      ...(labelledBy ? { 'aria-labelledby': labelledBy } : {}),
      ...(ariaLabel ? { 'aria-label': ariaLabel } : {}),
      ...(describedBy ? { 'aria-describedby': describedBy } : {}),
      ...(invalid ? { 'aria-invalid': 'true' } : {}),
      class: cn('rich-editor-content px-3 py-2 text-sm leading-6 outline-none', minHeightClass),
    }),
    [labelledBy, ariaLabel, describedBy, invalid, minHeightClass],
  );

  const editor = useEditor(
    {
      extensions,
      content: value,
      editable: !disabled,
      editorProps: { attributes },
      onUpdate: ({ editor: current }) => onChange(current.isEmpty ? '' : current.getHTML()),
      onBlur: () => onBlur?.(),
    },
    [extensions],
  );

  // A different question was loaded, or the form was reset: show the new text without losing the cursor while typing.
  useEffect(() => {
    if (!editor) return;
    const current = editor.isEmpty ? '' : editor.getHTML();
    if (current !== value) editor.commands.setContent(value, false);
  }, [editor, value]);

  useEffect(() => {
    editor?.setEditable(!disabled);
  }, [editor, disabled]);

  useEffect(() => {
    editor?.setOptions({ editorProps: { attributes } });
  }, [editor, attributes]);

  function openFormula(current: Editor): void {
    if (current.isActive('formula')) {
      setFormula({ position: current.state.selection.from, latex: String(current.getAttributes('formula').latex ?? '') });
    } else {
      setFormula({ position: null, latex: '' });
    }
  }

  function applyFormula(latex: string): void {
    if (!editor || !formula) return;
    const { position } = formula;
    if (position === null) {
      editor.chain().focus().insertContent({ type: 'formula', attrs: { latex } }).run();
    } else {
      editor
        .chain()
        .focus()
        .command(({ tr }) => {
          tr.setNodeMarkup(position, undefined, { latex });
          return true;
        })
        .run();
    }
  }

  return (
    <div className={cn('rich-editor overflow-hidden rounded-xl border bg-card', invalid ? 'border-destructive' : 'border-input', disabled && 'opacity-60', className)}>
      <div role="toolbar" aria-label={t('admin.editor.toolbar')} className="flex flex-wrap items-center gap-0.5 border-b bg-muted px-1.5 py-1">
        <ToolbarButton label={t('admin.editor.bold')} pressed={editor?.isActive('bold') ?? false} disabled={disabled} onClick={() => editor?.chain().focus().toggleBold().run()}>
          <Bold aria-hidden="true" />
        </ToolbarButton>
        <ToolbarButton label={t('admin.editor.italic')} pressed={editor?.isActive('italic') ?? false} disabled={disabled} onClick={() => editor?.chain().focus().toggleItalic().run()}>
          <Italic aria-hidden="true" />
        </ToolbarButton>
        <ToolbarButton label={t('admin.editor.underline')} pressed={editor?.isActive('underline') ?? false} disabled={disabled} onClick={() => editor?.chain().focus().toggleUnderline().run()}>
          <UnderlineIcon aria-hidden="true" />
        </ToolbarButton>
        <Divider />
        <ToolbarButton label={t('admin.editor.superscript')} pressed={editor?.isActive('superscript') ?? false} disabled={disabled} onClick={() => editor?.chain().focus().toggleSuperscript().run()}>
          <SuperscriptIcon aria-hidden="true" />
        </ToolbarButton>
        <ToolbarButton label={t('admin.editor.subscript')} pressed={editor?.isActive('subscript') ?? false} disabled={disabled} onClick={() => editor?.chain().focus().toggleSubscript().run()}>
          <SubscriptIcon aria-hidden="true" />
        </ToolbarButton>
        <ToolbarButton label={t('admin.editor.formula.button')} pressed={editor?.isActive('formula') ?? false} disabled={disabled || !editor} onClick={() => editor && openFormula(editor)}>
          <Sigma aria-hidden="true" />
        </ToolbarButton>
        <Divider />
        <ToolbarButton label={t('admin.editor.bulletList')} pressed={editor?.isActive('bulletList') ?? false} disabled={disabled} onClick={() => editor?.chain().focus().toggleBulletList().run()}>
          <List aria-hidden="true" />
        </ToolbarButton>
        <ToolbarButton label={t('admin.editor.numberedList')} pressed={editor?.isActive('orderedList') ?? false} disabled={disabled} onClick={() => editor?.chain().focus().toggleOrderedList().run()}>
          <ListOrdered aria-hidden="true" />
        </ToolbarButton>
        <Divider />
        <ToolbarButton label={t('admin.editor.undo')} disabled={disabled || !editor?.can().undo()} onClick={() => editor?.chain().focus().undo().run()}>
          <Undo2 aria-hidden="true" />
        </ToolbarButton>
        <ToolbarButton label={t('admin.editor.redo')} disabled={disabled || !editor?.can().redo()} onClick={() => editor?.chain().focus().redo().run()}>
          <Redo2 aria-hidden="true" />
        </ToolbarButton>
      </div>

      <EditorContent editor={editor} />

      <FormulaDialog
        open={formula !== null}
        onOpenChange={(open) => {
          if (!open) setFormula(null);
        }}
        initialLatex={formula?.latex ?? ''}
        onSubmit={applyFormula}
      />
    </div>
  );
}
