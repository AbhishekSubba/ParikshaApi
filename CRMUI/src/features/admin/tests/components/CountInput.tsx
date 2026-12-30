import { useEffect, useState } from 'react';
import { Input } from '@/components/ui/input';

const MAX = 200;

export interface CountInputProps {
  label: string;
  value: number;
  /** The smallest number allowed: the questions that are in the section already. */
  min: number;
  onChange: (count: number) => void;
}

/** A whole number that counts as soon as it is allowed. While someone is half way through typing, the last good number stays in force. */
export function CountInput({ label, value, min, onChange }: CountInputProps) {
  const [text, setText] = useState(String(value));
  const least = Math.max(1, min);
  useEffect(() => setText(String(value)), [value]);

  return (
    <Input
      type="number"
      inputMode="numeric"
      min={least}
      max={MAX}
      className="w-24"
      aria-label={label}
      value={text}
      onChange={(event) => {
        setText(event.target.value);
        const next = Number(event.target.value);
        if (Number.isInteger(next) && next >= least && next <= MAX) onChange(next);
      }}
      onBlur={() => setText(String(value))}
    />
  );
}
