import { ValidatorFn, Validators } from '@angular/forms';

/** Mirrors the server's Identity options: at least 10 characters with upper, lower case and a digit. */
export const PASSWORD_MIN_LENGTH = 10;

export type PasswordPart = 'lower' | 'upper' | 'digit';

export const passwordStrength: ValidatorFn = (control) => {
  const value = (control.value as string) ?? '';
  if (!value) return null;
  // Codes, not text: the template shows them in the user's language (password.lower / upper / digit).
  const missing = [
    /[a-z]/.test(value) ? null : 'lower',
    /[A-Z]/.test(value) ? null : 'upper',
    /\d/.test(value) ? null : 'digit',
  ].filter((x): x is PasswordPart => x !== null);
  return missing.length ? { strength: { missing } } : null;
};

export const passwordValidators = [
  Validators.required,
  Validators.minLength(PASSWORD_MIN_LENGTH),
  passwordStrength,
];

export const sameAs =
  (a: string, b: string): ValidatorFn =>
  (group) =>
    group.get(a)?.value === group.get(b)?.value ? null : { mismatch: true };
