/** UI languages (backlog E9-5, ADR 0013). English is the default and the source of every message. */
export type Lang = 'en' | 'he' | 'ru';

export interface LanguageInfo {
  code: Lang;
  /** Name in its own language, as shown in the language menu. */
  nativeName: string;
  dir: 'ltr' | 'rtl';
  /** Angular locale id for dates, numbers and currency. */
  locale: string;
}

export const LANGUAGES: readonly LanguageInfo[] = [
  { code: 'en', nativeName: 'English', dir: 'ltr', locale: 'en-US' },
  { code: 'he', nativeName: 'עברית', dir: 'rtl', locale: 'he' },
  { code: 'ru', nativeName: 'Русский', dir: 'ltr', locale: 'ru' },
];

const STORAGE_KEY = 'lang';

export function languageInfo(code: Lang): LanguageInfo {
  return LANGUAGES.find((l) => l.code === code) ?? LANGUAGES[0];
}

/** The saved choice, else the browser's preferred language if we have it, else English. */
export function preferredLang(
  saved: string | null = readSaved(),
  browser: readonly string[] = typeof navigator === 'undefined' ? [] : navigator.languages,
): Lang {
  const known = (code: string | null | undefined): Lang | null =>
    LANGUAGES.find((l) => l.code === code?.slice(0, 2).toLowerCase())?.code ?? null;
  // "iw" is the old code for Hebrew that some browsers still send.
  return (
    known(saved) ??
    browser
      .map((b) => known(b.toLowerCase().startsWith('iw') ? 'he' : b))
      .find((l) => l !== null) ??
    'en'
  );
}

export function saveLang(lang: Lang): void {
  try {
    localStorage.setItem(STORAGE_KEY, lang);
  } catch {
    // storage blocked: the choice lasts for this page only
  }
}

function readSaved(): string | null {
  try {
    return localStorage.getItem(STORAGE_KEY);
  } catch {
    return null;
  }
}
