import { SalonSettings } from '../../core/salon-settings';
import { CurrencyPipe } from '@angular/common';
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
import { toSignal } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatSnackBar } from '@angular/material/snack-bar';
import { firstValueFrom } from 'rxjs';
import { errorMessage } from '../../core/http/problem';
import { TranslatePipe, translate } from '../../core/i18n/i18n';
import { DurationPipe } from '../../shared/duration.pipe';
import { SalonService } from '../services/service.models';
import { ServicesApi } from '../services/services-api';
import { StaffApi } from './staff-api';
import { StaffMember } from './staff.models';

/** Which services this person can perform (used later to offer only qualified staff when booking). */
@Component({
  selector: 'app-staff-services-editor',
  imports: [TranslatePipe, CurrencyPipe, DurationPipe, MatCheckboxModule, MatButtonModule],
  templateUrl: './staff-services-editor.html',
  styleUrl: './staff-services-editor.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StaffServicesEditor {
  private readonly staffApi = inject(StaffApi);
  private readonly snackBar = inject(MatSnackBar);

  readonly member = input.required<StaffMember>();
  readonly readonly = input(false);
  readonly saved = output<StaffMember>();

  readonly currency = inject(SalonSettings).currency;
  readonly services = toSignal(inject(ServicesApi).list(), { initialValue: [] as SalonService[] });
  readonly selected = signal<ReadonlySet<string>>(new Set());
  readonly saving = signal(false);

  readonly dirty = computed(() => {
    const original = new Set(this.member().serviceIds);
    const now = this.selected();
    return original.size !== now.size || [...now].some((id) => !original.has(id));
  });
  readonly allSelected = computed(
    () => this.services().length > 0 && this.services().every((s) => this.selected().has(s.id)),
  );

  constructor() {
    effect(() => this.selected.set(new Set(this.member().serviceIds)));
  }

  toggle(id: string, checked: boolean): void {
    this.selected.update((set) => {
      const next = new Set(set);
      if (checked) {
        next.add(id);
      } else {
        next.delete(id);
      }
      return next;
    });
  }

  toggleAll(checked: boolean): void {
    this.selected.set(checked ? new Set(this.services().map((s) => s.id)) : new Set());
  }

  async save(): Promise<void> {
    this.saving.set(true);
    try {
      const m = this.member();
      const updated = await firstValueFrom(
        this.staffApi.setServices(m.id, [...this.selected()], m.version),
      );
      this.snackBar.open(translate('staffServices.saved'), undefined, { duration: 3000 });
      this.saved.emit(updated);
    } catch (e) {
      this.snackBar.open(errorMessage(e), translate('common.close'));
    } finally {
      this.saving.set(false);
    }
  }
}
