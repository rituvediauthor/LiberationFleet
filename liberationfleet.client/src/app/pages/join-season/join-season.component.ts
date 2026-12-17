import { Component, ElementRef, inject, OnInit, ViewChild } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  AbstractControl,
  FormBuilder,
  FormGroup,
  FormsModule,
  ReactiveFormsModule,
  ValidationErrors,
  Validators
} from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../components/page-layout/page-layout.component';
import { PaymentPlatformEditorComponent } from '../../components/payment-platform-editor/payment-platform-editor.component';
import { IdentityGroupsEditorComponent } from '../../components/identity-groups-editor/identity-groups-editor.component';
import { GiftService } from '../../services/gift.service';
import { ProfileService } from '../../services/profile.service';
import { ToastService } from '../../components/toast/toast.component';
import { GiftLogEntry } from '../../models/gift.model';
import { CrewService } from '../../services/crew.service';
import { PaymentPlatformAccount, UserProfile } from '../../models/profile.model';
import { PaymentPlatformOption } from '../../models/gift.model';
import { mergePaymentPlatformOptions } from '../../utils/payment-platform-options.util';
import { isControlInvalidForA11y } from '../../utils/a11y-form.util';
import { normalizeIdentityGroups } from '../../utils/identity-groups.util';
import { extractHttpErrorMessage } from '../../utils/http-error.util';
import { EMERGENCY_LEVEL_HINT } from '../../constants/emergency-level';

/** Allows 0; rejects empty/NaN/negative. */
function nonNegativeAmountValidator(control: AbstractControl): ValidationErrors | null {
  const raw = control.value;
  if (raw === null || raw === undefined || raw === '') {
    return { required: true };
  }
  const n = typeof raw === 'number' ? raw : Number(raw);
  if (!Number.isFinite(n) || n < 0) {
    return { min: { min: 0, actual: n } };
  }
  return null;
}

@Component({
  selector: 'app-join-season',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    ReactiveFormsModule,
    PageLayoutComponent,
    PaymentPlatformEditorComponent,
    IdentityGroupsEditorComponent
  ],
  templateUrl: './join-season.component.html',
  styleUrl: './join-season.component.css'
})
export class JoinSeasonComponent implements OnInit {
  @ViewChild('logContainer') logContainer?: ElementRef<HTMLDivElement>;

  readonly emergencyLevelHint = EMERGENCY_LEVEL_HINT;
  form!: FormGroup;
  profile: UserProfile | null = null;
  platformOptions: PaymentPlatformOption[] = [];
  private basePlatformOptions: PaymentPlatformOption[] = [];
  entries: GiftLogEntry[] = [];
  loading = true;
  isSubmitting = false;
  canToggleInNeedOff = true;
  inNeedToggleThreshold = 0;
  backButton!: ActionBarButton;
  readyButton!: ActionBarButton;

  private fb = inject(FormBuilder);
  private router = inject(Router);

  private navigation = inject(NavigationService);
  private crewService = inject(CrewService);
  private giftService = inject(GiftService);
  private profileService = inject(ProfileService);
  private toastService = inject(ToastService);

  ngOnInit() {
    this.form = this.fb.group({
      inNeedOfAid: [true],
      needsSurvivalAid: [false],
      estimatedMonthlyContribution: [0, [nonNegativeAmountValidator]],
      emergencyLevel: [0, [Validators.min(0), Validators.max(3)]],
      peopleRepresentedCount: [1, [Validators.min(1), Validators.max(99)]],
      disabilityLevel: [0, [Validators.min(0), Validators.max(3)]],
      identityGroups: [[]]
    });

    this.backButton = this.navigation.createBackButton(['/app/crew']);

    this.updateReadyButton();

    this.giftService.getSeasonStatus().subscribe({
      next: status => {
        if (!status.seasonStarted) {
          if (this.isOnJoinSeasonRoute()) {
            void this.router.navigate(['/app/crew/season-setup'], { replaceUrl: true });
          }
        } else if (status.userInSeason) {
          if (this.isOnJoinSeasonRoute()) {
            void this.router.navigate(['/app/crew/battle-quarters'], { replaceUrl: true });
          }
        }
      }
    });

    this.crewService.getPaymentPlatforms(true).subscribe({
      next: platforms => {
        this.basePlatformOptions = platforms;
        this.syncPlatformOptions();
      }
    });

    this.giftService.getLogs().subscribe({
      next: page => {
        this.entries = page.items;
        setTimeout(() => this.scrollToBottom(), 0);
      }
    });

    this.profileService.getProfile().subscribe({
      next: profile => {
        this.profile = profile;
        this.canToggleInNeedOff = profile.canToggleInNeedOff ?? true;
        this.inNeedToggleThreshold = profile.inNeedToggleThreshold ?? 0;
        this.form.patchValue({
          inNeedOfAid: this.canToggleInNeedOff ? !!profile.inNeedOfAid : true,
          needsSurvivalAid: !!profile.needsSurvivalAid,
          emergencyLevel: profile.emergencyLevel ?? 0,
          peopleRepresentedCount: profile.peopleRepresentedCount ?? 1,
          disabilityLevel: profile.disabilityLevel ?? 0,
          identityGroups: normalizeIdentityGroups(profile.identityGroups)
        });
        this.syncInNeedControl(profile.inNeedOfAid);
        this.syncPlatformOptions();
        this.loading = false;
        this.updateReadyButton();
      },
      error: () => {
        this.loading = false;
        this.toastService.error('Failed to load profile');
      }
    });

    this.form.statusChanges.subscribe(() => this.updateReadyButton());
    this.form.valueChanges.subscribe(() => this.updateReadyButton());
  }

  get paymentPlatforms(): PaymentPlatformAccount[] {
    return this.profile?.paymentPlatforms ?? [];
  }

  isInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.form.get(controlName));
  }

  addPaymentPlatform() {
    if (!this.profile) return;
    this.profileService.addPaymentPlatform(this.profile, this.platformOptions);
    this.updateReadyButton();
  }

  removePaymentPlatform(accountId: number) {
    if (!this.profile) return;
    this.profileService.removePaymentPlatform(this.profile, accountId);
    this.updateReadyButton();
  }

  onPaymentPlatformChange() {
    this.updateReadyButton();
  }

  onIdentityGroupsChange(groups: string[]) {
    this.form.patchValue({ identityGroups: normalizeIdentityGroups(groups) });
    this.updateReadyButton();
  }

  formatTimestamp(date: Date): string {
    return new Date(date).toLocaleString(undefined, {
      month: 'short',
      day: 'numeric',
      hour: 'numeric',
      minute: '2-digit'
    });
  }

  private scrollToBottom() {
    const el = this.logContainer?.nativeElement;
    if (el) {
      el.scrollTop = el.scrollHeight;
    }
  }

  private updateReadyButton() {
    const hasPlatforms = this.paymentPlatforms.length > 0
      && this.paymentPlatforms.every(p => {
        const hasHandle = !!p.handle.trim();
        const hasPlatform = p.platformId > 0 || !!p.customPlatformName?.trim();
        return hasHandle && hasPlatform;
      });
    const disabled = this.isSubmitting || this.form.invalid || !hasPlatforms;
    this.readyButton = {
      label: 'Ready',
      type: 'primary',
      disabled,
      onClick: () => this.onReady()
    };
  }

  onReady() {
    if (!this.profile || this.form.invalid || this.isSubmitting) return;

    this.isSubmitting = true;
    this.updateReadyButton();
    const v = this.form.getRawValue();
    const estimate = Number(v.estimatedMonthlyContribution);
    if (!Number.isFinite(estimate) || estimate < 0) {
      this.toastService.error('Enter an estimated monthly contribution of $0 or more.');
      this.isSubmitting = false;
      this.updateReadyButton();
      return;
    }

    this.profile = {
      ...this.profile,
      inNeedOfAid: this.canToggleInNeedOff ? !!v.inNeedOfAid : true,
      needsSurvivalAid: !!v.needsSurvivalAid,
      emergencyLevel: Number(v.emergencyLevel),
      peopleRepresentedCount: Number(v.peopleRepresentedCount),
      disabilityLevel: Number(v.disabilityLevel),
      identityGroups: normalizeIdentityGroups(v.identityGroups)
    };

    this.profileService.saveProfile(this.profile).subscribe({
      next: saveResult => {
        if (!saveResult.success) {
          this.toastService.error(saveResult.message || 'Failed to save profile');
          this.isSubmitting = false;
          this.updateReadyButton();
          return;
        }

        if (saveResult.profile) {
          this.profile = saveResult.profile;
          this.syncPlatformOptions();
        }

        this.giftService.saveSeasonSetup(estimate).subscribe({
          next: setupResult => {
            if (!setupResult.success) {
              this.toastService.error(setupResult.message);
              this.isSubmitting = false;
              this.updateReadyButton();
              return;
            }

            this.giftService.markSeasonReady().subscribe({
              next: result => {
                this.isSubmitting = false;
                if (!result.success) {
                  this.toastService.error(result.message);
                  this.updateReadyButton();
                  return;
                }
                this.toastService.success(result.message);
                // Drop cached membership so Battle Quarters / Crew Support reflect in-season state.
                this.crewService.clearMembershipCache();
                if (this.isOnJoinSeasonRoute()) {
                  void this.router.navigate(['/app/crew/battle-quarters'], { replaceUrl: true });
                }
              },
              error: (err) => {
                this.isSubmitting = false;
                this.toastService.error(extractHttpErrorMessage(err, 'Failed to join season'));
                this.updateReadyButton();
              }
            });
          },
          error: (err) => {
            this.isSubmitting = false;
            this.toastService.error(extractHttpErrorMessage(err, 'Failed to save season setup'));
            this.updateReadyButton();
          }
        });
      },
      error: (err) => {
        this.isSubmitting = false;
        this.toastService.error(extractHttpErrorMessage(err, 'Failed to save profile'));
        this.updateReadyButton();
      }
    });
  }

  private isOnJoinSeasonRoute(): boolean {
    return this.router.url.split('?')[0] === '/app/crew/join-season';
  }

  private syncPlatformOptions() {
    this.platformOptions = mergePaymentPlatformOptions(
      this.basePlatformOptions,
      this.profile?.paymentPlatforms ?? []
    );
  }

  private syncInNeedControl(currentValue: boolean) {
    const control = this.form.get('inNeedOfAid');
    if (!control) {
      return;
    }
    if (!this.canToggleInNeedOff) {
      control.setValue(true, { emitEvent: false });
      control.disable({ emitEvent: false });
      return;
    }
    control.enable({ emitEvent: false });
    control.setValue(!!currentValue, { emitEvent: false });
  }
}
