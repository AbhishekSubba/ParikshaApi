/** Whole-number percent saved, for example price 2999 against MRP 4500 gives 33. Zero when there is no discount. */
export function discountPercent(mrp: number, price: number): number {
  if (mrp <= 0 || price >= mrp) return 0;
  return Math.round(((mrp - price) / mrp) * 100);
}
