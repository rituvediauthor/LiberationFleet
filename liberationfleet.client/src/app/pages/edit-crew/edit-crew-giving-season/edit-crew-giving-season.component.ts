import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { EncryptedImageCacheService } from '../../../services/encrypted-image-cache.service';
import { AccessibleDialogDirective } from '../../../directives/accessible-dialog.directive';
import { Crew, CycleCapMode } from '../../../models/crew.model';
import { formValuesChanged } from '../../../utils/save-button.util';
import { isControlInvalidForA11y } from '../../../utils/a11y-form.util';
import { buildUpdateCrewRequest } from '../../../utils/update-crew-request.util';
import { applyCrewSaveResult, saveCrewUpdate } from '../edit-crew-save.util';

@Component({
  selector: 'app-edit-crew-giving-season',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent, AccessibleDialogDirective],
  templateUrl: './edit-crew-giving-season.component.html',
  styleUrls: ['../entity-settings-panel.css', './edit-crew-giving-season.component.css']
})
export class EditCrewGivingSeasonComponent implements OnInit {
  form!: FormGroup;
  crew: Crew | null = null;
  requireApprovalForEdits = true;
  monthlyGivingCapacity = 0;
  survivalThresholdRecipientCount = 0;
  seasonStarted = false;
  seasonMemberCycleCap = 0;
  seasonNonMemberCycleCap = 0;
  loading = true;
  loadError = '';
  isSaving = false;
  thresholdInfoOpen = false;
  backButton!: ActionBarButton;
  saveButton!: ActionBarButton;
  private initialFormValues: unknown = null;

  private fb = inject(FormBuilder);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private images = inject(EncryptedImageCacheService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/crew/edit']);
    this.form = this.fb.group({
      allowSurvivalThresholds: [true],
      survivalThresholdContributionPercent: [50, [Validators.required, Validators.min(1), Validators.max(100)]],
      allowCrossCrewGiving: [false],
      inNeedDefaultThreshold: [20, [Validators.required, Validators.min(0)]],
      financialMembershipContributionFloor: [0, [Validators.required, Validators.min(0)]],
      memberCycleCapMode: ['CapacityBased' as CycleCapMode, Validators.required],
      memberCycleCapFixedAmount: [0, [Validators.min(0)]],
      memberCycleCapMultiplier: [2, [Validators.required, Validators.min(0)]],
      nonMemberCycleCapMode: ['CapacityBased' as CycleCapMode, Validators.required],
      nonMemberCycleCapFixedAmount: [0, [Validators.min(0)]],
      nonMemberCycleCapMultiplier: [0.5, [Validators.required, Validators.min(0)]]
    });
    this.updateSaveButton();
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
    this.loadCrew();
  }

  get saveButtonLabel(): string {
    return this.requireApprovalForEdits ? 'Submit proposals' : 'Save';
  }

  get allowSurvivalThresholds(): boolean {
    return !!this.form?.get('allowSurvivalThresholds')?.value;
  }

  get contributionPercent(): number {
    const raw = Number(this.form?.get('survivalThresholdContributionPercent')?.value ?? 50);
    if (!Number.isFinite(raw)) return 50;
    return Math.min(100, Math.max(1, raw));
  }

  get survivalPoolAmount(): number {
    return this.monthlyGivingCapacity * (this.contributionPercent / 100);
  }

  get survivalThresholdPreviewAmount(): number {
    if (!this.allowSurvivalThresholds || this.survivalThresholdRecipientCount <= 0) {
      return 0;
    }
    return Math.ceil(this.survivalPoolAmount / this.survivalThresholdRecipientCount);
  }

  get isMemberCapacityBased(): boolean {
    return this.form.get('memberCycleCapMode')?.value === 'CapacityBased';
  }

  get isNonMemberCapacityBased(): boolean {
    return this.form.get('nonMemberCycleCapMode')?.value === 'CapacityBased';
  }

  get memberCycleCapPreview(): number {
    if (this.isMemberCapacityBased) {
      return this.monthlyGivingCapacity * Number(this.form.get('memberCycleCapMultiplier')?.value ?? 0);
    }
    return Number(this.form.get('memberCycleCapFixedAmount')?.value ?? 0);
  }

  get nonMemberCycleCapPreview(): number {
    if (this.isNonMemberCapacityBased) {
      return this.monthlyGivingCapacity * Number(this.form.get('nonMemberCycleCapMultiplier')?.value ?? 0);
    }
    return Number(this.form.get('nonMemberCycleCapFixedAmount')?.value ?? 0);
  }

  get memberCycleCapInSeason(): number | null {
    if (!this.seasonStarted || this.seasonMemberCycleCap <= 0) return null;
    return Math.min(this.seasonMemberCycleCap, this.memberCycleCapPreview);
  }

  get nonMemberCycleCapInSeason(): number | null {
    if (!this.seasonStarted || this.seasonNonMemberCycleCap <= 0) return null;
    return Math.min(this.seasonNonMemberCycleCap, this.nonMemberCycleCapPreview);
  }

  isInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.form?.get(controlName));
  }

  readonly closeThresholdInfoBound = () => this.closeThresholdInfo();

  openThresholdInfo(): void {
    this.thresholdInfoOpen = true;
  }

  closeThresholdInfo(): void {
    this.thresholdInfoOpen = false;
  }

  onThresholdBackdropClick(event: MouseEvent): void {
    if (event.target === event.currentTarget) {
      this.closeThresholdInfo();
    }
  }

  onSave() {
    if (this.isSaveDisabled || this.isSaving || !this.crew) return;
    this.isSaving = true;
    this.updateSaveButton();

    const payload = buildUpdateCrewRequest(this.crew, {
      allowSurvivalThresholds: !!this.form.get('allowSurvivalThresholds')?.value,
      survivalThresholdContributionPercent: Number(this.form.get('survivalThresholdContributionPercent')?.value),
      allowCrossCrewGiving: !!this.form.get('allowCrossCrewGiving')?.value,
      inNeedDefaultThreshold: Number(this.form.get('inNeedDefaultThreshold')?.value),
      financialMembershipContributionFloor: Number(this.form.get('financialMembershipContributionFloor')?.value),
      memberCycleCapMode: this.form.get('memberCycleCapMode')?.value as CycleCapMode,
      memberCycleCapFixedAmount: Number(this.form.get('memberCycleCapFixedAmount')?.value),
      memberCycleCapMultiplier: Number(this.form.get('memberCycleCapMultiplier')?.value),
      nonMemberCycleCapMode: this.form.get('nonMemberCycleCapMode')?.value as CycleCapMode,
      nonMemberCycleCapFixedAmount: Number(this.form.get('nonMemberCycleCapFixedAmount')?.value),
      nonMemberCycleCapMultiplier: Number(this.form.get('nonMemberCycleCapMultiplier')?.value)
    });

    saveCrewUpdate(this.crewService, payload).subscribe({
      next: result => {
        applyCrewSaveResult({
          result,
          crewService: this.crewService,
          toastService: this.toastService,
          images: this.images,
          router: this.router,
          previousImageId: this.crew?.imageResourceId ?? null,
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
  }

  private get isSaveDisabled(): boolean {
    if (!this.form || this.loading || this.isSaving || this.form.invalid) return true;
    return !(this.initialFormValues !== null && formValuesChanged(this.form, this.initialFormValues));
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
    this.requireApprovalForEdits = crew.requireApprovalForEdits ?? true;
    this.monthlyGivingCapacity = crew.monthlyGivingCapacity ?? 0;
    this.survivalThresholdRecipientCount = crew.survivalThresholdRecipientCount ?? 0;
    this.seasonStarted = !!crew.seasonStarted;
    this.seasonMemberCycleCap = Number(crew.seasonMemberCycleCap ?? 0);
    this.seasonNonMemberCycleCap = Number(crew.seasonNonMemberCycleCap ?? 0);
    this.form.patchValue({
      allowSurvivalThresholds: crew.allowSurvivalThresholds ?? true,
      survivalThresholdContributionPercent: crew.survivalThresholdContributionPercent ?? 50,
      allowCrossCrewGiving: crew.allowCrossCrewGiving ?? false,
      inNeedDefaultThreshold: crew.inNeedDefaultThreshold ?? 20,
      financialMembershipContributionFloor: crew.financialMembershipContributionFloor ?? 0,
      memberCycleCapMode: crew.memberCycleCapMode ?? 'CapacityBased',
      memberCycleCapFixedAmount: crew.memberCycleCapFixedAmount ?? 0,
      memberCycleCapMultiplier: crew.memberCycleCapMultiplier ?? 2,
      nonMemberCycleCapMode: crew.nonMemberCycleCapMode ?? 'CapacityBased',
      nonMemberCycleCapFixedAmount: crew.nonMemberCycleCapFixedAmount ?? 0,
      nonMemberCycleCapMultiplier: crew.nonMemberCycleCapMultiplier ?? 0.5
    }, { emitEvent: false });
    this.initialFormValues = this.form.getRawValue();
  }

  private updateSaveButton() {
    this.saveButton = {
      label: this.saveButtonLabel,
      type: 'primary',
      disabled: this.isSaveDisabled,
      onClick: () => this.onSave()
    };
  }
}
