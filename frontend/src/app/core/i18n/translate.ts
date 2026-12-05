/**
 * Message lookup with {placeholders} and plurals (ADR 0013).
 * A plural message is an object of Intl.PluralRules categories, e.g. { one: '1 visit', few: '{count} визита',
 * many: '{count} визитов', other: '{count} visits' }; `count` picks the form.
 */
export type PluralForms = { other: string } & Partial<
  Record<'zero' | 'one' | 'two' | 'few' | 'many', string>
>;

export interface Dictionary {
  [key: string]: string | PluralForms | Dictionary;
}

/** Same keys as the English dictionary, any strings: lets TypeScript catch missing translations. */
export type Translation<T> = {
  [K in keyof T]: T[K] extends string
    ? string
    : T[K] extends PluralForms
      ? PluralForms
      : Translation<T[K]>;
};

/** "portal.book.title" style keys; a plural message is one key (its forms are chosen by `count`). */
export type MessageKey<T, P extends string = ''> = {
  [K in keyof T & string]: T[K] extends string | PluralForms
    ? `${P}${K}`
    : MessageKey<T[K], `${P}${K}.`>;
}[keyof T & string];

export type Params = Record<string, string | number | null | undefined>;

export function lookup(dict: Dictionary, key: string): string | PluralForms | undefined {
  let node: string | PluralForms | Dictionary | undefined = dict;
  for (const part of key.split('.')) {
    if (node === undefined || typeof node === 'string') return undefined;
    node = (node as Dictionary)[part];
  }
  return node as string | PluralForms | undefined;
}

export function format(
  message: string | PluralForms | undefined,
  params: Params | undefined,
  locale: string,
  fallback: string,
): string {
  if (message === undefined) return fallback;
  let text: string;
  if (typeof message === 'string') {
    text = message;
  } else {
    const count = Number(params?.['count'] ?? 0);
    const category = new Intl.PluralRules(locale).select(count) as keyof PluralForms;
    text = message[category] ?? message.other;
  }
  return params
    ? text.replace(/\{(\w+)\}/g, (match, name: string) => (params[name] ?? match).toString())
    : text;
}
