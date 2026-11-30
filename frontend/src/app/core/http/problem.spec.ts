import { HttpErrorResponse } from '@angular/common/http';
import { errorMessage } from './problem';

describe('errorMessage', () => {
  it('prefers the first validation error', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { title: 'Validation', errors: { Name: ['The Name field is required.'] } },
    });
    expect(errorMessage(error)).toBe('The Name field is required.');
  });

  it('uses the problem detail', () => {
    const error = new HttpErrorResponse({
      status: 409,
      error: { detail: 'A service with this name already exists.' },
    });
    expect(errorMessage(error)).toBe('A service with this name already exists.');
  });

  it('explains network failures', () => {
    expect(errorMessage(new HttpErrorResponse({ status: 0 }))).toContain('Cannot reach the server');
  });

  it('falls back for unknown errors', () => {
    expect(errorMessage(new Error('boom'), 'Fallback')).toBe('Fallback');
  });
});
