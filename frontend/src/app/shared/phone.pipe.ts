import { Pipe, PipeTransform } from '@angular/core';

/** Readable phone numbers from the stored digits: 0501234567 → 050-123-4567, 035551234 → 03-555-1234. */
@Pipe({ name: 'phone' })
export class PhonePipe implements PipeTransform {
  transform(value: string | null | undefined): string {
    if (!value) {
      return '';
    }
    if (value.startsWith('+')) {
      return value;
    }
    if (value.length === 10) {
      return `${value.slice(0, 3)}-${value.slice(3, 6)}-${value.slice(6)}`;
    }
    if (value.length === 9) {
      return `${value.slice(0, 2)}-${value.slice(2, 5)}-${value.slice(5)}`;
    }
    return value;
  }
}
