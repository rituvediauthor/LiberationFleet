import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { EncryptedImageCacheService } from '../../../services/encrypted-image-cache.service';
import { Crew } from '../../../models/crew.model';
import { formValuesChanged } from '../../../utils/save-button.util';
import { isControlInvalidForA11y } from '../../../utils/a11y-form.util';
import { buildUpdateCrewRequest } from '../../../utils/update-crew-request.util';
import { applyCrewSaveResult, saveCrewUpdate } from '../edit-crew-save.util';

@Component({
  selector: 'app-edit-crew-administrative',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent],
  templateUrl: './edit-crew-administrative.component.html',
  styleUrls: ['../entity-settings-panel.css']
})
export class EditCrewAdministrativeComponent implements OnInit {
  form!: FormGroup;
  crew: Crew | null = null;
  requireApprovalForEdits = true;
  loading = true;
  loadError = '';
  isSaving = false;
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
      requireApprovalForEdits: [true],
      duoVoteTimeoutMode: ['AutoReject'],
      autoResolveOverTime: [true],
      baseAutoResolveHours: [24, [Validators.required, Validators.min(1), Validators.max(8760)]],
      changeAutoResolveTimerOnFirstReject: [true],
      autoResolveHoursAfterFirstReject: [168, [Validators.required, Validators.min(1), Validators.max(8760)]],
      allowCrewmateFileAttachments: [true],
      minimumCrewmateTenureDaysForAttachments: [30, [Validators.min(0)]],
      minimumContributionForAttachments: [20, [Validators.min(0)]],
      minimumCrewmateTenureDaysForProposals: [0, [Validators.min(0)]],
      minimumContributionForProposals: [0, [Validators.min(0)]]
    });
    this.updateSaveButton();
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
    this.loadCrew();
  }

  get saveButtonLabel(): string {
    return this.requireApprovalForEdits ? 'Submit proposals' : 'Save';
  }

  get allowCrewmateFileAttachments(): boolean {
    return !!this.form.get('allowCrewmateFileAttachments')?.value;
  }

  get autoResolveOverTime(): boolean {
    return !!this.form.get('autoResolveOverTime')?.value;
  }

  get changeAutoResolveTimerOnFirstReject(): boolean {
    return !!this.form.get('changeAutoResolveTimerOnFirstReject')?.value;
  }

  isInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.form?.get(controlName));
  }

  onSave() {
    if (this.isSaveDisabled || this.isSaving || !this.crew) return;
    this.isSaving = true;
    this.updateSaveButton();

    const payload = buildUpdateCrewRequest(this.crew, {
      requireApprovalForEdits: !!this.form.get('requireApprovalForEdits')?.value,
      duoVoteTimeoutMode: String(this.form.get('duoVoteTimeoutMode')?.value || 'AutoReject'),
      autoResolveOverTime: !!this.form.get('autoResolveOverTime')?.value,
      baseAutoResolveHours: Number(this.form.get('baseAutoResolveHours')?.value),
      changeAutoResolveTimerOnFirstReject: !!this.form.get('changeAutoResolveTimerOnFirstReject')?.value,
      autoResolveHoursAfterFirstReject: Number(this.form.get('autoResolveHoursAfterFirstReject')?.value),
      allowCrewmateFileAttachments: !!this.form.get('allowCrewmateFileAttachments')?.value,
      minimumCrewmateTenureDaysForAttachments: Number(this.form.get('minimumCrewmateTenureDaysForAttachments')?.value),
      minimumContributionForAttachments: Number(this.form.get('minimumContributionForAttachments')?.value),
      minimumCrewmateTenureDaysForProposals: Number(this.form.get('minimumCrewmateTenureDaysForProposals')?.value),
      minimumContributionForProposals: Number(this.form.get('minimumContributionForProposals')?.value)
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
    this.form.patchValue({
      requireApprovalForEdits: crew.requireApprovalForEdits ?? true,
      duoVoteTimeoutMode: crew.duoVoteTimeoutMode ?? 'AutoReject',
      autoResolveOverTime: crew.autoResolveOverTime ?? true,
      baseAutoResolveHours: crew.baseAutoResolveHours ?? 24,
      changeAutoResolveTimerOnFirstReject: crew.changeAutoResolveTimerOnFirstReject ?? true,
      autoResolveHoursAfterFirstReject: crew.autoResolveHoursAfterFirstReject ?? 168,
      allowCrewmateFileAttachments: crew.allowCrewmateFileAttachments ?? false,
      minimumCrewmateTenureDaysForAttachments: crew.minimumCrewmateTenureDaysForAttachments ?? 0,
      minimumContributionForAttachments: crew.minimumContributionForAttachments ?? 0,
      minimumCrewmateTenureDaysForProposals: crew.minimumCrewmateTenureDaysForProposals ?? 0,
      minimumContributionForProposals: crew.minimumContributionForProposals ?? 0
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
