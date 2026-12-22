import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ProposalAttachmentPickerComponent } from '../../../components/proposal-attachment-picker/proposal-attachment-picker.component';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { ZipCodeListEditorComponent } from '../../../components/zip-code-list-editor/zip-code-list-editor.component';
import { CountrySelectComponent } from '../../../components/country-select/country-select.component';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { ProposalCryptoService } from '../../../services/crypto/proposal-crypto.service';
import { CryptoSessionService } from '../../../services/crypto/crypto-session.service';
import { EncryptedImageCacheService } from '../../../services/encrypted-image-cache.service';
import { Crew, CrewPrivacy, CrewScope } from '../../../models/crew.model';
import { PendingAttachment } from '../../../models/proposal.model';
import { formValuesChanged } from '../../../utils/save-button.util';
import { TextFieldLimits } from '../../../utils/text-field-limits';
import { isControlInvalidForA11y } from '../../../utils/a11y-form.util';
import { pendingAttachmentsAllowSubmit } from '../../../utils/pending-attachment.util';
import { buildUpdateCrewRequest } from '../../../utils/update-crew-request.util';
import { nonEmptyListValidator } from '../../../utils/list-validators.util';
import { applyCrewSaveResult, saveCrewUpdate } from '../edit-crew-save.util';

@Component({
  selector: 'app-edit-crew-general',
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
  templateUrl: './edit-crew-general.component.html',
  styleUrls: ['../entity-settings-panel.css']
})
export class EditCrewGeneralComponent implements OnInit {
  form!: FormGroup;
  readonly nameMaxLength = TextFieldLimits.orgName;
  crew: Crew | null = null;
  joinCode = '';
  memberCount = 0;
  requireApprovalForEdits = true;
  loading = true;
  loadError = '';
  isSaving = false;
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;
  crewId = 0;
  canAttachFiles = false;
  imageAttachments: PendingAttachment[] = [];
  imageResourceId: string | null = null;
  imagePreviewUrl: string | null = null;
  private initialFormValues: unknown = null;
  private initialImageResourceId: string | null = null;

  private fb = inject(FormBuilder);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private proposalCrypto = inject(ProposalCryptoService);
  private cryptoSession = inject(CryptoSessionService);
  private images = inject(EncryptedImageCacheService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/crew/edit']);
    this.form = this.fb.group({
      name: ['', [Validators.required, Validators.maxLength(this.nameMaxLength)]],
      maxSize: [30, [Validators.required, Validators.min(2), Validators.max(50)]],
      privacy: ['Public' as CrewPrivacy, Validators.required],
      scope: ['Online' as CrewScope, Validators.required],
      countryCode: [null as string | null],
      allowedZipCodes: [[] as string[]]
    });
    this.updateSaveButton();
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
    this.form.get('scope')?.valueChanges.subscribe(() => this.updateLocalValidators());

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.canAttachFiles = membership.canAttachFilesToCrewContent ?? false;
        void this.refreshImagePreview();
      }
    });
    this.cryptoSession.unlocked$.subscribe(() => void this.refreshImagePreview());
    this.loadCrew();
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
    if (this.isSaveDisabled || this.isSaving || !this.crew) return;
    this.isSaving = true;
    this.updateSaveButton();
    const previousImageId = this.initialImageResourceId;

    try {
      if (this.canAttachFiles && this.imageAttachments.length > 0) {
        if (!this.crewId) throw new Error('Crew is required to upload an image.');
        this.imageResourceId = await this.proposalCrypto.uploadImageAttachment(
          { crewId: this.crewId },
          this.imageAttachments[0],
          'ImageAsset'
        );
        this.imagePreviewUrl = this.imageAttachments[0].previewUrl ?? this.imagePreviewUrl;
        this.imageAttachments = [];
      }

      const scope = this.form.get('scope')?.value as CrewScope;
      const isLocal = scope === 'Local';
      const payload = buildUpdateCrewRequest(this.crew, {
        name: String(this.form.get('name')?.value).trim(),
        maxSize: Number(this.form.get('maxSize')?.value),
        privacy: this.form.get('privacy')?.value as CrewPrivacy,
        scope,
        countryCode: isLocal ? (this.form.get('countryCode')?.value as string) : null,
        allowedZipCodes: isLocal ? [...(this.form.get('allowedZipCodes')?.value ?? [])] : [],
        imageResourceId: this.imageResourceId
      });

      saveCrewUpdate(this.crewService, payload).subscribe({
        next: result => {
          applyCrewSaveResult({
            result,
            crewService: this.crewService,
            toastService: this.toastService,
            images: this.images,
            router: this.router,
            previousImageId,
            onCrew: crew => this.applyCrew(crew),
            onDone: () => {
              this.isSaving = false;
              this.updateSaveButton();
            }
          });
        },
        error: error => {
          this.toastService.error(error.error?.message || 'Failed to save crew');
          this.isSaving = false;
          this.updateSaveButton();
        }
      });
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Failed to upload crew image';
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

  private loadCrew() {
    this.loading = true;
    this.loadError = '';
    this.crewService.getCurrentCrew().subscribe({
      next: result => {
        if (!result.success || !result.crew) {
          this.loadError = result.message || 'Failed to load crew';
          this.loading = false;
          this.updateSaveButton();
          return;
        }
        this.applyCrew(result.crew);
        this.loading = false;
        this.updateSaveButton();
      },
      error: () => {
        this.loadError = 'Failed to load crew';
        this.loading = false;
        this.updateSaveButton();
      }
    });
  }

  private applyCrew(crew: Crew) {
    this.crew = crew;
    this.crewId = crew.id;
    this.joinCode = crew.joinCode;
    this.memberCount = crew.memberCount;
    this.requireApprovalForEdits = crew.requireApprovalForEdits ?? true;
    this.imageResourceId = crew.imageResourceId ?? null;
    this.form.patchValue({
      name: crew.name,
      maxSize: crew.maxSize,
      privacy: crew.privacy,
      scope: crew.scope,
      countryCode: crew.countryCode ?? null,
      allowedZipCodes: [...(crew.allowedZipCodes ?? [])]
    }, { emitEvent: false });
    this.updateLocalValidators();
    this.updateMemberCountValidators();
    this.captureInitialState();
    void this.refreshImagePreview();
  }

  private async refreshImagePreview() {
    if (!this.imageResourceId || !this.crewId || !this.cryptoSession.isUnlocked()) {
      if (!this.imageAttachments.length) this.imagePreviewUrl = null;
      return;
    }
    this.imagePreviewUrl = await this.proposalCrypto.decryptImageDataUrl(
      { crewId: this.crewId },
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

  private updateMemberCountValidators() {
    const maxSize = this.form.get('maxSize');
    const minSize = Math.max(2, this.memberCount);
    maxSize?.setValidators([Validators.required, Validators.min(minSize), Validators.max(50)]);
    maxSize?.updateValueAndValidity({ emitEvent: false });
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
