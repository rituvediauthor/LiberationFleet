import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { DeleteAccountDialogComponent } from '../../../components/delete-account-dialog/delete-account-dialog.component';
import { AuthService } from '../../../services/auth.service';
import { SecurityService } from '../../../services/security.service';
import { ToastService } from '../../../components/toast/toast.component';
import { extractProfileErrorMessage } from '../../../utils/update-profile-request.util';

@Component({
  selector: 'app-profile-danger',
  standalone: true,
  imports: [CommonModule, PageLayoutComponent, DeleteAccountDialogComponent],
  templateUrl: './profile-danger.component.html',
  styleUrls: ['../profile-panel.css']
})
export class ProfileDangerComponent implements OnInit {
  backButton!: ActionBarButton;
  showDeleteAccountDialog = false;
  deletingAccount = false;
  deleteAccountError = '';

  private router = inject(Router);
  private navigation = inject(NavigationService);
  private authService = inject(AuthService);
  private securityService = inject(SecurityService);
  private toastService = inject(ToastService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/profile/user']);
  }

  openDeleteAccountDialog() {
    this.deleteAccountError = '';
    this.deletingAccount = false;
    this.showDeleteAccountDialog = true;
  }

  onDeleteAccountDismissed() {
    if (this.deletingAccount) return;
    this.showDeleteAccountDialog = false;
    this.deleteAccountError = '';
  }

  async onDeleteAccountConfirmed(password: string) {
    if (this.deletingAccount) return;

    this.deletingAccount = true;
    this.deleteAccountError = '';

    try {
      const result = await firstValueFrom(
        this.securityService.deleteAccount({ currentPassword: password })
      );

      if (!result.success) {
        this.deleteAccountError = result.message || 'Failed to delete account.';
        return;
      }

      this.showDeleteAccountDialog = false;
      this.toastService.success(result.message || 'Your account has been deleted.');
      this.authService.logout();
      await this.router.navigate(['/sign-in']);
    } catch (error) {
      this.deleteAccountError = extractProfileErrorMessage(
        error as { error?: { message?: string; errors?: Record<string, string[]> } }
      );
    } finally {
      this.deletingAccount = false;
    }
  }
}
