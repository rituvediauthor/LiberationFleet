import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { NavigationService } from '../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../components/page-layout/page-layout.component';
import { SettingsPasswordDialogComponent } from '../../components/settings-password-dialog/settings-password-dialog.component';
import { ContentPreferenceService } from '../../services/content-preference.service';
import { SettingsLockService } from '../../services/settings-lock.service';
import { ToastService } from '../../components/toast/toast.component';
import {
  ADULT_CONTENT_PREFERENCE_OPTIONS,
  AdultContentPreference
} from '../../models/content-preference.model';
import { isNativeIos } from '../../utils/app-platform.util';

@Component({
  selector: 'app-content-settings',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent, SettingsPasswordDialogComponent],
  templateUrl: './content-settings.component.html',
  styleUrl: './content-settings.component.css'
})
export class ContentSettingsComponent implements OnInit {
  readonly options = ADULT_CONTENT_PREFERENCE_OPTIONS;
  selectedPreference: AdultContentPreference = 'Block';
  /** Last saved value; the iOS lock keys off this, not the unsaved selection. */
  savedPreference: AdultContentPreference = 'Block';
  readonly isIosApp = isNativeIos();
  loading = true;
  saving = false;
  errorMessage = '';
  showPasswordDialog = false;
  passwordDialogError = '';
  passwordDialogVerifying = false;
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;

  private router = inject(Router);


  private navigation = inject(NavigationService);
  private contentPreferenceService = inject(ContentPreferenceService);
  private settingsLockService = inject(SettingsLockService);
  private toastService = inject(ToastService);

  ngOnInit() {
    this.backButton = this.navigation.createBackButton(['/app/profile/preferences']);

    this.updateSaveButton();
    this.loadPreferences();
  }

  /**
   * App Store 1.1: like Bluesky, the iOS app can turn adult content off but not on;
   * enabling it is only possible from the website.
   */
  get adultContentLockedOnIos(): boolean {
    return this.isIosApp && this.savedPreference === 'Block';
  }

  isOptionDisabled(value: AdultContentPreference): boolean {
    return this.adultContentLockedOnIos && value !== 'Block';
  }

  onPreferenceChange(value: string) {
    if (this.isOptionDisabled(value as AdultContentPreference)) {
      return;
    }
    this.selectedPreference = value as AdultContentPreference;
    this.updateSaveButton();
  }

  onSave() {
    if (this.saving) {
      return;
    }

    void this.beginSave();
  }

  onPasswordDialogConfirmed(password: string) {
    this.passwordDialogVerifying = true;
    this.passwordDialogError = '';

    void this.settingsLockService.verifyPassword(password).then(result => {
      this.passwordDialogVerifying = false;
      if (!result.success) {
        this.passwordDialogError = result.message || 'Incorrect settings password.';
        return;
      }

      this.showPasswordDialog = false;
      this.performSave(password);
    });
  }

  onPasswordDialogDismissed() {
    this.showPasswordDialog = false;
    this.passwordDialogError = '';
    this.passwordDialogVerifying = false;
  }

  private async beginSave() {
    const lockEnabled = await this.settingsLockService.isLockEnabled();
    if (lockEnabled) {
      this.showPasswordDialog = true;
      return;
    }

    this.performSave();
  }

  private performSave(settingsPassword?: string) {
    if (this.isOptionDisabled(this.selectedPreference)) {
      return;
    }
    this.saving = true;
    this.updateSaveButton();
    this.contentPreferenceService.updatePreferences({
      adultContentPreference: this.selectedPreference,
      settingsPassword
    }).subscribe({
      next: response => {
        this.saving = false;
        if (response.success) {
          this.savedPreference = this.selectedPreference;
          this.toastService.success(response.message || 'Content preferences saved');
        } else {
          this.toastService.error(response.message || 'Failed to save preferences');
        }
        this.updateSaveButton();
      },
      error: () => {
        this.saving = false;
        this.toastService.error('Failed to save preferences');
        this.updateSaveButton();
      }
    });
  }

  private loadPreferences() {
    this.loading = true;
    this.contentPreferenceService.getPreferences().subscribe({
      next: response => {
        if (response.success && response.preferences) {
          this.selectedPreference = response.preferences.adultContentPreference;
          this.savedPreference = this.selectedPreference;
        } else {
          this.errorMessage = response.message || 'Failed to load preferences';
        }
        this.loading = false;
        this.updateSaveButton();
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load preferences';
        this.updateSaveButton();
      }
    });
  }

  private updateSaveButton() {
    this.saveButton = {
      label: 'Save',
      type: 'primary',
      disabled: this.loading || this.saving,
      onClick: () => this.onSave()
    };
  }
}
