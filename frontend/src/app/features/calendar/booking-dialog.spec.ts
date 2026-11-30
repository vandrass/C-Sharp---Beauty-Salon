import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { BookingDialog, BookingDialogData } from './booking-dialog';

const service = {
  id: 'svc',
  name: 'Haircut',
  description: null,
  durationMinutes: 30,
  price: 90,
  isArchived: false,
  version: 1,
  updatedAt: '',
};
const slots = [
  {
    staffMemberId: 'noa',
    staffName: 'Noa Cohen',
    calendarColor: '#7B1FA2',
    slots: ['13:00:00', '13:15:00'],
  },
  { staffMemberId: 'dana', staffName: 'Dana Levi', calendarColor: '#C2185B', slots: ['09:00:00'] },
];

describe('BookingDialog', () => {
  const close = vi.fn();

  async function setup(data: BookingDialogData) {
    TestBed.configureTestingModule({
      imports: [BookingDialog],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: data },
      ],
    });
    const fixture = TestBed.createComponent(BookingDialog);
    const http = TestBed.inject(HttpTestingController);
    await fixture.whenStable();
    http.expectOne('/api/v1/services').flush([service]);
    fixture.componentInstance.form.controls.serviceId.setValue('svc');
    // The availability request is triggered by an effect (change detection), then debounced by one tick.
    await fixture.whenStable();
    await new Promise((r) => setTimeout(r, 5));
    http
      .expectOne((r) => r.url === '/api/v1/availability' && r.params.get('date') === data.date)
      .flush(slots);
    await fixture.whenStable();
    return { dialog: fixture.componentInstance, http };
  }

  it('selects the time that was clicked in the calendar when it is free', async () => {
    const { dialog } = await setup({ date: '2026-12-10', staffMemberId: 'noa', time: '13:15' });

    expect(dialog.selection()).toEqual({ staffMemberId: 'noa', time: '13:15:00' });
    expect(dialog.requestedTimeUnavailable()).toBe(false);
    expect(dialog.visibleSlots().map((s) => s.staffMemberId)).toEqual(['noa']);
  });

  it('says so when the clicked time is taken', async () => {
    const { dialog } = await setup({ date: '2026-12-10', staffMemberId: 'noa', time: '14:00' });

    expect(dialog.selection()).toBeNull();
    expect(dialog.requestedTimeUnavailable()).toBe(true);
  });

  it('books the selected slot for the chosen customer', async () => {
    const { dialog, http } = await setup({ date: '2026-12-10' });
    dialog.form.controls.customer.setValue({ id: 'c1', fullName: 'Yael Shapiro' } as never);
    dialog.select('dana', '09:00:00');

    const saving = dialog.save();
    const req = http.expectOne('/api/v1/appointments');
    expect(req.request.body).toMatchObject({
      customerId: 'c1',
      serviceId: 'svc',
      staffMemberId: 'dana',
      date: '2026-12-10',
      startTime: '09:00:00',
    });
    req.flush({ id: 'a1' });
    await saving;
    expect(close).toHaveBeenCalledWith({ id: 'a1' });
  });
});
