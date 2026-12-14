import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MAT_DIALOG_DATA, MatDialogRef } from '@angular/material/dialog';
import { CustomerDialog } from './customer-dialog';

describe('CustomerDialog', () => {
  const close = vi.fn();

  function setup() {
    TestBed.configureTestingModule({
      imports: [CustomerDialog],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: MatDialogRef, useValue: { close } },
        { provide: MAT_DIALOG_DATA, useValue: {} },
      ],
    });
    const dialog = TestBed.createComponent(CustomerDialog).componentInstance;
    return { dialog, http: TestBed.inject(HttpTestingController) };
  }

  beforeEach(() => close.mockReset());

  it('requires a phone number or an email address', async () => {
    const { dialog, http } = setup();
    dialog.form.patchValue({ firstName: 'Yael', lastName: 'Cohen' });

    expect(dialog.form.hasError('contactRequired')).toBe(true);
    await dialog.save();
    http.expectNone('/api/v1/customers');

    dialog.form.patchValue({ email: 'yael@example.com' });
    expect(dialog.form.valid).toBe(true);
  });

  it('sends trimmed values and nulls for empty optional fields', async () => {
    const { dialog, http } = setup();
    dialog.form.patchValue({ firstName: ' Yael ', lastName: 'Cohen', phone: '050-1234567' });

    const saving = dialog.save();
    const req = http.expectOne('/api/v1/customers');
    expect(req.request.body).toEqual({
      firstName: 'Yael',
      lastName: 'Cohen',
      phone: '050-1234567',
      email: null,
      birthDate: null,
      notes: null,
      marketingConsent: false,
      preferredLanguage: null,
    });
    req.flush({ id: '1', fullName: 'Yael Cohen' });
    await saving;

    expect(close).toHaveBeenCalledWith({ id: '1', fullName: 'Yael Cohen' });
  });
});
