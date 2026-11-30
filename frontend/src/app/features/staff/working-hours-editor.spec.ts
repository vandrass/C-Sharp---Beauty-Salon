import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { StaffMember } from './staff.models';
import { WorkingHoursEditor } from './working-hours-editor';

const member: StaffMember = {
  id: 'm1',
  firstName: 'Dana',
  lastName: 'Levi',
  fullName: 'Dana Levi',
  jobTitle: null,
  phone: null,
  email: null,
  calendarColor: '#C2185B',
  weeklyMinutes: 0,
  isArchived: false,
  version: 7,
  serviceIds: [],
  workingHours: [
    { day: 'Sunday', start: '09:00:00', end: '17:00:00' },
    { day: 'Monday', start: '10:00:00', end: '12:00:00' },
  ],
};

describe('WorkingHoursEditor', () => {
  async function setup() {
    TestBed.configureTestingModule({
      imports: [WorkingHoursEditor],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(WorkingHoursEditor);
    fixture.componentRef.setInput('member', member);
    await fixture.whenStable();
    return { editor: fixture.componentInstance, http: TestBed.inject(HttpTestingController) };
  }

  it('starts clean and becomes dirty after a change', async () => {
    const { editor } = await setup();
    expect(editor.dirty()).toBe(false);
    expect(editor.total()).toBe(10 * 60);

    editor.toggleDay('Tuesday', true);

    expect(editor.dirty()).toBe(true);
    expect(editor.week().Tuesday).toEqual([{ start: '09:00', end: '17:00' }]);
  });

  it('copies the first working day to every working day', async () => {
    const { editor } = await setup();

    editor.copyFirstToWorkingDays();

    expect(editor.week().Monday).toEqual([{ start: '09:00', end: '17:00' }]);
    expect(editor.week().Tuesday).toEqual([]); // days off stay off
  });

  it('blocks saving invalid hours and sends the version when valid', async () => {
    const { editor, http } = await setup();

    editor.setTime('Monday', 0, 'end', '09:00');
    expect(editor.valid()).toBe(false);
    await editor.save();
    http.expectNone('/api/v1/staff/m1/working-hours');

    editor.setTime('Monday', 0, 'end', '13:00');
    const saving = editor.save();
    const req = http.expectOne('/api/v1/staff/m1/working-hours');
    expect(req.request.body.version).toBe(7);
    expect(req.request.body.periods).toContainEqual({
      day: 'Monday',
      start: '10:00:00',
      end: '13:00:00',
    });
    req.flush({ ...member, version: 8 });
    await saving;
  });
});
