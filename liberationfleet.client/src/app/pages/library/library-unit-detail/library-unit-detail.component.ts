import { MentionTextComponent } from '../../../components/mention-text/mention-text.component';
import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { LibraryImageCarouselComponent } from '../../../components/library-image-carousel/library-image-carousel.component';
import { ConfirmDialogComponent } from '../../../components/confirm-dialog/confirm-dialog.component';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { TextFieldLimits } from '../../../utils/text-field-limits';
import { LibraryService } from '../../../services/library.service';
import { LibraryCryptoService } from '../../../services/crypto/library-crypto.service';
import { GiftLogCryptoService } from '../../../services/crypto/gift-log-crypto.service';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { EncryptionContentService } from '../../../services/encryption-content.service';
import { LibraryUnitDetail } from '../../../models/library.model';
import { LibraryFavoriteButtonComponent } from '../../../components/library-favorite-button/library-favorite-button.component';
import { AuthService } from '../../../services/auth.service';
import { ProfileService } from '../../../services/profile.service';
import { getUserIdFromToken } from '../../../utils/jwt.util';
import { NavigationService } from '../../../services/navigation.service';
import { NotificationContentService } from '../../../services/notification-content.service';
import { extractHttpErrorMessage } from '../../../utils/http-error.util';
import { firstValueFrom } from 'rxjs';
import { AdultContentGateComponent } from '../../../components/adult-content-gate/adult-content-gate.component';
import { AdultContentService } from '../../../services/adult-content.service';

type ConfirmAction = 'confirmBroken' | 'reportFixed' | 'reportLost' | null;

@Component({
    selector: 'app-library-unit-detail',
    imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent, LibraryImageCarouselComponent, ConfirmDialogComponent, CharCounterComponent, LibraryFavoriteButtonComponent, AdultContentGateComponent, MentionTextComponent],
    templateUrl: './library-unit-detail.component.html',
    styleUrl: './library-unit-detail.component.css'
})
export class LibraryUnitDetailComponent implements OnInit {
  readonly purposeMaxLength = TextFieldLimits.shortPurpose;
  readonly notesMaxLength = TextFieldLimits.shortPurpose;
  backButton!: ActionBarButton;
  primaryButton!: ActionBarButton;
  secondaryButton: ActionBarButton | null = null;
  form!: FormGroup;
  maintenanceForm!: FormGroup;
  brokenForm!: FormGroup;
  detail: LibraryUnitDetail | null = null;
  loading = true;
  errorMessage = '';
  isSubmitting = false;
  crewId = 0;
  unitId = 0;
  backSection = 'durable';
  authorDisplayName = '';
  currentUserId: number | null = null;
  confirmVisible = false;
  confirmAction: ConfirmAction = null;
  confirmTitle = '';
  confirmMessage = '';
  digitalRiskVisible = false;
  digitalRiskAccepted = false;
  showAdultGate = false;
  readonly digitalRiskMessage =
    'Only acquire files from trusted sources. Liberation Fleet cannot be held liable for any harm that may come from downloading software this way. By accepting, you acknowledge this risk.';

  private fb = inject(FormBuilder);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private notificationContent = inject(NotificationContentService);
  private libraryService = inject(LibraryService);
  private libraryCrypto = inject(LibraryCryptoService);
  private giftLogCrypto = inject(GiftLogCryptoService);
  private crewService = inject(CrewService);
  private profileService = inject(ProfileService);
  private authService = inject(AuthService);
  private toastService = inject(ToastService);
  private encryptionContent = inject(EncryptionContentService);
  private adultContentService = inject(AdultContentService);

  ngOnInit() {
    const token = this.authService.getToken();
    this.currentUserId = token ? getUserIdFromToken(token) : null;

    this.backSection = this.route.snapshot.queryParamMap.get('from') ?? 'durable';

    this.form = this.fb.group({
      quantity: [1, [Validators.required, Validators.min(1)]],
      purpose: ['', [Validators.required, Validators.maxLength(this.notesMaxLength)]],
      neededByStart: ['', Validators.required],
      neededByEnd: ['', Validators.required]
    });

    this.maintenanceForm = this.fb.group({
      cost: [null, [Validators.required, Validators.min(0.01)]],
      notes: ['', [Validators.required, Validators.maxLength(this.notesMaxLength)]]
    });

    this.brokenForm = this.fb.group({
      explanation: ['', [Validators.required, Validators.maxLength(this.notesMaxLength)]]
    });

    this.form.valueChanges.subscribe(() => this.updateActionButtons());
    this.form.statusChanges.subscribe(() => this.updateActionButtons());

    const fromFleet = this.route.snapshot.queryParamMap.get('fromFleet') === '1';
    if (fromFleet) {
      const fleetFrom = this.route.snapshot.queryParamMap.get('from') ?? this.backSection;
      this.backButton = {
        label: '←',
        type: 'back',
        onClick: () => {
          void this.router.navigate(
            ['/app/fleet/library/units', this.route.snapshot.paramMap.get('id')],
            { queryParams: { from: fleetFrom } }
          );
        }
      };
    } else {
      this.backButton = this.navigation.createBackButton([`/app/crew/library-of-things/${this.backSection}`]);
    }

    this.unitId = Number(this.route.snapshot.paramMap.get('id'));
    if (!this.unitId) {
      this.loading = false;
      this.errorMessage = 'Invalid item.';
      return;
    }

    this.notificationContent.markVisited(
      `/app/crew/library-of-things/units/${this.unitId}`,
      this.unitId
    );

    this.profileService.getProfile().subscribe({
      next: profile => {
        this.authorDisplayName = profile.username;
      }
    });

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.loadDetail();
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crew membership.';
      }
    });
  }

  get carouselImages(): string[] {
    if (this.detail?.imageUrls?.length) {
      return this.detail.imageUrls;
    }
    return this.detail?.thumbnailUrl ? [this.detail.thumbnailUrl] : [];
  }

  get showRequestForm(): boolean {
    return !!this.detail?.viewer.canRequest;
  }

  get showAcquisitionForm(): boolean {
    return !!this.detail?.viewer.canRecordAcquisition && !this.isDigital;
  }

  get hasActiveRequest(): boolean {
    return !!this.detail?.viewer.activeRequestId;
  }

  get isService(): boolean {
    return this.detail?.offeringKind === 'Service';
  }

  get isDurable(): boolean {
    return this.detail?.offeringKind === 'Durable';
  }

  get isConsumable(): boolean {
    return this.detail?.offeringKind === 'Consumable';
  }

  get isDigital(): boolean {
    return this.detail?.offeringKind === 'Digital';
  }

  /** Needed-by dates only make sense for durable borrowing windows. */
  get showDateFields(): boolean {
    return this.showRequestForm && !this.isConsumable && !this.isDigital;
  }

  get showQuantityField(): boolean {
    if (this.isDigital) {
      return false;
    }
    if (!this.showRequestForm && !this.showAcquisitionForm) {
      return false;
    }
    if (this.isService) {
      return false;
    }
    // Consumables always take a quantity, even when stock is "N/A" (e.g. 6 eggs).
    if (this.isConsumable) {
      return true;
    }
    return !this.detail?.quantityNotApplicable;
  }

  /** Upper bound for the quantity input; null means unbounded (N/A stock). */
  get quantityMax(): number | null {
    if (this.detail?.quantityNotApplicable) {
      return null;
    }
    return this.detail?.viewer.maxRequestQuantity ?? this.detail?.remainingStock ?? 1;
  }

  get holderLabel(): string {
    if (this.detail?.offeringKind === 'Consumable'
      || this.detail?.offeringKind === 'Service'
      || this.detail?.offeringKind === 'Digital') {
      return this.detail.offeringKind === 'Service' || this.detail.offeringKind === 'Digital'
        ? 'Offered by'
        : 'From';
    }
    return 'Holder';
  }

  get downloadableFiles() {
    return this.detail?.downloadableFiles ?? [];
  }

  get showDigitalDownload(): boolean {
    return this.isDigital && !!this.detail?.viewer.canRecordAcquisition && this.downloadableFiles.length > 0;
  }

  openConfirm(action: ConfirmAction, title: string, message: string) {
    this.confirmAction = action;
    this.confirmTitle = title;
    this.confirmMessage = message;
    this.confirmVisible = true;
  }

  onConfirmDialog() {
    const action = this.confirmAction;
    this.confirmVisible = false;
    this.confirmAction = null;
    if (action === 'confirmBroken') {
      this.submitConfirmBroken();
    } else if (action === 'reportFixed') {
      this.submitReportFixed();
    } else if (action === 'reportLost') {
      this.submitReportLost();
    }
  }

  onDismissDialog() {
    this.confirmVisible = false;
    this.confirmAction = null;
  }

  acceptDigitalRisk() {
    this.digitalRiskVisible = false;
    this.digitalRiskAccepted = true;
    this.updateActionButtons();
    this.submitDigitalDownload();
  }

  declineDigitalRisk() {
    this.digitalRiskVisible = false;
  }

  submitReportBroken() {
    if (!this.detail || this.isSubmitting || this.brokenForm.invalid) {
      this.brokenForm.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.updateActionButtons();

    void this.encryptionContent.whenReady().then(async () => {
      try {
        const explanation = this.brokenForm.value.explanation as string;
        const encrypted = await this.libraryCrypto.encryptTextNote(this.crewId, explanation);
        this.libraryService.reportBroken(this.unitId, {
          explanationPreview: encrypted.preview,
          nonce: encrypted.nonce,
          ciphertext: encrypted.ciphertext
        }).subscribe({
          next: response => {
            this.isSubmitting = false;
            if (!response.success) {
              this.toastService.error(response.message || 'Failed to report broken');
              this.updateActionButtons();
              return;
            }
            this.toastService.success('Item reported as broken');
            this.brokenForm.reset();
            this.loadDetail();
          },
          error: err => {
            this.isSubmitting = false;
            this.toastService.error(err?.message ?? 'Failed to report broken');
            this.updateActionButtons();
          }
        });
      } catch (err: unknown) {
        this.isSubmitting = false;
        this.toastService.error(err instanceof Error ? err.message : 'Encryption failed');
        this.updateActionButtons();
      }
    });
  }

  submitMaintenance() {
    if (!this.detail || this.isSubmitting || this.maintenanceForm.invalid) {
      this.maintenanceForm.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.updateActionButtons();

    const cost = Number(this.maintenanceForm.value.cost);
    const notes = this.maintenanceForm.value.notes as string;

    void this.encryptionContent.whenReady().then(async () => {
      try {
        const encrypted = await this.libraryCrypto.encryptTextNote(this.crewId, notes);
        this.libraryService.recordMaintenance(this.unitId, {
          cost,
          nonce: encrypted.nonce,
          ciphertext: encrypted.ciphertext
        }).subscribe({
          next: response => {
            this.isSubmitting = false;
            if (!response.success) {
              this.toastService.error(response.message || 'Failed to record maintenance');
              this.updateActionButtons();
              return;
            }
            void this.encryptMaintenanceGift(
              response.giftId,
              response.crewGiftRecipientUserId,
              cost,
              notes
            );
            this.toastService.success('Maintenance recorded');
            this.maintenanceForm.reset();
            this.updateActionButtons();
          },
          error: err => {
            this.isSubmitting = false;
            this.toastService.error(err?.message ?? 'Failed to record maintenance');
            this.updateActionButtons();
          }
        });
      } catch (err: unknown) {
        this.isSubmitting = false;
        this.toastService.error(err instanceof Error ? err.message : 'Encryption failed');
        this.updateActionButtons();
      }
    });
  }

  private submitConfirmBroken() {
    if (this.isSubmitting) {
      return;
    }

    this.isSubmitting = true;
    this.libraryService.confirmBroken(this.unitId).subscribe({
      next: response => {
        this.isSubmitting = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to confirm broken');
          return;
        }
        this.toastService.success('Broken status confirmed');
        this.loadDetail();
      },
      error: err => {
        this.isSubmitting = false;
        this.toastService.error(err?.message ?? 'Failed to confirm broken');
      }
    });
  }

  private submitReportLost() {
    if (this.isSubmitting) {
      return;
    }

    this.isSubmitting = true;
    this.libraryService.reportLost(this.unitId).subscribe({
      next: response => {
        this.isSubmitting = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to report lost');
          return;
        }
        this.toastService.success('Item reported lost');
        this.navigateAwayFromUnit();
      },
      error: err => {
        this.isSubmitting = false;
        this.toastService.error(err?.message ?? 'Failed to report lost');
      }
    });
  }

  private navigateAwayFromUnit() {
    if (this.route.snapshot.queryParamMap.get('fromFleet') === '1') {
      const fleetFrom = this.route.snapshot.queryParamMap.get('from') ?? this.backSection;
      void this.router.navigate([`/app/fleet/library/${fleetFrom}`]);
      return;
    }
    void this.router.navigate([`/app/crew/library-of-things/${this.backSection}`]);
  }

  private submitReportFixed() {
    if (this.isSubmitting) {
      return;
    }

    this.isSubmitting = true;
    this.libraryService.reportFixed(this.unitId).subscribe({
      next: response => {
        this.isSubmitting = false;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to report fixed');
          return;
        }
        this.toastService.success('Item reported as fixed');
        this.loadDetail();
      },
      error: err => {
        this.isSubmitting = false;
        this.toastService.error(err?.message ?? 'Failed to report fixed');
      }
    });
  }

  private async encryptMaintenanceGift(
    giftId: number | undefined,
    crewGiftRecipientUserId: number | undefined,
    cost: number,
    notes: string
  ) {
    if (!giftId || !this.currentUserId || !crewGiftRecipientUserId) {
      return;
    }

    const message = `${this.authorDisplayName} recorded $${cost} maintenance on "${this.detail?.title ?? 'library item'}". ${notes.trim().slice(0, 120)}`;
    try {
      await this.giftLogCrypto.encryptAndStoreEntry({
        id: giftId,
        type: 'direct',
        giverId: this.currentUserId,
        giverName: this.authorDisplayName,
        recipientId: crewGiftRecipientUserId,
        recipientName: GiftLogCryptoService.crewGiftRecipientName,
        amount: cost,
        platform: 'Library of Things',
        timestamp: new Date(),
        message,
        relatedUserIds: [this.currentUserId, crewGiftRecipientUserId],
        hasEncryptedContent: false
      }, this.crewId);
    } catch {
      // Best-effort gift log encryption.
    }
  }

  private loadDetail() {
    this.loading = true;
    this.errorMessage = '';

    this.libraryService.getUnitDetail(this.unitId).subscribe({
      next: detail => {
        void this.applyDetail(detail);
      },
      error: err => {
        this.loading = false;
        this.errorMessage = err?.message ?? 'Failed to load item';
        this.toastService.error(this.errorMessage);
      }
    });
  }

  private async applyDetail(detail: LibraryUnitDetail) {
    try {
      await this.encryptionContent.whenReady();
      this.detail = await this.libraryCrypto.enrichUnitDetail(detail, this.crewId);
    } catch {
      this.detail = detail;
    }

    const maxQty = this.detail.viewer.maxRequestQuantity ?? this.detail.remainingStock ?? 1;
    const quantityControl = this.form.get('quantity');
    if (this.isService || this.isDigital) {
      quantityControl?.clearValidators();
      quantityControl?.setValue(1, { emitEvent: false });
    } else if (this.detail.quantityNotApplicable) {
      // Unbounded quantity (e.g. how many eggs you grabbed from the coop).
      quantityControl?.setValidators([Validators.required, Validators.min(1)]);
    } else {
      quantityControl?.setValidators([
        Validators.required,
        Validators.min(1),
        Validators.max(Math.max(1, maxQty))
      ]);
    }
    quantityControl?.updateValueAndValidity({ emitEvent: false });

    if (this.isService || this.isDigital) {
      quantityControl?.setValue(1, { emitEvent: false });
    }

    // A note is required to explain a request, but optional when simply recording
    // an on-demand acquisition (e.g. "I grabbed 6 eggs" only needs a quantity).
    const purposeControl = this.form.get('purpose');
    purposeControl?.setValidators(
      this.showAcquisitionForm && !this.isDigital
        ? [Validators.maxLength(this.notesMaxLength)]
        : this.isDigital
          ? [Validators.maxLength(this.notesMaxLength)]
          : [Validators.required, Validators.maxLength(this.notesMaxLength)]
    );
    purposeControl?.updateValueAndValidity({ emitEvent: false });

    // Consumables and acquisitions carry no borrowing window; default the dates to
    // today and drop their required validators so the form can submit without them.
    const startControl = this.form.get('neededByStart');
    const endControl = this.form.get('neededByEnd');
    if (this.showDateFields) {
      startControl?.setValidators([Validators.required]);
      endControl?.setValidators([Validators.required]);
    } else {
      startControl?.clearValidators();
      endControl?.clearValidators();
      const today = new Date().toISOString().slice(0, 10);
      this.form.patchValue({ neededByStart: today, neededByEnd: today }, { emitEvent: false });
    }
    startControl?.updateValueAndValidity({ emitEvent: false });
    endControl?.updateValueAndValidity({ emitEvent: false });

    this.updateActionButtons();
    const isOwn = this.currentUserId != null && this.detail.holderUserId === this.currentUserId;
    if (!isOwn && this.detail.isAdultContent) {
      this.showAdultGate = await firstValueFrom(this.adultContentService.checkAgeGate(
        this.detail.isAdultContent,
        this.adultContentService.resourceKey('library', this.unitId)
      ));
    }
    this.loading = false;
  }

  onAdultGateConfirmed() {
    this.adultContentService.grantConsent(this.adultContentService.resourceKey('library', this.unitId));
    this.showAdultGate = false;
  }

  onAdultGateDeclined() {
    this.showAdultGate = false;
    this.backButton.onClick?.();
  }

  private updateActionButtons() {
    if (this.isDigital) {
      if (this.showDigitalDownload) {
        this.primaryButton = {
          label: 'Download file',
          type: 'primary',
          disabled: this.isSubmitting || this.downloadableFiles.length === 0,
          onClick: () => this.onDownloadFileClick()
        };
        this.secondaryButton = null;
        return;
      }

      this.primaryButton = {
        label: 'Download file',
        type: 'primary',
        disabled: true,
        onClick: () => undefined
      };
      this.secondaryButton = null;
      return;
    }

    if (this.detail?.viewer.canRequest) {
      this.primaryButton = {
        label: 'Request',
        type: 'primary',
        disabled: this.isSubmitting || this.form.invalid,
        onClick: () => this.submitRequest()
      };
      this.secondaryButton = null;
      return;
    }

    if (this.detail?.viewer.canRecordAcquisition) {
      this.primaryButton = {
        label: 'Record acquisition',
        type: 'primary',
        disabled: this.isSubmitting || this.form.invalid,
        onClick: () => this.submitAcquisition()
      };
      this.secondaryButton = null;
      return;
    }

    if (this.detail?.viewer.activeRequestId) {
      this.primaryButton = {
        label: 'View Request',
        type: 'primary',
        onClick: () => this.router.navigate([
          '/app/crew/library-of-things/requests',
          this.detail!.viewer.activeRequestId
        ])
      };
      this.secondaryButton = null;
      return;
    }

    this.primaryButton = {
      label: 'Request',
      type: 'primary',
      disabled: true,
      onClick: () => undefined
    };
    this.secondaryButton = null;
  }

  private submitRequest() {
    if (!this.detail || this.isSubmitting || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.updateActionButtons();

    void this.encryptionContent.whenReady().then(async () => {
      try {
        const purpose = this.form.value.purpose as string;
        const encrypted = await this.libraryCrypto.encryptRequestPurpose(this.crewId, purpose);
        const quantity = this.isService ? 1 : Number(this.form.value.quantity);
        const payload = {
          quantity,
          purposePreview: encrypted.purposePreview,
          neededByStart: this.toApiDate(this.form.value.neededByStart),
          neededByEnd: this.toApiDate(this.form.value.neededByEnd),
          timeZone: Intl.DateTimeFormat().resolvedOptions().timeZone,
          nonce: encrypted.nonce,
          ciphertext: encrypted.ciphertext
        };

        this.libraryService.createRequest(this.unitId, payload).subscribe({
          next: response => {
            this.isSubmitting = false;
            if (!response.success) {
              this.toastService.error(response.message || 'Failed to submit request');
              this.updateActionButtons();
              return;
            }

            this.toastService.success('Request submitted');
            this.router.navigate(['/app/crew/library-of-things/requests', response.requestId]);
          },
          error: err => {
            this.isSubmitting = false;
            this.toastService.error(extractHttpErrorMessage(err, 'Failed to submit request'));
            this.updateActionButtons();
          }
        });
      } catch (err: unknown) {
        this.isSubmitting = false;
        this.toastService.error(err instanceof Error ? err.message : 'Encryption failed');
        this.updateActionButtons();
      }
    });
  }

  private onDownloadFileClick() {
    if (!this.detail || !this.showDigitalDownload || this.isSubmitting) {
      return;
    }
    if (!this.digitalRiskAccepted) {
      this.digitalRiskVisible = true;
      return;
    }
    this.submitDigitalDownload();
  }

  private submitDigitalDownload() {
    if (!this.detail || !this.showDigitalDownload || this.isSubmitting) {
      return;
    }

    this.isSubmitting = true;
    this.updateActionButtons();

    void this.encryptionContent.whenReady().then(async () => {
      try {
        const payload = {
          quantity: 1,
          purposePreview: '',
          nonce: '',
          ciphertext: ''
        };

        this.libraryService.recordAcquisition(this.unitId, payload).subscribe({
          next: response => {
            void (async () => {
              try {
                if (!response.success) {
                  this.toastService.error(response.message || 'Failed to record download');
                  return;
                }

                if (response.contributionGift) {
                  void this.giftLogCrypto.encryptLibraryCreatorContribution(response.contributionGift, this.crewId);
                }
                if (response.receptionGift) {
                  void this.giftLogCrypto.encryptLibraryReceptionGift(response.receptionGift, this.crewId);
                }

                const decrypted = await this.libraryCrypto.decryptDownloadFiles(
                  this.crewId,
                  this.downloadableFiles
                );
                for (const file of decrypted) {
                  this.triggerFileDownload(file.dataUrl, file.fileName || 'download');
                  if (file.dataUrl?.startsWith('blob:')) {
                    URL.revokeObjectURL(file.dataUrl);
                  }
                }

                this.toastService.success('Download recorded');
              } catch (err: unknown) {
                this.toastService.error(err instanceof Error ? err.message : 'Download failed');
              } finally {
                this.isSubmitting = false;
                this.updateActionButtons();
              }
            })();
          },
          error: err => {
            this.isSubmitting = false;
            this.toastService.error(extractHttpErrorMessage(err, 'Failed to record download'));
            this.updateActionButtons();
          }
        });
      } catch (err: unknown) {
        this.isSubmitting = false;
        this.toastService.error(err instanceof Error ? err.message : 'Download failed');
        this.updateActionButtons();
      }
    });
  }

  private triggerFileDownload(dataUrl: string | undefined, fileName: string) {
    if (!dataUrl) {
      return;
    }
    const anchor = document.createElement('a');
    anchor.href = dataUrl;
    anchor.download = fileName;
    anchor.rel = 'noopener';
    document.body.appendChild(anchor);
    anchor.click();
    document.body.removeChild(anchor);
  }

  private submitAcquisition() {
    if (!this.detail || this.isSubmitting || this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }

    this.isSubmitting = true;
    this.updateActionButtons();

    void this.encryptionContent.whenReady().then(async () => {
      try {
        const purpose = ((this.form.value.purpose as string) ?? '').trim();
        const quantity = this.isService || this.isDigital ? 1 : Number(this.form.value.quantity);
        const encrypted = purpose
          ? await this.libraryCrypto.encryptRequestPurpose(this.crewId, purpose)
          : { purposePreview: '', nonce: '', ciphertext: '' };
        const payload = {
          quantity,
          purposePreview: encrypted.purposePreview,
          nonce: encrypted.nonce,
          ciphertext: encrypted.ciphertext
        };

        this.libraryService.recordAcquisition(this.unitId, payload).subscribe({
          next: response => {
            this.isSubmitting = false;
            if (!response.success) {
              this.toastService.error(response.message || 'Failed to record acquisition');
              this.updateActionButtons();
              return;
            }

            if (response.contributionGift) {
              void this.giftLogCrypto.encryptLibraryCreatorContribution(response.contributionGift, this.crewId);
            }
            if (response.receptionGift) {
              void this.giftLogCrypto.encryptLibraryReceptionGift(response.receptionGift, this.crewId);
            }

            this.toastService.success('Acquisition recorded');
            this.loadDetail();
          },
          error: err => {
            this.isSubmitting = false;
            this.toastService.error(extractHttpErrorMessage(err, 'Failed to record acquisition'));
            this.updateActionButtons();
          }
        });
      } catch (err: unknown) {
        this.isSubmitting = false;
        this.toastService.error(err instanceof Error ? err.message : 'Encryption failed');
        this.updateActionButtons();
      }
    });
  }

  private toApiDate(value: string): string {
    return new Date(`${value}T00:00:00.000Z`).toISOString();
  }
}

