import { Pipe, PipeTransform, inject } from '@angular/core';
import { I18n } from '../../core/i18n/i18n';
import { PasswordPart } from './password-rules';

/** ['upper', 'digit'] → "an upper-case letter, a digit" in the user's language. */
@Pipe({ name: 'missingParts' })
export class MissingPartsPipe implements PipeTransform {
  private readonly i18n = inject(I18n);

  transform(parts: PasswordPart[]): string {
    return this.i18n.t('password.add', {
      missing: parts.map((p) => this.i18n.t(`password.${p}`)).join(', '),
    });
  }
}
