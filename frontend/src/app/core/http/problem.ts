import { HttpErrorResponse } from '@angular/common/http';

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
  fallback = 'Something went wrong. Please try again.',
): string {
  if (!(error instanceof HttpErrorResponse)) {
    return fallback;
  }
  if (error.status === 0) {
    return 'Cannot reach the server. Check your connection.';
  }
  const problem = error.error as ProblemDetails | null;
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
