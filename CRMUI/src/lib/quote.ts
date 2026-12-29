import type { IsoDate, QuoteInstalment } from '@/types';

/** The fee after the scholarship, in whole rupees. */
export function payableFee(courseFee: number, scholarshipPercent: number): number {
  return Math.round((courseFee * (100 - scholarshipPercent)) / 100);
}

/** 14 Dec 2026 plus one month is 15 Jan 2027: the instalments fall on the 15th. */
function fifteenthAfter(today: IsoDate, monthsAhead: number): IsoDate {
  const [yearText = '1970', monthText = '1'] = today.split('-');
  const date = new Date(Date.UTC(Number(yearText), Number(monthText) - 1 + monthsAhead, 15));
  return date.toISOString().slice(0, 10);
}

/**
 * The payments a family makes. The first is paid at admission. The rest are equal parts, rounded to ₹100,
 * on the 15th of each following month. The last one takes the rounding, so the parts always add up to the fee.
 */
export function quoteSchedule(payable: number, admissionPayment: number, instalmentCount: number, today: IsoDate): QuoteInstalment[] {
  if (instalmentCount <= 1) return [{ no: 1, amount: payable, dueOn: null }];
  const first = Math.min(admissionPayment, payable);
  const rest = payable - first;
  const parts = instalmentCount - 1;
  const each = Math.round(rest / parts / 100) * 100;
  const schedule: QuoteInstalment[] = [{ no: 1, amount: first, dueOn: null }];
  let left = rest;
  for (let n = 1; n <= parts; n += 1) {
    const amount = n === parts ? left : each;
    schedule.push({ no: n + 1, amount, dueOn: fifteenthAfter(today, n) });
    left -= amount;
  }
  return schedule;
}
