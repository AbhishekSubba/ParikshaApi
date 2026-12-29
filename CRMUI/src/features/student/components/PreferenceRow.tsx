import type { ReactNode } from 'react';

export interface PreferenceRowProps {
  /** The id of the label element. Give the control `aria-labelledby` with this id. */
  labelId: string;
  label: string;
  children: ReactNode;
}

/** One line of the preferences card: the label on the left and its control on the right. */
export function PreferenceRow({ labelId, label, children }: PreferenceRowProps) {
  return (
    <li className="flex min-h-14 flex-wrap items-center justify-between gap-x-4 gap-y-2 px-4 py-2.5 sm:px-5">
      <span id={labelId} className="text-sm font-semibold">
        {label}
      </span>
      {children}
    </li>
  );
}
