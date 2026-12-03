import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  AbstractControl,
  FormBuilder,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors
} from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { SecurityService } from '../../../services/security.service';
import { ToastService } from '../../../components/toast/toast.component';
import { isControlInvalidForA11y } from '../../../utils/a11y-form.util';

function passwordStrengthValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (!value) return null;

  const hasUpperCase = /[A-Z]/.test(value);
  const hasLowerCase = /[a-z]/.test(value);
  const hasNumeric = /[0-9]/.test(value);
  const hasSpecialChar = /[!@#$%^&*()_+\-=\[\]{};':"\\|,.<>\/?]/.test(value);
  const isLengthValid = value.length >= 8;
  const passwordValid = hasUpperCase && hasLowerCase && hasNumeric && hasSpecialChar && isLengthValid;
  return passwordValid ? null : { passwordStrength: true };
}

function passwordChangeValidator(control: AbstractControl): ValidationErrors | null {
  const current = String(control.get('currentPassword')?.value ?? '');
  const next = String(control.get('newPassword')?.value ?? '');
  const confirm = String(control.get('confirmPassword')?.value ?? '');

  if (!current || !next || !confirm) {
    return { passwordIncomplete: true };
  }

  return next === confirm ? null : { passwordMismatch: true };
}

@Component({
  selector: 'app-profile-password',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent],
  templateUrl: './profile-password.component.html',
  styleUrls: ['../profile-panel.css']
})
export class ProfilePasswordComponent implements OnInit {
  passwordForm!: FormGroup;
  isSaving = false;
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;

  private fb = inject(FormBuilder);
  private navigation = inject(NavigationService);
  private securityService = inject(SecurityService);
  private toastService = inject(ToastService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/profile/user']);
    this.passwordForm = this.fb.group(
      {
        currentPassword: [''],
        newPassword: ['', passwordStrengthValidator],
        confirmPassword: ['']
      },
      { validators: passwordChangeValidator }
    );
    this.passwordForm.statusChanges.subscribe(() => this.updateSaveButton());
    this.passwordForm.valueChanges.subscribe(() => this.updateSaveButton());
    this.updateSaveButton();
  }

  isPasswordInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.passwordForm?.get(controlName));
  }

  hasPasswordRequirement(requirement: string): boolean {
    const password = this.passwordForm?.get('newPassword')?.value;
    if (!password) return false;

    switch (requirement) {
      case 'uppercase':
        return /[A-Z]/.test(password);
      case 'lowercase':
        return /[a-z]/.test(password);
      case 'number':
        return /[0-9]/.test(password);
      case 'special':
        return /[!@#$%^&*()_+\-=\[\]{};':"\\|,.<>\/?]/.test(password);
      case 'length':
        return password.length >= 8;
      default:
        return false;
    }
  }

  async onSave() {
    if (this.isSaving || this.passwordForm.invalid) {
      this.passwordForm.markAllAsTouched();
      return;
    }

    this.isSaving = true;
    this.updateSaveButton();

    try {
      const values = this.passwordForm.getRawValue();
      const result = await firstValueFrom(
        this.securityService.changePassword({
          currentPassword: String(values.currentPassword ?? ''),
          newPassword: String(values.newPassword ?? ''),
          confirmPassword: String(values.confirmPassword ?? '')
        })
      );

      if (!result.success) {
        this.toastService.error(result.message || 'Failed to update password');
        return;
      }

      this.passwordForm.reset({
        currentPassword: '',
        newPassword: '',
        confirmPassword: ''
      });
      this.toastService.success(result.message || 'Password updated');
    } catch (error) {
      const err = error as { error?: { message?: string } };
      this.toastService.error(err.error?.message || 'Failed to update password');
    } finally {
      this.isSaving = false;
      this.updateSaveButton();
    }
  }

  private updateSaveButton() {
    this.saveButton = {
      label: 'Save',
      type: 'primary',
      disabled: this.isSaving || !this.passwordForm || this.passwordForm.invalid,
      onClick: () => void this.onSave()
    };
  }
}
