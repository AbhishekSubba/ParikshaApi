import { z } from 'zod';

/** Every message here is a translation key. The form shows it with t(). */
const price = z.number({ error: 'admin.validation.price' }).min(1, 'admin.validation.price').max(500000, 'admin.validation.priceHigh');
const mrp = z.number({ error: 'admin.validation.mrp' }).min(1, 'admin.validation.mrp').max(500000, 'admin.validation.priceHigh');
const validityMonths = z
  .number({ error: 'admin.validation.validity' })
  .int('admin.validation.validity')
  .min(1, 'admin.validation.validity')
  .max(36, 'admin.validation.validity');

export const pricingSchema = z
  .object({
    price,
    mrp,
    validityMonths,
    freeTestCount: z.number({ error: 'admin.validation.freeTests' }).int('admin.validation.freeTests').min(0, 'admin.validation.freeTests').max(50, 'admin.validation.freeTests'),
  })
  .superRefine((value, ctx) => {
    if (value.mrp < value.price) {
      ctx.addIssue({ code: 'custom', path: ['mrp'], message: 'admin.validation.mrpLow' });
    }
  });

export type PricingForm = z.infer<typeof pricingSchema>;

export const newSeriesSchema = z
  .object({
    name: z.string().trim().min(5, 'admin.validation.seriesName').max(80, 'admin.validation.seriesName'),
    exam: z.enum(['jee-main', 'jee-advanced', 'neet-ug', 'upsc-prelims', 'ssc-cgl', 'bank-po']),
    kind: z.enum(['test-series', 'previous-year']),
    price: z.number({ error: 'admin.validation.price' }).max(500000, 'admin.validation.priceHigh'),
    mrp: z.number({ error: 'admin.validation.mrp' }).max(500000, 'admin.validation.priceHigh'),
    validityMonths,
  })
  .superRefine((value, ctx) => {
    // Previous-year papers are free for everyone, so the price does not matter.
    if (value.kind === 'previous-year') return;
    if (value.price < 1) ctx.addIssue({ code: 'custom', path: ['price'], message: 'admin.validation.price' });
    if (value.mrp < 1) ctx.addIssue({ code: 'custom', path: ['mrp'], message: 'admin.validation.mrp' });
    if (value.mrp < value.price) {
      ctx.addIssue({ code: 'custom', path: ['mrp'], message: 'admin.validation.mrpLow' });
    }
  });

export type NewSeriesForm = z.infer<typeof newSeriesSchema>;

export const seriesEditSchema = z.object({
  name: z.string().trim().min(5, 'admin.validation.seriesName').max(80, 'admin.validation.seriesName'),
  tagline: z.string().trim().min(10, 'admin.validation.tagline').max(140, 'admin.validation.tagline'),
  status: z.enum(['draft', 'published', 'archived']),
});

export type SeriesEditForm = z.infer<typeof seriesEditSchema>;

export const couponSchema = z
  .object({
    code: z
      .string()
      .trim()
      .toUpperCase()
      .regex(/^[A-Z0-9]{4,16}$/, 'admin.validation.couponCode'),
    kind: z.enum(['percent', 'amount']),
    value: z.number({ error: 'admin.validation.couponValue' }).min(1, 'admin.validation.couponValue'),
    /** An empty string means the coupon never ends. */
    endsOn: z.string(),
  })
  .superRefine((value, ctx) => {
    if (value.kind === 'percent' && value.value > 90) {
      ctx.addIssue({ code: 'custom', path: ['value'], message: 'admin.validation.couponPercent' });
    }
  });

export type CouponForm = z.infer<typeof couponSchema>;
