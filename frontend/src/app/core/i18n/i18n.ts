import { Injectable, Pipe, PipeTransform, inject } from '@angular/core';
import { LANGUAGES, Lang, languageInfo, preferredLang, saveLang } from './languages';
import { en, Messages } from './messages/en';
import { he } from './messages/he';
import { ru } from './messages/ru';
import { Dictionary, MessageKey, Params, format, lookup } from './translate';

export type Key = MessageKey<Omit<Messages, 'errors'>>;

const DICTIONARIES: Record<Lang, Dictionary> = { en, he, ru };

/**
 * The UI language (backlog E9-5, ADR 0013). Chosen once per page load: switching saves the choice and reloads,
 * so dates, numbers, Material components and the text direction all follow without per-component wiring.
 */
@Injectable({ providedIn: 'root' })
export class I18n {
  readonly lang: Lang = activeLang;
  readonly info = languageInfo(this.lang);
  readonly languages = LANGUAGES;
  private readonly dict = DICTIONARIES[this.lang];

  t(key: Key, params?: Params): string {
    return format(lookup(this.dict, key) ?? lookup(en, key), params, this.info.locale, key);
  }

  /** A translated message for a server error code, or null to show the server's own text. */
  error(code: string | null | undefined): string | null {
    if (!code) return null;
    const errors = this.dict['errors'] as Record<string, string> | undefined;
    return errors?.[code] ?? null;
  }

  use(lang: Lang): void {
    if (lang === this.lang) return;
    saveLang(lang);
    location.reload();
  }
}

/** `{{ 'portal.book' | t }}`, `{{ 'portal.my.with' | t: { name } }}`. Pure: the language is fixed per page load. */
@Pipe({ name: 't' })
export class TranslatePipe implements PipeTransform {
  private readonly i18n = inject(I18n);

  transform(key: Key, params?: Params): string {
    return this.i18n.t(key, params);
  }
}

/** For plain functions outside DI (e.g. errorMessage): a message in the active language. */
export function translate(key: Key, params?: Params): string {
  return format(
    lookup(DICTIONARIES[activeLang], key) ?? lookup(en, key),
    params,
    languageInfo(activeLang).locale,
    key,
  );
}

/** A server error code in the active language, or null. */
export function translateError(code: string | null | undefined): string | null {
  if (!code) return null;
  return (
    ((DICTIONARIES[activeLang]['errors'] as Record<string, string> | undefined) ?? {})[code] ?? null
  );
}

/** Decided before bootstrap (main.ts) so LOCALE_ID and the document direction match from the first render. */
let activeLang: Lang = preferredLang();

export function startLanguage(): Lang {
  activeLang = preferredLang();
  const info = languageInfo(activeLang);
  document.documentElement.lang = activeLang;
  document.documentElement.dir = info.dir;
  return activeLang;
}
