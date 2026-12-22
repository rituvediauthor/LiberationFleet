import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../../components/page-layout/page-layout.component';
import { ProposalAttachmentPickerComponent } from '../../../../components/proposal-attachment-picker/proposal-attachment-picker.component';
import { CharCounterComponent } from '../../../../components/char-counter/char-counter.component';
import { ZipCodeListEditorComponent } from '../../../../components/zip-code-list-editor/zip-code-list-editor.component';
import { CountrySelectComponent } from '../../../../components/country-select/country-select.component';
import { FleetService } from '../../../../services/fleet.service';
import { CrewService } from '../../../../services/crew.service';
import { ToastService } from '../../../../components/toast/toast.component';
import { ProposalCryptoService } from '../../../../services/crypto/proposal-crypto.service';
import { CryptoSessionService } from '../../../../services/crypto/crypto-session.service';
import { EncryptedImageCacheService } from '../../../../services/encrypted-image-cache.service';
import { Fleet, FleetPrivacy, FleetScope } from '../../../../models/fleet.model';
import { PendingAttachment } from '../../../../models/proposal.model';
import { formValuesChanged } from '../../../../utils/save-button.util';
import { TextFieldLimits } from '../../../../utils/text-field-limits';
import { isControlInvalidForA11y } from '../../../../utils/a11y-form.util';
import { pendingAttachmentsAllowSubmit } from '../../../../utils/pending-attachment.util';
import { buildUpdateFleetRequest } from '../../../../utils/update-fleet-request.util';
import { nonEmptyListValidator } from '../../../../utils/list-validators.util';
import { applyFleetSaveResult, saveFleetUpdate } from '../edit-fleet-save.util';

@Component({
  selector: 'app-edit-fleet-general',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    PageLayoutComponent,
    ProposalAttachmentPickerComponent,
    CharCounterComponent,
    CountrySelectComponent,
    ZipCodeListEditorComponent
  ],
  templateUrl: './edit-fleet-general.component.html',
  styleUrls: ['../entity-settings-panel.css']
})
export class EditFleetGeneralComponent implements OnInit {
  form!: FormGroup;
  readonly nameMaxLength = TextFieldLimits.orgName;
  fleet: Fleet | null = null;
  joinCode = '';
  requireApprovalForEdits = true;
  loading = true;
  loadError = '';
  isSaving = false;
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;
  fleetId = 0;
  canAttachFiles = false;
  imageAttachments: PendingAttachment[] = [];
  imageResourceId: string | null = null;
  imagePreviewUrl: string | null = null;
  private initialFormValues: unknown = null;
  private initialImageResourceId: string | null = null;

  private fb = inject(FormBuilder);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private fleetService = inject(FleetService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private proposalCrypto = inject(ProposalCryptoService);
  private cryptoSession = inject(CryptoSessionService);
  private images = inject(EncryptedImageCacheService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/fleet/edit']);
    this.form = this.fb.group({
      name: ['', [Validators.required, Validators.maxLength(this.nameMaxLength)]],
      privacy: ['Public' as FleetPrivacy, Validators.required],
      scope: ['Online' as FleetScope, Validators.required],
      countryCode: [null as string | null],
      allowedZipCodes: [[] as string[]]
    });
    this.updateSaveButton();
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
    this.form.get('scope')?.valueChanges.subscribe(() => this.updateLocalValidators());

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.canAttachFiles = membership.canAttachFilesToFleetContent ?? false;
        void this.refreshImagePreview();
      }
    });
    this.cryptoSession.unlocked$.subscribe(() => void this.refreshImagePreview());
    this.loadFleet();
  }

  get saveButtonLabel(): string {
    return this.requireApprovalForEdits ? 'Submit proposals' : 'Save';
  }

  get isLocal(): boolean {
    return this.form.get('scope')?.value === 'Local';
  }

  get displayImageUrl(): string | null {
    return this.imageAttachments[0]?.previewUrl ?? this.imagePreviewUrl;
  }

  isInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.form?.get(controlName));
  }

  onCountryCodeChange(code: string | null) {
    this.form.patchValue({ countryCode: code });
    this.form.get('countryCode')?.markAsTouched();
    this.updateSaveButton();
  }

  onAllowedZipCodesChange(zips: string[]) {
    this.form.patchValue({ allowedZipCodes: zips });
    this.form.get('allowedZipCodes')?.markAsTouched();
    this.updateSaveButton();
  }

  onImageAttachmentsChange() {
    this.updateSaveButton();
  }

  clearImage() {
    if (!this.canAttachFiles) return;
    this.imageAttachments = [];
    this.imageResourceId = null;
    this.imagePreviewUrl = null;
    this.updateSaveButton();
  }

  copyJoinCode() {
    if (!this.joinCode) return;
    navigator.clipboard.writeText(this.joinCode).then(
      () => this.toastService.success('Join code copied'),
      () => this.toastService.error('Failed to copy join code')
    );
  }

  async onSave() {
    if (this.isSaveDisabled || this.isSaving || !this.fleet) return;
    this.isSaving = true;
    this.updateSaveButton();
    const previousImageId = this.initialImageResourceId;

    try {
      if (this.canAttachFiles && this.imageAttachments.length > 0) {
        if (!this.fleetId) throw new Error('Fleet is required to upload an image.');
        this.imageResourceId = await this.proposalCrypto.uploadImageAttachment(
          { fleetId: this.fleetId },
          this.imageAttachments[0],
          'ImageAsset'
        );
        this.imagePreviewUrl = this.imageAttachments[0].previewUrl ?? this.imagePreviewUrl;
        this.imageAttachments = [];
      }

      const scope = this.form.get('scope')?.value as FleetScope;
      const isLocal = scope === 'Local';
      const payload = buildUpdateFleetRequest(this.fleet, {
        name: String(this.form.get('name')?.value).trim(),
        privacy: this.form.get('privacy')?.value as FleetPrivacy,
        scope,
        countryCode: isLocal ? (this.form.get('countryCode')?.value as string) : null,
        allowedZipCodes: isLocal ? [...(this.form.get('allowedZipCodes')?.value ?? [])] : [],
        imageResourceId: this.imageResourceId
      });

      saveFleetUpdate(this.fleetService, payload).subscribe({
        next: result => {
          applyFleetSaveResult({
            result,
            fleetService: this.fleetService,
            toastService: this.toastService,
            images: this.images,
            router: this.router,
            previousImageId,
            onFleet: fleet => this.applyFleet(fleet),
            onDone: () => {
              this.isSaving = false;
              this.updateSaveButton();
            }
          });
        },
        error: error => {
          this.toastService.error(error.error?.message || 'Failed to save fleet');
          this.isSaving = false;
          this.updateSaveButton();
        }
      });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Failed to upload fleet image';
      this.toastService.error(message);
      this.isSaving = false;
      this.updateSaveButton();
    }
  }

  private get isSaveDisabled(): boolean {
    if (!this.form || this.loading || this.isSaving || this.form.invalid) return true;
    if (!pendingAttachmentsAllowSubmit(this.imageAttachments)) return true;
    const formChanged = this.initialFormValues !== null && formValuesChanged(this.form, this.initialFormValues);
    return !formChanged && !this.hasImageChanges();
  }

  private hasImageChanges(): boolean {
    return this.imageAttachments.length > 0
      || (this.imageResourceId ?? null) !== (this.initialImageResourceId ?? null);
  }

  private loadFleet() {
    this.loading = true;
    this.loadError = '';
    this.fleetService.getCurrent().subscribe({
      next: result => {
        if (!result.success || !result.fleet) {
          this.loadError = result.message || 'Failed to load fleet';
          this.loading = false;
          this.updateSaveButton();
          return;
        }
        this.applyFleet(result.fleet);
        this.loading = false;
        this.updateSaveButton();
      },
      error: () => {
        this.loadError = 'Failed to load fleet';
        this.loading = false;
        this.updateSaveButton();
      }
    });
  }

  private applyFleet(fleet: Fleet) {
    this.fleet = fleet;
    this.fleetId = fleet.id;
    this.joinCode = fleet.joinCode;
    this.requireApprovalForEdits = fleet.requireApprovalForEdits ?? true;
    this.imageResourceId = fleet.imageResourceId ?? null;
    this.form.patchValue({
      name: fleet.name,
      privacy: fleet.privacy,
      scope: fleet.scope,
      countryCode: fleet.countryCode ?? null,
      allowedZipCodes: [...(fleet.allowedZipCodes ?? [])]
    }, { emitEvent: false });
    this.updateLocalValidators();
    this.captureInitialState();
    void this.refreshImagePreview();
  }

  private async refreshImagePreview() {
    if (!this.imageResourceId || !this.fleetId || !this.cryptoSession.isUnlocked()) {
      if (!this.imageAttachments.length) this.imagePreviewUrl = null;
      return;
    }
    this.imagePreviewUrl = await this.proposalCrypto.decryptImageDataUrl(
      { fleetId: this.fleetId },
      this.imageResourceId,
      'ImageAsset'
    );
  }

  private captureInitialState() {
    this.initialFormValues = this.form.getRawValue();
    this.initialImageResourceId = this.imageResourceId;
  }

  private updateLocalValidators() {
    const country = this.form.get('countryCode');
    const zips = this.form.get('allowedZipCodes');
    if (this.isLocal) {
      country?.setValidators([Validators.required]);
      zips?.setValidators([nonEmptyListValidator]);
    } else {
      country?.clearValidators();
      country?.setValue(null, { emitEvent: false });
      zips?.clearValidators();
      zips?.setValue([] as string[], { emitEvent: false });
    }
    country?.updateValueAndValidity({ emitEvent: false });
    zips?.updateValueAndValidity({ emitEvent: false });
    this.updateSaveButton();
  }

  private updateSaveButton() {
    this.saveButton = {
      label: this.saveButtonLabel,
      type: 'primary',
      disabled: this.isSaveDisabled,
      onClick: () => void this.onSave()
    };
  }
}
