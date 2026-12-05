import { HttpErrorResponse } from '@angular/common/http';
import { translate, translateError } from '../i18n/i18n';

/** RFC 9457 problem details, as returned by the API. */
export interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  errors?: Record<string, string[]>;
}

/** Turns any HTTP error into one human-readable sentence. */
export function errorMessage(
  error: unknown,
  fallback = translate('common.somethingWrong'),
): string {
  if (!(error instanceof HttpErrorResponse)) {
    return fallback;
  }
  if (error.status === 0) {
    return translate('common.offline');
  }
  const problem = error.error as ProblemDetails | null;
  // Business-rule errors carry a code: show them in the user's language when we have a translation.
  const translated = translateError(problem?.code);
  if (translated) {
    return translated;
  }
  if (problem?.errors) {
    const first = Object.values(problem.errors).flat()[0];
    if (first) {
      return first;
    }
  }
  return problem?.detail ?? problem?.title ?? fallback;
}

/** The API's machine-readable error code (e.g. "online_booking.too_soon"), if any. */
export function problemCode(error: unknown): string | null {
  return error instanceof HttpErrorResponse
    ? ((error.error as ProblemDetails | null)?.code ?? null)
    : null;
}
