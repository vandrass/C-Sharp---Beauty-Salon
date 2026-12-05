import { Pipe, PipeTransform } from '@angular/core';
import { translate } from '../core/i18n/i18n';

/** 90 → "1 h 30 min", 45 → "45 min" (in the active language). */
@Pipe({ name: 'duration' })
export class DurationPipe implements PipeTransform {
  transform(minutes: number | null | undefined): string {
    if (minutes == null) {
      return '';
    }
    const h = Math.floor(minutes / 60);
    const m = minutes % 60;
    if (h === 0) {
      return translate('common.minutes', { m });
    }
    return m === 0 ? translate('common.hours', { h }) : translate('common.hoursMinutes', { h, m });
  }
}
