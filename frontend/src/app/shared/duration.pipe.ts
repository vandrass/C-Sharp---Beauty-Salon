import { Pipe, PipeTransform } from '@angular/core';

/** 90 → "1 h 30 min", 45 → "45 min". */
@Pipe({ name: 'duration' })
export class DurationPipe implements PipeTransform {
  transform(minutes: number | null | undefined): string {
    if (minutes == null) {
      return '';
    }
    const h = Math.floor(minutes / 60);
    const m = minutes % 60;
    if (h === 0) {
      return `${m} min`;
    }
    return m === 0 ? `${h} h` : `${h} h ${m} min`;
  }
}
