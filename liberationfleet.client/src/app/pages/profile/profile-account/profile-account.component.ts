import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  AbstractControl,
  FormBuilder,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { CountrySelectComponent } from '../../../components/country-select/country-select.component';
import { AuthService } from '../../../services/auth.service';
import { ProfileService } from '../../../services/profile.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CryptoSessionService } from '../../../services/crypto/crypto-session.service';
import { ProfileLocationService } from '../../../services/profile-location.service';
import { EncryptedLocation, UserProfile } from '../../../models/profile.model';
import { formValuesChanged } from '../../../utils/save-button.util';
import { isControlInvalidForA11y } from '../../../utils/a11y-form.util';
import { usernameValidators, USERNAME_MAX_LENGTH } from '../../../utils/username.util';
import { isValidPostalCode, normalizePostalCode } from '../../../constants/countries';
import {
  buildUpdateProfileRequest,
  extractProfileErrorMessage
} from '../../../utils/update-profile-request.util';

function optionalPostalCodeValidator(control: AbstractControl): ValidationErrors | null {
  const value = String(control.value ?? '').trim();
  if (!value) return null;
  return isValidPostalCode(value) ? null : { postalCode: true };
}

function profileLocationValidator(group: AbstractControl): ValidationErrors | null {
  const zip = String(group.get('zipCode')?.value ?? '').trim();
  const country = group.get('countryCode')?.value;
  if (zip && !country) return { countryRequiredForPostal: true };
  return null;
}

@Component({
  selector: 'app-profile-account',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    PageLayoutComponent,
    CharCounterComponent,
    CountrySelectComponent
  ],
  templateUrl: './profile-account.component.html',
  styleUrls: ['../profile-panel.css']
})
export class ProfileAccountComponent implements OnInit {
  form!: FormGroup;
  readonly usernameMaxLength = USERNAME_MAX_LENGTH;
  profile: UserProfile | null = null;
  isLoading = true;
  isSaving = false;
  loadError = '';
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;
  encryptionUnlocked = false;
  private initialFormValues: unknown = null;

  private fb = inject(FormBuilder);
  private navigation = inject(NavigationService);
  private authService = inject(AuthService);
  private profileService = inject(ProfileService);
  private cryptoSession = inject(CryptoSessionService);
  private profileLocation = inject(ProfileLocationService);
  private toastService = inject(ToastService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/profile/user']);
    this.updateSaveButton();
    this.encryptionUnlocked = this.cryptoSession.isUnlocked();
    this.cryptoSession.unlocked$.subscribe(unlocked => {
      this.encryptionUnlocked = unlocked;
      if (unlocked) {
        void this.decryptLocationIntoForm();
      } else {
        this.profileLocation.clear();
      }
      this.updateSaveButton();
    });
    this.loadProfile();
  }

  get hasPostalCode(): boolean {
    return !!String(this.form?.get('zipCode')?.value || '').trim();
  }

  get countryRequiredForPostalError(): boolean {
    return !!(this.form?.hasError('countryRequiredForPostal')
      && (this.form.get('countryCode')?.touched || this.form.get('zipCode')?.touched));
  }

  isInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.form?.get(controlName));
  }

  onCountryCodeChange(code: string | null) {
    this.form.patchValue({ countryCode: code });
    this.form.get('countryCode')?.markAsTouched();
    this.updateSaveButton();
  }

  async onSave() {
    if (!this.profile || !this.form || this.form.invalid || this.isSaving || !this.hasChanges()) {
      return;
    }

    this.isSaving = true;
    this.updateSaveButton();

    try {
      const v = this.form.getRawValue();
      const zipNormalized = normalizePostalCode(String(v.zipCode ?? ''));
      const countryRaw = (v.countryCode as string | null) || null;
      let encryptedLocation: EncryptedLocation | null | undefined;
      let clearLocation = false;

      if (!this.encryptionUnlocked && (zipNormalized || countryRaw)) {
        this.toastService.error('Unlock encryption to save your country and postal code.');
        return;
      }

      if (this.encryptionUnlocked) {
        if (!zipNormalized && !countryRaw) {
          clearLocation = true;
          encryptedLocation = null;
        } else {
          encryptedLocation = await this.profileLocation.encrypt(countryRaw, zipNormalized);
        }
      }

      const result = await firstValueFrom(
        this.profileService.updateProfile(
          buildUpdateProfileRequest(this.profile, {
            username: String(v.username).trim(),
            email: String(v.email).trim(),
            encryptedLocation,
            clearLocation
          })
        )
      );

      if (!result.success || !result.profile) {
        this.toastService.error(result.message || 'Failed to save account');
        return;
      }

      this.profile = result.profile;
      this.form.patchValue({
        username: result.profile.username,
        email: result.profile.email
      });
      if (clearLocation) {
        this.form.patchValue({ countryCode: null, zipCode: '' });
        this.profileLocation.clear();
      } else if (encryptedLocation && countryRaw && zipNormalized) {
        this.profileLocation.setPlaintext({
          countryCode: countryRaw.toUpperCase(),
          zipCode: zipNormalized
        });
      }
      this.captureInitialState();
      this.authService.updateCurrentUser({
        id: result.profile.id,
        username: result.profile.username,
        email: result.profile.email
      });
      this.toastService.success(result.message || 'Account saved');
    } catch (error) {
      this.toastService.error(
        extractProfileErrorMessage(error as { error?: { message?: string; errors?: Record<string, string[]> } })
      );
    } finally {
      this.isSaving = false;
      this.updateSaveButton();
    }
  }

  private loadProfile() {
    this.isLoading = true;
    this.loadError = '';
    this.profileService.getProfile(true).subscribe({
      next: profile => {
        this.profile = profile;
        this.authService.updateCurrentUser({
          id: profile.id,
          username: profile.username,
          email: profile.email
        });
        this.buildForm(profile);
        this.captureInitialState();
        void this.decryptLocationIntoForm();
        this.isLoading = false;
        this.updateSaveButton();
      },
      error: () => {
        this.loadError = 'Unable to load profile. Please try again.';
        this.isLoading = false;
        this.updateSaveButton();
      }
    });
  }

  private buildForm(profile: UserProfile) {
    const cached = this.profileLocation.current;
    this.form = this.fb.group({
      username: [profile.username, usernameValidators()],
      email: [profile.email, [Validators.required, Validators.email]],
      countryCode: [cached?.countryCode ?? null],
      zipCode: [cached?.zipCode ?? '', [optionalPostalCodeValidator]]
    }, { validators: [profileLocationValidator] });
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
  }

  private async decryptLocationIntoForm(): Promise<void> {
    const envelope = this.profile?.encryptedLocation;
    const hadEnvelope = !!envelope?.nonce?.trim() && !!envelope?.ciphertext?.trim();
    if (!hadEnvelope || !this.encryptionUnlocked || !this.form) return;

    try {
      const location = await this.profileLocation.decrypt(envelope);
      if (location) {
        this.form.patchValue({
          countryCode: location.countryCode,
          zipCode: location.zipCode
        }, { emitEvent: false });
        this.captureInitialState();
        this.updateSaveButton();
        return;
      }
    } catch {
      return;
    }

    this.form.patchValue({ countryCode: null, zipCode: '' }, { emitEvent: false });
    if (this.profile) {
      this.profile = { ...this.profile, encryptedLocation: null };
    }
    void firstValueFrom(this.profileService.updateLocation({ clearLocation: true }))
      .then(result => {
        if (result?.profile) this.profile = result.profile;
      })
      .catch(() => undefined);
  }

  private captureInitialState() {
    if (!this.form) return;
    this.initialFormValues = this.form.getRawValue();
  }

  private hasChanges(): boolean {
    if (!this.form || this.initialFormValues === null) return false;
    return formValuesChanged(this.form, this.initialFormValues);
  }

  private updateSaveButton() {
    this.saveButton = {
      label: 'Save',
      type: 'primary',
      disabled: !this.form || this.isLoading || this.isSaving || this.form.invalid || !this.hasChanges(),
      onClick: () => void this.onSave()
    };
  }
}
