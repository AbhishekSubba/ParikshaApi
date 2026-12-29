import { useId, type ReactNode } from 'react';

export interface ResultSectionProps {
  /** The anchor id used by the in-page menu. */
  id: string;
  title: string;
  description?: string;
  children: ReactNode;
}

/** One part of the result page. It can take keyboard focus, so the in-page menu can move the cursor here. */
export function ResultSection({ id, title, description, children }: ResultSectionProps) {
  const headingId = useId();
  return (
    <section id={id} aria-labelledby={headingId} tabIndex={-1} className="scroll-mt-32 space-y-3 focus:outline-none">
      <div>
        <h2 id={headingId} className="text-xl font-bold leading-7">
          {title}
        </h2>
        {description ? <p className="mt-0.5 text-sm text-muted-foreground">{description}</p> : null}
      </div>
      {children}
    </section>
  );
}
