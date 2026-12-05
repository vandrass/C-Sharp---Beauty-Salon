import { Dictionary, PluralForms } from '../translate';
import { en } from './en';
import { he } from './he';
import { ru } from './ru';

/** Leaves as [dotted key, value]; a plural (object of plural categories) is one leaf. */
function leaves(dict: Dictionary, prefix = ''): [string, string | PluralForms][] {
  return Object.entries(dict).flatMap(([k, v]) =>
    typeof v === 'string' || 'other' in v
      ? [[prefix + k, v as string | PluralForms] as [string, string | PluralForms]]
      : leaves(v as Dictionary, `${prefix}${k}.`),
  );
}

const placeholders = (s: string) => [...s.matchAll(/\{(\w+)\}/g)].map((m) => m[1]).sort();
const text = (v: string | PluralForms) => (typeof v === 'string' ? v : v.other);

describe('translations (ADR 0013)', () => {
  const english = new Map(leaves(en));

  for (const [lang, dict, categories] of [
    ['he', he, ['one', 'two', 'other']],
    ['ru', ru, ['one', 'few', 'many', 'other']],
  ] as const) {
    const translated = new Map(leaves(dict as Dictionary));

    it(`${lang} has every English key and no empty text`, () => {
      expect([...translated.keys()].sort()).toEqual([...english.keys()].sort());
      const empty = [...translated].filter(([, v]) => text(v).trim() === '').map(([k]) => k);
      expect(empty).toEqual([]);
    });

    it(`${lang} plurals have the forms the language needs`, () => {
      const missing = [...translated]
        .filter(([, v]) => typeof v !== 'string')
        .flatMap(([k, v]) =>
          categories.filter((c) => !(c in (v as PluralForms))).map((c) => `${k}.${c}`),
        );
      expect(missing).toEqual([]);
    });

    it(`${lang} keeps the placeholders of the English text`, () => {
      // Hebrew "one"/"two" forms may spell the number out, so compare the `other` form.
      const wrong = [...english]
        .filter(
          ([k, v]) =>
            placeholders(text(v)).join() !== placeholders(text(translated.get(k)!)).join(),
        )
        .map(([k]) => k);
      expect(wrong).toEqual([]);
    });
  }
});
