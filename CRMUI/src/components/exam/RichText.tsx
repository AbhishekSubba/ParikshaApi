import { useMemo } from 'react';
import katex from 'katex';
import 'katex/dist/katex.min.css';
import { cn } from '@/lib/cn';
import { toSafeHtml } from '@/lib/richText';
import type { RichText as RichTextValue } from '@/types';

function renderMath(latex: string): string {
  return katex.renderToString(latex, { throwOnError: false, output: 'htmlAndMathml' });
}

export interface RichTextProps {
  value: RichTextValue;
  /** "span" keeps the text on one line with its label, for example inside an option. */
  as?: 'div' | 'span';
  className?: string;
}

/** Question text with typeset maths. The HTML is cleaned first, so only simple formatting gets through. */
export function RichText({ value, as: Tag = 'div', className }: RichTextProps) {
  const safe = useMemo(() => toSafeHtml(value.html, renderMath), [value.html]);
  return <Tag className={cn('[&_p+p]:mt-2 [&_ul]:list-disc [&_ul]:pl-5', className)} dangerouslySetInnerHTML={{ __html: safe }} />;
}
