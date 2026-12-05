import {
  ChangeDetectionStrategy,
  Component,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { MatButtonModule } from '@angular/material/button';
import { MatIconModule } from '@angular/material/icon';
import { MatSlideToggleModule } from '@angular/material/slide-toggle';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { DurationPipe } from '../../shared/duration.pipe';
import { DayName, WEEK_DAYS } from '../../shared/settings';
import { StaffApi } from './staff-api';
import { STAFF_RULES, StaffMember } from './staff.models';
import { TimeRange, Week, fromWeek, toWeek, validateDay, weeklyMinutes } from './working-hours';

const DEFAULT_RANGE: TimeRange = { start: '09:00', end: '17:00' };

/** Weekly schedule editor: each day is off or has 1–3 working periods (split shifts). */
@Component({
  selector: 'app-working-hours-editor',
  imports: [
    TranslatePipe,
    DurationPipe,
    MatButtonModule,
    MatIconModule,
    MatSlideToggleModule,
    MatTooltipModule,
  ],
  templateUrl: './working-hours-editor.html',
  styleUrl: './working-hours-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WorkingHoursEditor {
  private readonly api = inject(StaffApi);
  private readonly snackBar = inject(MatSnackBar);

  readonly member = input.required<StaffMember>();
  readonly readonly = input(false);
  readonly saved = output<StaffMember>();

  readonly days = WEEK_DAYS;

  dayName(day: DayName): string {
    return translate(`weekdays.${day}`);
  }
  readonly maxPeriods = STAFF_RULES.maxPeriodsPerDay;
  readonly week = signal<Week>(toWeek([]));
  readonly saving = signal(false);

  private readonly original = computed(() => JSON.stringify(toWeek(this.member().workingHours)));
  readonly dirty = computed(() => JSON.stringify(this.week()) !== this.original());
  readonly errors = computed(
    () =>
      Object.fromEntries(this.days.map((d) => [d, validateDay(this.week()[d])])) as Record<
        DayName,
        string | null
      >,
  );
  readonly valid = computed(() => this.days.every((d) => this.errors()[d] === null));
  readonly total = computed(() => weeklyMinutes(this.week()));

  constructor() {
    // Reset the editor whenever a (new version of the) member arrives.
    effect(() => this.week.set(toWeek(this.member().workingHours)));
  }

  toggleDay(day: DayName, working: boolean): void {
    this.update(day, () => (working ? [{ ...DEFAULT_RANGE }] : []));
  }

  addRange(day: DayName): void {
    this.update(day, (ranges) => {
      const last = ranges.at(-1);
      // Suggest a second shift starting one hour after the previous one ends.
      const start = last ? addHours(last.end, 1) : DEFAULT_RANGE.start;
      return [...ranges, { start, end: addHours(start, 3) }];
    });
  }

  removeRange(day: DayName, index: number): void {
    this.update(day, (ranges) => ranges.filter((_, i) => i !== index));
  }

  setTime(day: DayName, index: number, field: keyof TimeRange, value: string): void {
    this.update(day, (ranges) =>
      ranges.map((r, i) => (i === index ? { ...r, [field]: value } : r)),
    );
  }

  /** Copies the first working day's hours to every other working day. */
  copyFirstToWorkingDays(): void {
    const source = this.days.find((d) => this.week()[d].length > 0);
    if (!source) {
      return;
    }
    this.week.update((w) => {
      const copy = { ...w };
      for (const d of this.days) {
        if (copy[d].length > 0) {
          copy[d] = w[source].map((r) => ({ ...r }));
        }
      }
      return copy;
    });
  }

  reset(): void {
    this.week.set(toWeek(this.member().workingHours));
  }

  async save(): Promise<void> {
    if (!this.valid() || this.saving()) {
      return;
    }
    this.saving.set(true);
    try {
      const m = this.member();
      const updated = await firstValueFrom(
        this.api.setWorkingHours(m.id, fromWeek(this.week()), m.version),
      );
      this.snackBar.open(translate('hours.saved'), undefined, { duration: 3000 });
      this.saved.emit(updated);
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
    } finally {
      this.saving.set(false);
    }
  }

  private update(day: DayName, change: (ranges: TimeRange[]) => TimeRange[]): void {
    this.week.update((w) => ({ ...w, [day]: change(w[day]) }));
  }
}

function addHours(time: string, hours: number): string {
  const [h, m] = time.split(':').map(Number);
  const total = Math.min(h + hours, 23) * 60 + m;
  return `${String(Math.floor(total / 60)).padStart(2, '0')}:${String(total % 60).padStart(2, '0')}`;
}
