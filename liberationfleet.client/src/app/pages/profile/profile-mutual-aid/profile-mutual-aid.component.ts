import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { firstValueFrom } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { PaymentPlatformEditorComponent } from '../../../components/payment-platform-editor/payment-platform-editor.component';
import { IdentityGroupsEditorComponent } from '../../../components/identity-groups-editor/identity-groups-editor.component';
import { ProfileService } from '../../../services/profile.service';
import { CrewService } from '../../../services/crew.service';
import { GiftService } from '../../../services/gift.service';
import { ToastService } from '../../../components/toast/toast.component';
import { PaymentPlatformAccount, PaymentPlatformSnapshot, UserProfile } from '../../../models/profile.model';
import { PaymentPlatformOption } from '../../../models/gift.model';
import { EMERGENCY_LEVEL_HINT } from '../../../constants/emergency-level';
import { formValuesChanged, valuesEqual } from '../../../utils/save-button.util';
import { mergePaymentPlatformOptions } from '../../../utils/payment-platform-options.util';
import { isControlInvalidForA11y } from '../../../utils/a11y-form.util';
import { normalizeIdentityGroups } from '../../../utils/identity-groups.util';
import {
  buildUpdateProfileRequest,
  extractProfileErrorMessage,
  getPaymentPlatformValidationError,
  serializePaymentPlatformsForSave
} from '../../../utils/update-profile-request.util';

@Component({
  selector: 'app-profile-mutual-aid',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    PageLayoutComponent,
    PaymentPlatformEditorComponent,
    IdentityGroupsEditorComponent
  ],
  templateUrl: './profile-mutual-aid.component.html',
  styleUrls: ['../profile-panel.css']
})
export class ProfileMutualAidComponent implements OnInit {
  readonly emergencyLevelHint = EMERGENCY_LEVEL_HINT;
  form!: FormGroup;
  profile: UserProfile | null = null;
  platformOptions: PaymentPlatformOption[] = [];
  isLoading = true;
  isSaving = false;
  loadError = '';
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;
  crewId = 0;
  canToggleInNeedOff = true;
  inNeedToggleThreshold = 0;
  private initialFormValues: unknown = null;
  private initialPaymentPlatforms: PaymentPlatformSnapshot[] = [];

  private fb = inject(FormBuilder);
  private navigation = inject(NavigationService);
  private profileService = inject(ProfileService);
  private crewService = inject(CrewService);
  private giftService = inject(GiftService);
  private toastService = inject(ToastService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/profile/user']);
    this.updateSaveButton();
    this.loadPlatformOptions();

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        if (this.crewId > 0 && this.form) {
          this.loadSeasonEstimate();
        }
      }
    });

    this.loadProfile();
  }

  get paymentPlatforms(): PaymentPlatformAccount[] {
    return this.profile?.paymentPlatforms ?? [];
  }

  isInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.form?.get(controlName));
  }

  addPaymentPlatform() {
    if (!this.profile) return;
    this.profileService.addPaymentPlatform(this.profile, this.platformOptions);
    this.updateSaveButton();
  }

  removePaymentPlatform(accountId: number) {
    if (!this.profile) return;
    this.profileService.removePaymentPlatform(this.profile, accountId);
    this.updateSaveButton();
  }

  setPreferredPlatform(accountId: number) {
    if (!this.profile) return;
    this.profileService.setPreferredPlatform(this.profile, accountId);
    this.updateSaveButton();
  }

  onPaymentPlatformChange() {
    this.updateSaveButton();
  }

  onIdentityGroupsChange(groups: string[]) {
    this.form.patchValue({ identityGroups: normalizeIdentityGroups(groups) });
    this.updateSaveButton();
  }

  async onSave() {
    if (!this.profile || !this.form || this.form.invalid || this.isSaving || !this.hasChanges()) {
      return;
    }

    const paymentPlatformError = getPaymentPlatformValidationError(this.paymentPlatforms, this.crewId);
    if (paymentPlatformError) {
      this.toastService.error(paymentPlatformError);
      return;
    }

    this.isSaving = true;
    this.updateSaveButton();

    try {
      const v = this.form.getRawValue();
      const payload = buildUpdateProfileRequest(
        this.profile,
        {
          inNeedOfAid: !!v.inNeedOfAid,
          emergencyLevel: Number(v.emergencyLevel),
          peopleRepresentedCount: Number(v.peopleRepresentedCount),
          disabilityLevel: Number(v.disabilityLevel),
          identityGroups: normalizeIdentityGroups(v.identityGroups),
          needsSurvivalAid: !!v.needsSurvivalAid,
          paymentPlatforms: this.crewId > 0
            ? serializePaymentPlatformsForSave(this.paymentPlatforms, this.platformOptions)
            : []
        },
        this.platformOptions
      );

      const result = await firstValueFrom(this.profileService.updateProfile(payload));
      if (!result.success || !result.profile) {
        this.toastService.error(result.message || 'Failed to save mutual aid preferences');
        return;
      }

      if (this.crewId > 0) {
        const estimate = Number(v.estimatedMonthlyContribution);
        if (Number.isFinite(estimate) && estimate >= 0) {
          const setupResult = await firstValueFrom(this.giftService.saveSeasonSetup(estimate));
          if (!setupResult.success) {
            this.toastService.error(setupResult.message || 'Saved, but estimated contribution failed to update.');
          }
        }
      }

      this.profile = result.profile;
      this.canToggleInNeedOff = result.profile.canToggleInNeedOff ?? true;
      this.inNeedToggleThreshold = result.profile.inNeedToggleThreshold ?? 0;
      this.syncPlatformOptions();
      this.patchFormFromProfile(result.profile);
      this.captureInitialState();
      this.toastService.success(result.message || 'Mutual aid preferences saved');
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
        this.canToggleInNeedOff = profile.canToggleInNeedOff ?? true;
        this.inNeedToggleThreshold = profile.inNeedToggleThreshold ?? 0;
        this.syncPlatformOptions();
        this.buildForm(profile);
        this.captureInitialState();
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
    this.form = this.fb.group({
      inNeedOfAid: [this.canToggleInNeedOff ? profile.inNeedOfAid : true],
      needsSurvivalAid: [profile.needsSurvivalAid],
      estimatedMonthlyContribution: [0, [Validators.min(0)]],
      emergencyLevel: [profile.emergencyLevel, [Validators.min(0), Validators.max(3)]],
      peopleRepresentedCount: [profile.peopleRepresentedCount ?? 1, [Validators.min(1), Validators.max(99)]],
      disabilityLevel: [profile.disabilityLevel ?? 0, [Validators.min(0), Validators.max(3)]],
      identityGroups: [normalizeIdentityGroups(profile.identityGroups)]
    });
    this.syncInNeedControl(this.canToggleInNeedOff ? profile.inNeedOfAid : true);
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
    if (this.crewId > 0) {
      this.loadSeasonEstimate();
    }
  }

  private patchFormFromProfile(profile: UserProfile) {
    this.form.patchValue({
      inNeedOfAid: profile.inNeedOfAid,
      emergencyLevel: profile.emergencyLevel,
      peopleRepresentedCount: profile.peopleRepresentedCount,
      disabilityLevel: profile.disabilityLevel,
      identityGroups: normalizeIdentityGroups(profile.identityGroups),
      needsSurvivalAid: profile.needsSurvivalAid
    });
    this.syncInNeedControl(profile.inNeedOfAid);
  }

  private loadSeasonEstimate() {
    this.giftService.getSeasonStatus().subscribe({
      next: status => {
        if (!this.form) return;
        const estimate = status.estimatedMonthlyContribution ?? 0;
        this.form.patchValue({ estimatedMonthlyContribution: estimate }, { emitEvent: false });
        if (this.initialFormValues && typeof this.initialFormValues === 'object') {
          this.initialFormValues = {
            ...(this.initialFormValues as Record<string, unknown>),
            estimatedMonthlyContribution: estimate
          };
        }
        this.updateSaveButton();
      }
    });
  }

  private syncInNeedControl(inNeedValue: boolean) {
    const ctrl = this.form?.get('inNeedOfAid');
    if (!ctrl) return;
    if (!this.canToggleInNeedOff) {
      ctrl.setValue(true, { emitEvent: false });
      ctrl.disable({ emitEvent: false });
      return;
    }
    ctrl.enable({ emitEvent: false });
    ctrl.setValue(!!inNeedValue, { emitEvent: false });
  }

  private loadPlatformOptions() {
    this.crewService.getPaymentPlatforms(false).subscribe({
      next: platforms => {
        this.platformOptions = mergePaymentPlatformOptions(platforms, this.profile?.paymentPlatforms ?? []);
      },
      error: () => this.toastService.error('Failed to load payment platforms')
    });
  }

  private syncPlatformOptions() {
    this.platformOptions = mergePaymentPlatformOptions(
      this.platformOptions,
      this.profile?.paymentPlatforms ?? []
    );
  }

  private captureInitialState() {
    if (!this.form || !this.profile) return;
    this.initialFormValues = this.form.getRawValue();
    this.initialPaymentPlatforms = this.serializePlatforms(this.profile.paymentPlatforms);
  }

  private hasChanges(): boolean {
    if (!this.form || !this.profile || this.initialFormValues === null) return false;
    const formChanged = formValuesChanged(this.form, this.initialFormValues);
    const platformsChanged = !valuesEqual(
      this.serializePlatforms(this.profile.paymentPlatforms),
      this.initialPaymentPlatforms
    );
    return formChanged || platformsChanged;
  }

  private serializePlatforms(platforms: PaymentPlatformAccount[]): PaymentPlatformSnapshot[] {
    return platforms
      .map(p => ({
        id: p.id,
        platformId: p.platformId,
        customPlatformName: p.customPlatformName?.trim() ?? '',
        handle: p.handle.trim(),
        isPreferred: !!p.isPreferred
      }))
      .sort((a, b) => a.id - b.id);
  }

  private updateSaveButton() {
    const paymentPlatformError = getPaymentPlatformValidationError(this.paymentPlatforms, this.crewId);
    this.saveButton = {
      label: 'Save',
      type: 'primary',
      disabled: !this.form
        || this.isLoading
        || this.isSaving
        || this.form.invalid
        || !!paymentPlatformError
        || !this.hasChanges(),
      onClick: () => void this.onSave()
    };
  }
}
