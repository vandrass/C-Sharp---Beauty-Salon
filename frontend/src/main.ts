import { registerLocaleData } from '@angular/common';
import localeHe from '@angular/common/locales/he';
import localeRu from '@angular/common/locales/ru';
import { LOCALE_ID } from '@angular/core';
import { bootstrapApplication } from '@angular/platform-browser';
import { appConfig } from './app/app.config';
import { App } from './app/app';
import { languageInfo } from './app/core/i18n/languages';
import { startLanguage } from './app/core/i18n/i18n';

// The UI language is decided before the app starts (ADR 0013): dates, numbers and direction follow it everywhere.
registerLocaleData(localeHe);
registerLocaleData(localeRu);
const lang = startLanguage();

bootstrapApplication(App, {
  ...appConfig,
  providers: [...appConfig.providers, { provide: LOCALE_ID, useValue: languageInfo(lang).locale }],
}).catch((err) => console.error(err));
