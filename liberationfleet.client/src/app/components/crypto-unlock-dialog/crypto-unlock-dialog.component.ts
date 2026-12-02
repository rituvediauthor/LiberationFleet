import { Component, EventEmitter, Input, OnChanges, Output, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { AuthService } from '../../services/auth.service';
import { SavedRecoveryPhraseService } from '../../services/saved-recovery-phrase.service';
import { ToastService } from '../toast/toast.component';
import { AccessibleDialogDirective } from '../../directives/accessible-dialog.directive';

@Component({
  selector: 'app-crypto-unlock-dialog',
  standalone: true,
  imports: [CommonModule, FormsModule, AccessibleDialogDirective],
  templateUrl: './crypto-unlock-dialog.component.html',
  styleUrl: './crypto-unlock-dialog.component.css'
})
export class CryptoUnlockDialogComponent implements OnChanges {
  @Input() visible = false;
  @Output() unlocked = new EventEmitter<void>();

  recoveryPhrase = '';
  rememberOnDevice = false;
  unlocking = false;

  private authService = inject(AuthService);
  private router = inject(Router);
  private toastService = inject(ToastService);
  private savedRecoveryPhrase = inject(SavedRecoveryPhraseService);

  ngOnChanges(): void {
    if (this.visible) {
      this.rememberOnDevice = this.savedRecoveryPhrase.isSaveEnabled();
    }
  }

  async onUnlock() {
    if (this.unlocking || !this.recoveryPhrase.trim()) {
      return;
    }

    this.unlocking = true;
    try {
      await this.authService.unlockWithRecoveryPhrase(this.recoveryPhrase, this.rememberOnDevice);
      this.recoveryPhrase = '';
      this.toastService.success('Encryption unlocked');
      this.unlocked.emit();
    } catch (error: unknown) {
      const message = error instanceof Error
        ? error.message
        : 'Invalid recovery key. Check all 12 words and try again.';
      this.toastService.error(message, undefined, { bypassPause: true });
    } finally {
      this.unlocking = false;
    }
  }

  onPhraseEnter(event: Event): void {
    event.preventDefault();
    this.dismissKeyboard();
  }

  onChromePointer(event: Event): void {
    const target = event.target as HTMLElement | null;
    if (target?.closest('textarea, input, button, label')) {
      return;
    }
    this.dismissKeyboard();
  }

  dismissKeyboard(): void {
    const active = document.activeElement;
    if (active instanceof HTMLElement) {
      active.blur();
    }
  }

  onLogout() {
    if (this.unlocking) {
      return;
    }

    this.recoveryPhrase = '';
    this.authService.logout();
    void this.router.navigate(['/sign-in']);
  }
}
