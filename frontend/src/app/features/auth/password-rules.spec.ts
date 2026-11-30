import { FormControl } from '@angular/forms';
import { passwordStrength } from './password-rules';

describe('passwordStrength', () => {
  it('lists what is missing', () => {
    expect(passwordStrength(new FormControl('alllowercase'))).toEqual({
      strength: { missing: ['an upper-case letter', 'a digit'] },
    });
  });

  it('accepts a strong password', () => {
    expect(passwordStrength(new FormControl('Strong-Pass-123'))).toBeNull();
  });
});
