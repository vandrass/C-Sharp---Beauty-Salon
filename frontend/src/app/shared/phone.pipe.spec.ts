import { PhonePipe } from './phone.pipe';

describe('PhonePipe', () => {
  const pipe = new PhonePipe();

  it.each([
    ['0501234567', '050-123-4567'],
    ['035551234', '03-555-1234'],
    ['+972501234567', '+972501234567'],
    ['1234567', '1234567'],
    [null, ''],
  ])('formats %s as "%s"', (input, expected) => {
    expect(pipe.transform(input)).toBe(expected);
  });
});
