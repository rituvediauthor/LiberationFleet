import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { firstValueFrom } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ProposalAttachmentPickerComponent } from '../../../components/proposal-attachment-picker/proposal-attachment-picker.component';
import { ProfileService } from '../../../services/profile.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CryptoSessionService } from '../../../services/crypto/crypto-session.service';
import { ProposalCryptoService } from '../../../services/crypto/proposal-crypto.service';
import { EncryptedImageCacheService } from '../../../services/encrypted-image-cache.service';
import { UserProfile } from '../../../models/profile.model';
import { PendingAttachment } from '../../../models/proposal.model';
import { pendingAttachmentsAllowSubmit } from '../../../utils/pending-attachment.util';
import {
  buildUpdateProfileRequest,
  extractProfileErrorMessage
} from '../../../utils/update-profile-request.util';

@Component({
  selector: 'app-profile-picture',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent, ProposalAttachmentPickerComponent],
  templateUrl: './profile-picture.component.html',
  styleUrls: ['../profile-panel.css']
})
export class ProfilePictureComponent implements OnInit {
  profile: UserProfile | null = null;
  isLoading = true;
  isSaving = false;
  loadError = '';
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;
  encryptionUnlocked = false;
  avatarAttachments: PendingAttachment[] = [];
  avatarResourceId: string | null = null;
  avatarPreviewUrl: string | null = null;
  private initialAvatarResourceId: string | null = null;

  private navigation = inject(NavigationService);
  private profileService = inject(ProfileService);
  private cryptoSession = inject(CryptoSessionService);
  private proposalCrypto = inject(ProposalCryptoService);
  private images = inject(EncryptedImageCacheService);
  private toastService = inject(ToastService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/profile/user']);
    this.updateSaveButton();
    this.encryptionUnlocked = this.cryptoSession.isUnlocked();
    this.cryptoSession.unlocked$.subscribe(unlocked => {
      this.encryptionUnlocked = unlocked;
      void this.refreshAvatarPreview();
      this.updateSaveButton();
    });
    this.loadProfile();
  }

  get canEditAvatar(): boolean {
    return this.encryptionUnlocked;
  }

  get displayAvatarUrl(): string | null {
    return this.avatarAttachments[0]?.previewUrl ?? this.avatarPreviewUrl;
  }

  clearAvatar() {
    this.avatarAttachments = [];
    this.avatarResourceId = null;
    this.avatarPreviewUrl = null;
    this.updateSaveButton();
  }

  onAvatarAttachmentsChange() {
    this.updateSaveButton();
  }

  async onSave() {
    if (!this.profile || this.isSaving || !this.hasChanges()) return;

    if (this.avatarAttachments.length > 0 && !this.canEditAvatar) {
      this.toastService.error('Unlock encryption before uploading an avatar.');
      return;
    }

    this.isSaving = true;
    this.updateSaveButton();
    const previousId = this.initialAvatarResourceId;

    try {
      let avatarResourceId = this.avatarResourceId;
      if (this.avatarAttachments.length > 0) {
        avatarResourceId = await this.proposalCrypto.uploadImageAttachment(
          {},
          this.avatarAttachments[0],
          'ProfileAvatar'
        );
        this.avatarResourceId = avatarResourceId;
        this.avatarPreviewUrl = this.avatarAttachments[0].previewUrl ?? this.avatarPreviewUrl;
        this.avatarAttachments = [];
      }

      const result = await firstValueFrom(
        this.profileService.updateProfile(
          buildUpdateProfileRequest(this.profile, { avatarResourceId })
        )
      );

      if (!result.success || !result.profile) {
        this.toastService.error(result.message || 'Failed to save profile picture');
        return;
      }

      if (avatarResourceId) {
        this.images.invalidate(avatarResourceId, 'ProfileAvatar');
      }
      if (previousId && previousId !== avatarResourceId) {
        this.images.invalidate(previousId, 'ProfileAvatar');
      }

      this.profile = result.profile;
      this.avatarResourceId = result.profile.avatarResourceId ?? null;
      this.initialAvatarResourceId = this.avatarResourceId;
      void this.refreshAvatarPreview();
      this.toastService.success(result.message || 'Profile picture saved');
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
        this.avatarResourceId = profile.avatarResourceId ?? null;
        this.initialAvatarResourceId = this.avatarResourceId;
        void this.refreshAvatarPreview();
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

  private async refreshAvatarPreview() {
    if (!this.avatarResourceId || !this.encryptionUnlocked) {
      if (!this.avatarAttachments.length) {
        this.avatarPreviewUrl = null;
      }
      return;
    }

    this.avatarPreviewUrl = await this.images.getDataUrl(
      {},
      this.avatarResourceId,
      'ProfileAvatar'
    );
  }

  private hasChanges(): boolean {
    return this.avatarAttachments.length > 0
      || (this.avatarResourceId ?? null) !== (this.initialAvatarResourceId ?? null);
  }

  private updateSaveButton() {
    this.saveButton = {
      label: 'Save',
      type: 'primary',
      disabled: this.isLoading
        || this.isSaving
        || !pendingAttachmentsAllowSubmit(this.avatarAttachments)
        || !this.hasChanges(),
      onClick: () => void this.onSave()
    };
  }
}
