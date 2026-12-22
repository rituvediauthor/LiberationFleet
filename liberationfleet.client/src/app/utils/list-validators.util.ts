import { AbstractControl, ValidationErrors } from '@angular/forms';

/** Requires a non-empty array. `Validators.minLength` treats `[]` as "no value" and passes it. */
export function nonEmptyListValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  return Array.isArray(value) && value.length > 0 ? null : { required: true };
}
