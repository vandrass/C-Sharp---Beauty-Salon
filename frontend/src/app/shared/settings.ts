/** Salon-wide display settings. Become editable salon settings in a later sprint. */
export const SALON_CURRENCY = 'ILS';

/** First day of the working week (0 = Sunday, as in Israel; 1 = Monday in most of Europe). */
export const WEEK_STARTS_ON = 0;

export const DAY_NAMES = [
  'Sunday',
  'Monday',
  'Tuesday',
  'Wednesday',
  'Thursday',
  'Friday',
  'Saturday',
] as const;

export type DayName = (typeof DAY_NAMES)[number];

/** Day names in the salon's week order. */
export const WEEK_DAYS: DayName[] = DAY_NAMES.map((_, i) => DAY_NAMES[(i + WEEK_STARTS_ON) % 7]);
