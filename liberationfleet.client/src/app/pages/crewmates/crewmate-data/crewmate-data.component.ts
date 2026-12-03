import { CommonModule } from '@angular/common';
import { Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { NavigationService } from '../../../services/navigation.service';
import { CrewmateService } from '../../../services/crewmate.service';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { ProfileService } from '../../../services/profile.service';
import { PaymentPlatformEditorComponent } from '../../../components/payment-platform-editor/payment-platform-editor.component';
import { CopyTextButtonComponent } from '../../../components/copy-text-button/copy-text-button.component';
import { CUSTOM_PLATFORM_OPTION_ID, PaymentPlatformAccount } from '../../../models/profile.model';
import { PaymentPlatformOption } from '../../../models/gift.model';
import { CrewmateProfile, ProposeCrewmateAidStatChangeItem } from '../../../models/crewmate.model';
import { formatIdentityGroupLabels } from '../../../utils/identity-groups.util';
import { EMERGENCY_LEVEL_HINT } from '../../../constants/emergency-level';

@Component({
  selector: 'app-crewmate-data',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    PageLayoutComponent,
    PaymentPlatformEditorComponent,
    CopyTextButtonComponent
  ],
  templateUrl: './crewmate-data.component.html',
  styleUrl: './crewmate-data.component.css'
})
export class CrewmateDataComponent implements OnInit {
  profile: CrewmateProfile | null = null;
  loading = true;
  actionLoading = false;
  errorMessage = '';
  userId = 0;
  identityGroupLabels: string[] = [];
  backButton!: ActionBarButton;
  primaryButton: ActionBarButton | null = null;
  readonly emergencyLevelHint = EMERGENCY_LEVEL_HINT;

  preferenceDraft = {
    inNeedOfAid: true,
    needsSurvivalAid: false,
    emergencyLevel: 0,
    disabilityLevel: 0,
    peopleRepresentedCount: 1
  };

  preferencePaymentPlatforms: PaymentPlatformAccount[] = [];
  platformOptions: PaymentPlatformOption[] = [];

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewmateService = inject(CrewmateService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private profileService = inject(ProfileService);

  get canEdit(): boolean {
    return !!this.profile?.canProposeAidStatEdits;
  }

  get votesInCrewProposalsDisplay(): string {
    return (this.profile?.votesInCrewProposals ?? true) ? 'Yes' : 'No';
  }

  get canDirectAidStatEdits(): boolean {
    return !!this.profile?.isPlaceholderMember && !!this.profile?.canManagePlaceholders;
  }

  ngOnInit(): void {
    this.userId = Number(this.route.snapshot.paramMap.get('id'));
    this.backButton = this.navigation.createBackButton(['/app/crew/crewmates', String(this.userId)]);

    if (!this.userId) {
      this.loading = false;
      this.errorMessage = 'Invalid crewmate.';
      return;
    }

    this.crewService.getPaymentPlatforms().subscribe({
      next: platforms => {
        this.platformOptions = platforms;
      }
    });

    this.loadProfile();
  }

  addPreferencePaymentPlatform(): void {
    this.preferencePaymentPlatforms = [
      ...this.preferencePaymentPlatforms,
      this.profileService.createPaymentPlatformAccount(this.platformOptions)
    ];
  }

  removePreferencePaymentPlatform(accountId: number): void {
    this.preferencePaymentPlatforms = this.preferencePaymentPlatforms.filter(
      account => account.id !== accountId
    );
  }

  setPreferredPreferencePlatform(accountId: number): void {
    this.preferencePaymentPlatforms = this.preferencePaymentPlatforms.map(account => ({
      ...account,
      isPreferred: account.id === accountId
    }));
  }

  onSave(): void {
    if (!this.profile || this.actionLoading || !this.canEdit) {
      return;
    }

    let changes: ProposeCrewmateAidStatChangeItem[];
    try {
      changes = this.buildPreferenceChanges();
    } catch (error) {
      this.toastService.error(error instanceof Error ? error.message : 'Invalid preference values.');
      return;
    }

    if (changes.length === 0) {
      this.toastService.error(
        this.canDirectAidStatEdits
          ? 'Change at least one value before saving.'
          : 'Change at least one value before proposing.'
      );
      return;
    }

    this.actionLoading = true;
    this.updateActionButtons();
    this.crewmateService.proposeAidStatChange(this.userId, changes).subscribe({
      next: response => {
        this.actionLoading = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to save crewmate data');
          if (response.proposalId) {
            void this.router.navigate(['/app/crew/proposals', response.proposalId]);
          }
          this.updateActionButtons();
          return;
        }

        this.toastService.success(
          response.message
            || (this.canDirectAidStatEdits
              ? 'Crewmate data saved'
              : 'Crewmate data proposal submitted')
        );
        if (response.proposalId) {
          void this.router.navigate(['/app/crew/proposals', response.proposalId]);
        } else {
          this.loadProfile();
        }
      },
      error: err => {
        this.actionLoading = false;
        const apiMessage =
          err?.error?.message
          || err?.error?.Message
          || (typeof err?.error === 'string' ? err.error : null);
        this.toastService.error(apiMessage || 'Failed to save crewmate data');
        this.updateActionButtons();
      }
    });
  }

  private loadProfile(): void {
    this.loading = true;
    this.errorMessage = '';
    this.crewmateService.getCrewmateProfile(this.userId).subscribe({
      next: response => {
        if (!response.success || !response.profile) {
          this.profile = null;
          this.errorMessage = response.message || 'Failed to load crewmate profile';
          this.primaryButton = null;
        } else {
          this.profile = response.profile;
          this.identityGroupLabels = formatIdentityGroupLabels(response.profile.identityGroups);
          this.syncPreferenceDraftFromProfile();
          this.updateActionButtons();
        }
        this.loading = false;
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crewmate profile';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private syncPreferenceDraftFromProfile(): void {
    if (!this.profile) {
      return;
    }

    this.preferenceDraft = {
      inNeedOfAid: !!this.profile.inNeedOfAid,
      needsSurvivalAid: !!this.profile.needsSurvivalAid,
      emergencyLevel: this.profile.emergencyLevel ?? 0,
      disabilityLevel: this.profile.disabilityLevel ?? 0,
      peopleRepresentedCount: this.profile.peopleRepresentedCount ?? 1
    };

    this.preferencePaymentPlatforms = (this.profile.paymentPlatforms ?? []).map((platform, index) => ({
      id: index + 1,
      platformId: platform.platformId,
      platform: platform.platformName,
      handle: platform.handle,
      isPreferred: !!platform.isPreferred
    }));
  }

  private updateActionButtons(): void {
    if (!this.canEdit) {
      this.primaryButton = null;
      return;
    }

    this.primaryButton = {
      label: this.canDirectAidStatEdits ? 'Save' : 'Propose changes',
      type: 'primary',
      disabled: this.actionLoading,
      onClick: () => this.onSave()
    };
  }

  private buildPreferenceChanges(): ProposeCrewmateAidStatChangeItem[] {
    if (!this.profile) {
      return [];
    }

    const changes: ProposeCrewmateAidStatChangeItem[] = [];

    if (!!this.preferenceDraft.inNeedOfAid !== !!this.profile.inNeedOfAid) {
      changes.push({
        field: 'InNeedOfAid',
        newValue: this.preferenceDraft.inNeedOfAid ? 'true' : 'false'
      });
    }

    if (!!this.preferenceDraft.needsSurvivalAid !== !!this.profile.needsSurvivalAid) {
      changes.push({
        field: 'NeedsSurvivalAid',
        newValue: this.preferenceDraft.needsSurvivalAid ? 'true' : 'false'
      });
    }

    const emergency = Number(this.preferenceDraft.emergencyLevel);
    if (!Number.isInteger(emergency) || emergency < 0 || emergency > 3) {
      throw new Error('Emergency level must be a whole number from 0 to 3.');
    }
    if (emergency !== (this.profile.emergencyLevel ?? 0)) {
      changes.push({ field: 'EmergencyLevel', newValue: String(emergency) });
    }

    const disability = Number(this.preferenceDraft.disabilityLevel);
    if (!Number.isInteger(disability) || disability < 0 || disability > 3) {
      throw new Error('Disability level must be a whole number from 0 to 3.');
    }
    if (disability !== (this.profile.disabilityLevel ?? 0)) {
      changes.push({ field: 'DisabilityLevel', newValue: String(disability) });
    }

    const people = Number(this.preferenceDraft.peopleRepresentedCount);
    if (!Number.isInteger(people) || people < 1 || people > 99) {
      throw new Error('People represented must be a whole number from 1 to 99.');
    }
    if (people !== (this.profile.peopleRepresentedCount ?? 1)) {
      changes.push({ field: 'PeopleRepresentedCount', newValue: String(people) });
    }

    if (this.platformsChanged()) {
      const platformsPayload = this.preferencePaymentPlatforms
        .filter(p => !!String(p.handle ?? '').trim())
        .map(p => ({
          platformId: Number(p.platformId) || 0,
          platformName: typeof p.platform === 'string' ? p.platform : undefined,
          customPlatformName:
            Number(p.platformId) === CUSTOM_PLATFORM_OPTION_ID
              ? (p.customPlatformName || undefined)
              : undefined,
          handle: String(p.handle).trim(),
          isPreferred: !!p.isPreferred
        }));

      changes.push({
        field: 'PaymentPlatforms',
        newValue: JSON.stringify(platformsPayload)
      });
    }

    return changes;
  }

  private platformsChanged(): boolean {
    if (!this.profile) {
      return false;
    }

    const current = [...(this.profile.paymentPlatforms ?? [])]
      .map(p => ({
        platformId: p.platformId,
        handle: (p.handle || '').trim(),
        isPreferred: !!p.isPreferred
      }))
      .sort((a, b) => a.platformId - b.platformId || a.handle.localeCompare(b.handle));

    const next = this.preferencePaymentPlatforms
      .filter(p => !!String(p.handle ?? '').trim())
      .map(p => ({
        platformId: Number(p.platformId) || 0,
        handle: String(p.handle).trim(),
        isPreferred: !!p.isPreferred
      }))
      .sort((a, b) => a.platformId - b.platformId || a.handle.localeCompare(b.handle));

    if (current.length !== next.length) {
      return true;
    }

    for (let i = 0; i < current.length; i++) {
      if (
        current[i].platformId !== next[i].platformId
        || current[i].handle !== next[i].handle
        || current[i].isPreferred !== next[i].isPreferred
      ) {
        return true;
      }
    }

    return false;
  }
}
