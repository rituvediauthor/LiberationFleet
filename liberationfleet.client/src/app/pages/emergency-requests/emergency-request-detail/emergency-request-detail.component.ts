import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ConfirmDialogComponent } from '../../../components/confirm-dialog/confirm-dialog.component';
import { CopyTextButtonComponent } from '../../../components/copy-text-button/copy-text-button.component';
import { EmergencyRequestService } from '../../../services/emergency-request.service';
import { CrewService } from '../../../services/crew.service';
import { ProfileService } from '../../../services/profile.service';
import { ToastService } from '../../../components/toast/toast.component';
import {
  EmergencyMiddlemanOption,
  EmergencyPlatformAccount,
  EmergencyRequestDetail
} from '../../../models/emergency-request.model';
import { PaymentPlatformOption } from '../../../models/gift.model';
import { NotificationContentService } from '../../../services/notification-content.service';
import { NotificationTargetDirective } from '../../../directives/notification-target.directive';
import {
  clearNotificationHighlightParams,
  readNotificationHighlightId
} from '../../../utils/notification-deep-link.util';

type ResponseMode = 'recordGift' | 'splitCycle';

interface PlatformInfoLabel {
  prefix: string;
  name: string;
  handle: string;
}

@Component({
  selector: 'app-emergency-request-detail',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    PageLayoutComponent,
    ConfirmDialogComponent,
    CopyTextButtonComponent,
    NotificationTargetDirective
  ],
  templateUrl: './emergency-request-detail.component.html',
  styleUrl: './emergency-request-detail.component.css'
})
export class EmergencyRequestDetailComponent implements OnInit {
  request: EmergencyRequestDetail | null = null;
  loading = true;
  errorMessage = '';
  submitting = false;
  showCloseConfirm = false;
  responseMode: ResponseMode = 'recordGift';
  platforms: PaymentPlatformOption[] = [];
  giverPlatformIds: number[] = [];
  backButton!: ActionBarButton;
  submitButton!: ActionBarButton;
  form!: FormGroup;
  highlightId: number | null = null;
  notifyPrefix = '';

  private route = inject(ActivatedRoute);
  private router = inject(Router);

  private navigation = inject(NavigationService);
  private notificationContent = inject(NotificationContentService);
  private fb = inject(FormBuilder);
  private emergencyRequestService = inject(EmergencyRequestService);
  private crewService = inject(CrewService);
  private profileService = inject(ProfileService);
  private toastService = inject(ToastService);
  requestId = 0;

  ngOnInit() {
    this.form = this.fb.group({
      amount: [''],
      paymentPlatformId: [''],
      middlemanId: ['']
    });

    this.backButton = this.navigation.createBackButton(['/app/crew/emergency-requests']);

    this.updateSubmitButton();
    this.form.valueChanges.subscribe(() => this.updateSubmitButton());

    this.requestId = Number(this.route.snapshot.paramMap.get('id'));
    if (!this.requestId) {
      this.loading = false;
      this.errorMessage = 'Invalid emergency request.';
      return;
    }

    this.highlightId = readNotificationHighlightId(this.route);
    clearNotificationHighlightParams(this.router, this.route);
    if (this.highlightId == null && this.navigation.cameFromNotifications()) {
      this.highlightId = this.requestId;
    }
    this.notifyPrefix = `/app/crew/emergency-requests/${this.requestId}`;
    this.notificationContent.markVisited(this.notifyPrefix, this.requestId);

    this.crewService.getPaymentPlatforms().subscribe({
      next: platforms => {
        this.platforms = platforms;
      }
    });

    this.profileService.getProfile().subscribe({
      next: profile => {
        this.giverPlatformIds = profile.paymentPlatforms.map(p => p.platformId).filter(id => id > 0);
      }
    });

    this.loadDetail();
  }

  setResponseMode(mode: ResponseMode) {
    if (mode === 'splitCycle' && this.request && !this.request.canViewerSplitCycle) {
      return;
    }
    this.responseMode = mode;
    this.updateSubmitButton();
  }

  platformOptions(): PaymentPlatformOption[] {
    if (!this.request) return [];
    const commonIds = this.request.commonPlatforms
      .filter(p => p.isSharedWithViewer)
      .map(p => p.platformId);
    return this.platforms.filter(p => commonIds.includes(p.id));
  }

  needsMiddleman(): boolean {
    return this.platformOptions().length === 0 && (this.request?.middlemanOptions.length ?? 0) > 0;
  }

  selectedMiddleman(): EmergencyMiddlemanOption | undefined {
    if (!this.request) return undefined;
    const middlemanId = Number(this.form.get('middlemanId')?.value);
    if (!middlemanId) return undefined;
    return this.request.middlemanOptions.find(mm => mm.userId === middlemanId);
  }

  middlemanPlatformOptions(): PaymentPlatformOption[] {
    const option = this.selectedMiddleman();
    if (!option?.commonPlatformIds?.length) {
      return [];
    }
    return this.platforms.filter(p => option.commonPlatformIds.includes(p.id));
  }

  /** Platforms shown for gift recording: direct common platforms, or middleman commons. */
  giftPlatformOptions(): PaymentPlatformOption[] {
    const direct = this.platformOptions();
    if (direct.length > 0) {
      return direct;
    }
    return this.middlemanPlatformOptions();
  }

  hasNoViableMeans(): boolean {
    if (!this.request || this.request.isSelfRequest) {
      return false;
    }
    return this.platformOptions().length === 0 && (this.request.middlemanOptions?.length ?? 0) === 0;
  }

  platformInfoLabel(): PlatformInfoLabel | null {
    if (!this.request || this.request.isSelfRequest || this.responseMode !== 'recordGift') {
      return null;
    }

    const platformId = Number(this.form.get('paymentPlatformId')?.value);
    if (platformId > 0) {
      const selected = this.lookupSelectedPlatformAccount(platformId);
      if (selected) {
        return { prefix: 'Selected', name: selected.name, handle: selected.handle };
      }
      const platform = this.platforms.find(p => p.id === platformId);
      if (platform) {
        return { prefix: 'Selected', name: platform.name, handle: '' };
      }
    }

    const preferred = this.request.commonPlatforms.find(p => p.isPreferred)
      ?? this.request.commonPlatforms[0];
    if (preferred?.handle) {
      return {
        prefix: preferred.isSharedWithViewer ? 'Preferred' : 'Preferred (intermediary may be needed)',
        name: preferred.platformName,
        handle: preferred.handle
      };
    }

    return null;
  }

  private lookupSelectedPlatformAccount(platformId: number): EmergencyPlatformAccount | undefined {
    if (this.needsMiddleman()) {
      return this.selectedMiddleman()?.platformAccounts
        ?.find(account => account.platformId === platformId);
    }

    const direct = this.request?.commonPlatforms.find(
      p => p.platformId === platformId && p.isSharedWithViewer
    );
    if (!direct) {
      return undefined;
    }
    return {
      platformId: direct.platformId,
      name: direct.platformName,
      handle: direct.handle
    };
  }

  onMiddlemanChange() {
    const options = this.middlemanPlatformOptions();
    const current = Number(this.form.get('paymentPlatformId')?.value);
    const next = options.some(p => p.id === current) ? current : (options[0]?.id ?? '');
    this.form.patchValue({ paymentPlatformId: next });
    this.updateSubmitButton();
  }

  onAlreadyLogged() {
    if (!this.request || this.submitting || this.request.isSelfRequest) return;
    const amount = Number(this.form.get('amount')?.value);
    if (amount <= 0) {
      this.toastService.error('Enter an amount for the gift you already logged.');
      return;
    }

    this.submitting = true;
    this.updateSubmitButton();
    this.emergencyRequestService.markAlreadyLogged(this.requestId, amount).subscribe({
      next: result => this.handleSubmitResult(result),
      error: error => this.handleSubmitError(error)
    });
  }

  onConfirmClose() {
    this.showCloseConfirm = false;
    if (!this.request || this.submitting || !this.request.isSelfRequest) {
      return;
    }

    this.submitting = true;
    this.updateSubmitButton();
    this.emergencyRequestService.cancel(this.requestId).subscribe({
      next: result => {
        if (result.success) {
          this.toastService.success(result.message || 'Emergency request closed.');
          this.router.navigate(['/app/crew/emergency-requests']);
          return;
        }
        this.toastService.error(result.message || 'Failed to close request');
        this.submitting = false;
        this.updateSubmitButton();
      },
      error: error => {
        this.toastService.error(error?.error?.message || 'Failed to close request');
        this.submitting = false;
        this.updateSubmitButton();
      }
    });
  }

  onDismissCloseConfirm() {
    this.showCloseConfirm = false;
  }

  private loadDetail() {
    this.emergencyRequestService.getDetail(this.requestId).subscribe({
      next: response => {
        if (!response.success || !response.request) {
          this.errorMessage = response.message || 'Emergency request not found.';
          this.request = null;
        } else {
          this.request = response.request;
          const defaultMiddlemanId = this.needsMiddleman() && this.request.middlemanOptions.length === 1
            ? this.request.middlemanOptions[0].userId
            : '';
          if (defaultMiddlemanId) {
            this.form.patchValue({ middlemanId: defaultMiddlemanId }, { emitEvent: false });
          } else {
            this.form.patchValue({ middlemanId: '' }, { emitEvent: false });
          }
          const defaultPlatform = this.giftPlatformOptions()[0]?.id ?? '';
          this.form.patchValue({ paymentPlatformId: defaultPlatform });
        }
        this.loading = false;
        this.updateSubmitButton();
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load emergency request.';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private updateSubmitButton() {
    if (this.request?.isSelfRequest && this.request.status === 'Open') {
      this.submitButton = {
        label: 'Close Request',
        type: 'primary',
        disabled: this.submitting,
        onClick: () => {
          this.showCloseConfirm = true;
        }
      };
      return;
    }

    const disabled = this.submitting
      || !this.request
      || this.request.isSelfRequest
      || this.request.status !== 'Open'
      || !this.canSubmit();
    this.submitButton = {
      label: this.responseMode === 'splitCycle' ? 'Submit Split' : 'Record Gift',
      type: 'primary',
      disabled,
      onClick: () => this.onSubmit()
    };
  }

  private canSubmit(): boolean {
    const amount = Number(this.form.get('amount')?.value);
    if (amount <= 0) return false;
    if (this.responseMode === 'splitCycle') {
      if (!this.request?.canViewerSplitCycle) return false;
      return amount <= this.request.viewerSplitMaxAmount;
    }

    const platformId = Number(this.form.get('paymentPlatformId')?.value);
    if (this.needsMiddleman()) {
      const middlemanId = Number(this.form.get('middlemanId')?.value);
      return middlemanId > 0 && platformId > 0;
    }

    return platformId > 0;
  }

  private onSubmit() {
    if (!this.canSubmit() || !this.request || this.submitting) return;

    const amount = Number(this.form.get('amount')?.value);
    this.submitting = true;
    this.updateSubmitButton();

    if (this.responseMode === 'splitCycle') {
      this.emergencyRequestService.splitCycle(this.requestId, amount).subscribe({
        next: result => this.handleSubmitResult(result),
        error: error => this.handleSubmitError(error)
      });
      return;
    }

    const paymentPlatformId = Number(this.form.get('paymentPlatformId')?.value);
    const middlemanId = Number(this.form.get('middlemanId')?.value);
    this.emergencyRequestService.recordGift(
      this.requestId,
      amount,
      paymentPlatformId,
      middlemanId > 0 ? middlemanId : undefined
    ).subscribe({
      next: result => this.handleSubmitResult(result),
      error: error => this.handleSubmitError(error)
    });
  }

  private handleSubmitResult(result: { success: boolean; message?: string }) {
    if (result.success) {
      this.toastService.success(result.message || 'Saved');
      this.router.navigate(['/app/crew/emergency-requests']);
      return;
    }
    this.toastService.error(result.message || 'Failed to save');
    this.submitting = false;
    this.updateSubmitButton();
  }

  private handleSubmitError(error: { error?: { message?: string } }) {
    this.toastService.error(error?.error?.message || 'Failed to save');
    this.submitting = false;
    this.updateSubmitButton();
  }
}
