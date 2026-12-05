import { AsyncPipe, CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { Router } from '@angular/router';
import { catchError, combineLatest, firstValueFrom, of, startWith, switchMap } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { errorMessage } from '../../core/http/problem';
import { Key, TranslatePipe, translate } from '../../core/i18n/i18n';
import { DurationPipe } from '../../shared/duration.pipe';
import { asDate, hhmm, today } from '../calendar/time';
import { PortalApi } from './portal-api';
import { PublicSlots, bookableDays, partOfDay, timeChoices } from './portal.models';

/**
 * Online booking (E8-1, E8-4), one page: service → who → day → time → book. The choice lives in the URL
 * (?service=&staff=&date=&time=), so it survives "sign in to book" and can be shared.
 */
@Component({
  selector: 'app-book-page',
  imports: [
    TranslatePipe,
    AsyncPipe,
    CurrencyPipe,
    DatePipe,
    DurationPipe,
    MatButtonModule,
    MatChipsModule,
    MatIconModule,
    MatProgressBarModule,
  ],
  templateUrl: './book-page.html',
  styleUrl: './book-page.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BookPage {
  private readonly api = inject(PortalApi);
  private readonly router = inject(Router);
  readonly auth = inject(AuthService);

  // Query parameters (component input binding).
  readonly service = input<string>();
  readonly staff = input<string>();
  readonly date = input<string>();
  readonly time = input<string>();
  readonly welcome = input<string>();

  readonly hhmm = hhmm;
  readonly asDate = asDate;

  /** The API names opening days in English ("Sunday"); a date on that weekday lets DatePipe name it in the user's language. */
  weekday(day: string): Date {
    const index = [
      'Sunday',
      'Monday',
      'Tuesday',
      'Wednesday',
      'Thursday',
      'Friday',
      'Saturday',
    ].indexOf(day);
    return new Date(2023, 0, 1 + Math.max(index, 0)); // 1 Jan 2023 was a Sunday
  }
  readonly partOfDay = partOfDay;
  readonly salon$ = this.api.salon$;
  readonly salon = toSignal(this.api.salon$, { initialValue: null });
  readonly services = toSignal(this.api.services().pipe(catchError(() => of([]))), {
    initialValue: null,
  });

  readonly selectedService = computed(
    () => this.services()?.find((s) => s.id === this.service()) ?? null,
  );
  readonly staffId = computed(() => this.staff() ?? null);
  readonly days = computed(() => bookableDays(today(), this.salon()?.booking.maxDaysAhead ?? 14));
  readonly day = computed(() => this.date() ?? today());

  /** undefined while loading, null when nothing to show (no service chosen, or an error). */
  readonly slots = toSignal(
    combineLatest([
      toObservable(this.service),
      toObservable(this.day),
      toObservable(this.staffId),
    ]).pipe(
      switchMap(([service, day, staff]) =>
        service
          ? this.api.availability(service, day, staff).pipe(
              catchError(() => of<PublicSlots | null>(null)),
              startWith(undefined),
            )
          : of(null),
      ),
    ),
    { initialValue: undefined },
  );
  readonly loadingSlots = computed(() => this.slots() === undefined);
  readonly choices = computed(() => timeChoices(this.slots() ?? null, this.staffId()));
  readonly groups = computed(() => {
    const groups: { label: Key; items: ReturnType<typeof timeChoices> }[] = [];
    for (const c of this.choices()) {
      const label = `portal.bookPage.${partOfDay(c.time)}` as const;
      const last = groups.at(-1);
      if (last?.label === label) last.items.push(c);
      else groups.push({ label, items: [c] });
    }
    return groups;
  });
  readonly chosen = computed(() => this.choices().find((c) => c.time === this.time()) ?? null);

  readonly booking = signal(false);
  readonly error = signal<string | null>(null);

  choose(params: Record<string, string | null>): void {
    this.error.set(null);
    void this.router.navigate([], {
      queryParams: params,
      queryParamsHandling: 'merge',
      replaceUrl: true,
    });
  }

  /** Deselecting the current chip gives undefined: treat it as "anyone". */
  chooseStaff(value: string | undefined): void {
    this.choose({ staff: value && value !== 'anyone' ? value : null, time: null });
  }

  chooseService(id: string): void {
    if (id === this.service()) return;
    this.choose({ service: id, staff: null, time: null });
    // On a phone the next step is below the fold: bring it into view.
    setTimeout(
      () =>
        document
          .getElementById('step-staff')
          ?.scrollIntoView({ behavior: 'smooth', block: 'start' }),
      100,
    );
  }

  async book(): Promise<void> {
    const service = this.selectedService();
    const chosen = this.chosen();
    if (!service || !chosen || this.booking()) return;
    if (!this.auth.isAuthenticated()) {
      await this.router.navigate(['/login'], { queryParams: { returnUrl: this.router.url } });
      return;
    }
    this.booking.set(true);
    this.error.set(null);
    try {
      const booked = await firstValueFrom(
        this.api.book({
          serviceId: service.id,
          staffMemberId: this.staffId(),
          date: this.day(),
          startTime: chosen.time,
        }),
      );
      await this.router.navigate(['/my/appointments'], { queryParams: { booked: booked.id } });
    } catch (e) {
      this.error.set(errorMessage(e, translate('portal.bookPage.couldNotBook')));
      this.choose({ time: null }); // reload times: someone may have just taken it
    } finally {
      this.booking.set(false);
    }
  }
}
