import { LOCALE, TIME_ZONE } from '@/config/constants';

const inr = new Intl.NumberFormat(LOCALE, { style: 'currency', currency: 'INR', maximumFractionDigits: 0 });
const num = new Intl.NumberFormat(LOCALE);

/** 110000 becomes "₹1,10,000". */
export function formatINR(amount: number): string {
  return inr.format(amount);
}

/** Short form for dashboards: 684300 becomes "₹6.84 L", 12500000 becomes "₹1.25 Cr". */
export function formatCompactINR(amount: number): string {
  const abs = Math.abs(amount);
  if (abs >= 10_000_000) return `₹${trim(amount / 10_000_000)} Cr`;
  if (abs >= 100_000) return `₹${trim(amount / 100_000)} L`;
  return formatINR(amount);
}

function trim(value: number): string {
  return value.toFixed(2).replace(/\.?0+$/, '');
}

/** 18452 becomes "18,452". */
export function formatNumber(value: number): string {
  return num.format(value);
}

export function formatPercent(value: number, digits = 0): string {
  return `${value.toFixed(digits)}%`;
}

function toDate(input: string | Date): Date {
  return input instanceof Date ? input : new Date(input);
}

/** "6 Dec 2026" */
export function formatDate(input: string | Date): string {
  return new Intl.DateTimeFormat(LOCALE, { day: 'numeric', month: 'short', year: 'numeric', timeZone: TIME_ZONE }).format(toDate(input));
}

/** "Sun 6 Dec, 9:00 am" */
export function formatDateTime(input: string | Date): string {
  const d = toDate(input);
  const day = new Intl.DateTimeFormat(LOCALE, { weekday: 'short', day: 'numeric', month: 'short', timeZone: TIME_ZONE }).format(d);
  const time = new Intl.DateTimeFormat(LOCALE, { hour: 'numeric', minute: '2-digit', hour12: true, timeZone: TIME_ZONE }).format(d);
  return `${day.replace(',', '')}, ${time.toLowerCase()}`;
}

/** "Sun 6 Dec" */
export function formatDay(input: string | Date): string {
  return new Intl.DateTimeFormat(LOCALE, { weekday: 'short', day: 'numeric', month: 'short', timeZone: TIME_ZONE }).format(toDate(input)).replace(',', '');
}

/** "12:41 am" in Indian time. */
export function formatTime(input: string | Date): string {
  return new Intl.DateTimeFormat(LOCALE, { hour: 'numeric', minute: '2-digit', hour12: true, timeZone: TIME_ZONE }).format(toDate(input));
}

/** Marks with a real minus sign: 4 becomes "+4", -0.67 becomes "−0.67". */
export function formatMarks(marks: number): string {
  const rounded = Math.round(Math.abs(marks) * 100) / 100;
  if (marks > 0) return `+${rounded}`;
  if (marks < 0) return `−${rounded}`;
  return '0';
}

/** 9660 seconds becomes "2 h 41 m". */
export function formatDuration(totalSeconds: number): string {
  const safe = Math.max(0, Math.round(totalSeconds));
  const h = Math.floor(safe / 3600);
  const m = Math.floor((safe % 3600) / 60);
  if (h === 0) return `${m} m`;
  return `${h} h ${m} m`;
}

/** 9678 seconds becomes "02:41:18". Used by the exam timer. */
export function formatClock(totalSeconds: number): string {
  const safe = Math.max(0, Math.floor(totalSeconds));
  const h = Math.floor(safe / 3600);
  const m = Math.floor((safe % 3600) / 60);
  const s = safe % 60;
  return [h, m, s].map((n) => String(n).padStart(2, '0')).join(':');
}

/** "Aarav Sharma" becomes "AS". */
export function initials(name: string): string {
  return name
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((part) => part.charAt(0).toUpperCase())
    .join('');
}

/** Hides the middle of a phone number: "9876543210" becomes "98•••• 3210". */
export function maskPhone(phone: string): string {
  const digits = phone.replace(/\D/g, '').slice(-10);
  if (digits.length < 10) return phone;
  return `${digits.slice(0, 2)}•••• ${digits.slice(6)}`;
}

/** 93.04 becomes "93.04" and 90 becomes "90.00". Percentiles always show two decimals. */
export function formatPercentile(value: number): string {
  return value.toFixed(2);
}

/** 305_000_000 ms becomes "3d 14h 42m". Shows only the units that matter, and "0m" at the end. */
export function formatCountdown(milliseconds: number): string {
  const totalMinutes = Math.max(0, Math.floor(milliseconds / 60_000));
  const days = Math.floor(totalMinutes / 1440);
  const hours = Math.floor((totalMinutes % 1440) / 60);
  const minutes = totalMinutes % 60;
  if (days > 0) return `${days}d ${hours}h ${minutes}m`;
  if (hours > 0) return `${hours}h ${minutes}m`;
  return `${minutes}m`;
}

/** 72 seconds becomes "1m 12s" and 45 seconds becomes "45s". Used for the time spent on one question. */
export function formatMinSec(totalSeconds: number): string {
  const safe = Math.max(0, Math.round(totalSeconds));
  const m = Math.floor(safe / 60);
  const s = safe % 60;
  if (m === 0) return `${s}s`;
  return `${m}m ${String(s).padStart(2, '0')}s`;
}
