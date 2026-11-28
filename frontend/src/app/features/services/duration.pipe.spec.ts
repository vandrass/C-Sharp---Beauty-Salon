import { DurationPipe } from './duration.pipe';

describe('DurationPipe', () => {
  const pipe = new DurationPipe();

  it.each([
    [45, '45 min'],
    [60, '1 h'],
    [90, '1 h 30 min'],
    [600, '10 h'],
  ])('formats %i minutes as "%s"', (minutes, expected) => {
    expect(pipe.transform(minutes)).toBe(expected);
  });

  it('returns empty text for missing values', () => {
    expect(pipe.transform(null)).toBe('');
  });
});
