import { TIME_ZONE } from '@/config/constants';

const IST_OFFSET_MINUTES = 330;

/** Building a formatter is slow, and the mocks call istAt thousands of times. Build it once. */
const dayFormatter = new Intl.DateTimeFormat('en-CA', { timeZone: TIME_ZONE, year: 'numeric', month: '2-digit', day: '2-digit' });

/**
 * An ISO timestamp for a clock time in India, counted from today.
 * istAt(3, 14) is "three days from now at 2:00 pm IST". Mock dates stay in the near future
 * however late the demo is opened.
 */
export function istAt(daysFromToday: number, hour: number, minute = 0): string {
  const today = dayFormatter.format(new Date());
  const [yearText = '1970', monthText = '1', dayText = '1'] = today.split('-');
  const utcMillis = Date.UTC(Number(yearText), Number(monthText) - 1, Number(dayText) + daysFromToday, hour, minute) - IST_OFFSET_MINUTES * 60_000;
  return new Date(utcMillis).toISOString();
}
