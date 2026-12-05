import { format, lookup } from './translate';
import { preferredLang } from './languages';

describe('translate', () => {
  const dict = {
    a: { b: 'Hello {name}' },
    visits: { one: '{count} visit', other: '{count} visits' },
    ru: {
      one: '{count} визит',
      few: '{count} визита',
      many: '{count} визитов',
      other: '{count} визита',
    },
  };

  it('finds nested keys and fills placeholders', () => {
    expect(format(lookup(dict, 'a.b'), { name: 'Noa' }, 'en-US', 'x')).toBe('Hello Noa');
    expect(format(lookup(dict, 'a.missing'), undefined, 'en-US', 'fallback')).toBe('fallback');
  });

  it('picks plural forms per language rules', () => {
    expect(format(lookup(dict, 'visits'), { count: 1 }, 'en-US', '')).toBe('1 visit');
    expect(format(lookup(dict, 'visits'), { count: 5 }, 'en-US', '')).toBe('5 visits');
    expect(format(lookup(dict, 'ru'), { count: 2 }, 'ru', '')).toBe('2 визита');
    expect(format(lookup(dict, 'ru'), { count: 5 }, 'ru', '')).toBe('5 визитов');
    expect(format(lookup(dict, 'ru'), { count: 21 }, 'ru', '')).toBe('21 визит');
  });

  it('chooses the saved language, then the browser language, then English', () => {
    expect(preferredLang('ru', ['he-IL'])).toBe('ru');
    expect(preferredLang(null, ['de-DE', 'he-IL'])).toBe('he');
    expect(preferredLang(null, ['iw'])).toBe('he');
    expect(preferredLang('xx', ['fr'])).toBe('en');
  });
});
