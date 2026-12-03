import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { RecoveryKeyDisplayComponent } from '../../../components/recovery-key-display/recovery-key-display.component';
import { CryptoUnlockDialogComponent } from '../../../components/crypto-unlock-dialog/crypto-unlock-dialog.component';
import { AuthService } from '../../../services/auth.service';
import { ToastService } from '../../../components/toast/toast.component';
import { CryptoSessionService } from '../../../services/crypto/crypto-session.service';
import { generateRecoveryPhrase } from '../../../services/crypto/recovery-key.util';

@Component({
  selector: 'app-profile-encryption',
  standalone: true,
  imports: [
    CommonModule,
    PageLayoutComponent,
    RecoveryKeyDisplayComponent,
    CryptoUnlockDialogComponent
  ],
  templateUrl: './profile-encryption.component.html',
  styleUrls: ['../profile-panel.css']
})
export class ProfileEncryptionComponent implements OnInit {
  backButton!: ActionBarButton;
  encryptionUnlocked = false;
  encryptionToggleBusy = false;
  showUnlockDialog = false;
  showRecoveryKeyModal = false;
  pendingRecoveryPhrase = '';
  rotatingRecoveryKey = false;

  private navigation = inject(NavigationService);
  private authService = inject(AuthService);
  private cryptoSession = inject(CryptoSessionService);
  private toastService = inject(ToastService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/profile/user']);
    this.encryptionUnlocked = this.cryptoSession.isUnlocked();
    this.cryptoSession.unlocked$.subscribe(unlocked => {
      this.encryptionUnlocked = unlocked;
      if (unlocked) {
        this.showUnlockDialog = false;
      }
    });
  }

  async onEncryptionUnlockedToggle(event: Event) {
    const input = event.target as HTMLInputElement;
    const wantsUnlocked = input.checked;

    if (wantsUnlocked) {
      if (this.encryptionUnlocked) {
        const phrase = this.authService.getSessionRecoveryPhrase();
        if (phrase) {
          this.encryptionToggleBusy = true;
          try {
            await this.authService.unlockWithRecoveryPhrase(phrase, true);
            this.toastService.success('Recovery key saved on this device.');
          } catch {
            this.toastService.error('Could not save the recovery key on this device.');
          } finally {
            this.encryptionToggleBusy = false;
          }
        }
        return;
      }

      this.showUnlockDialog = true;
      return;
    }

    this.encryptionToggleBusy = true;
    try {
      this.authService.lockEncryptionOnThisDevice();
      this.toastService.success('Encryption locked. Recovery key removed from this device.');
    } finally {
      this.encryptionToggleBusy = false;
    }
  }

  onEncryptionUnlockDialogCompleted() {
    this.showUnlockDialog = false;
  }

  async startRecoveryKeyRotation() {
    if (!this.encryptionUnlocked || this.rotatingRecoveryKey) {
      this.toastService.error('Unlock encryption before changing your recovery key.');
      return;
    }

    this.rotatingRecoveryKey = true;
    try {
      this.pendingRecoveryPhrase = generateRecoveryPhrase();
      this.showRecoveryKeyModal = true;
    } catch {
      this.toastService.error('Failed to generate a new recovery key.');
    } finally {
      this.rotatingRecoveryKey = false;
    }
  }

  async onRecoveryKeyRotationConfirmed(result: { rememberOnDevice: boolean }) {
    if (!this.pendingRecoveryPhrase) return;

    try {
      await this.authService.rotateRecoveryPhrase(this.pendingRecoveryPhrase);
      await this.authService.unlockWithRecoveryPhrase(
        this.pendingRecoveryPhrase,
        result.rememberOnDevice
      );
      this.pendingRecoveryPhrase = '';
      this.showRecoveryKeyModal = false;
      this.toastService.success('Recovery key updated. Store the new key safely; the old one no longer works.');
    } catch {
      this.toastService.error('Failed to update recovery key.');
    }
  }
}
