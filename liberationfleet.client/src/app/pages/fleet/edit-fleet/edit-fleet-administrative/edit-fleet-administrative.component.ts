import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../../components/page-layout/page-layout.component';
import { FleetService } from '../../../../services/fleet.service';
import { ToastService } from '../../../../components/toast/toast.component';
import { EncryptedImageCacheService } from '../../../../services/encrypted-image-cache.service';
import { Fleet } from '../../../../models/fleet.model';
import { formValuesChanged } from '../../../../utils/save-button.util';
import { isControlInvalidForA11y } from '../../../../utils/a11y-form.util';
import { buildUpdateFleetRequest } from '../../../../utils/update-fleet-request.util';
import { applyFleetSaveResult, saveFleetUpdate } from '../edit-fleet-save.util';

@Component({
  selector: 'app-edit-fleet-administrative',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent],
  templateUrl: './edit-fleet-administrative.component.html',
  styleUrls: ['../entity-settings-panel.css']
})
export class EditFleetAdministrativeComponent implements OnInit {
  form!: FormGroup;
  fleet: Fleet | null = null;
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
  private fleetService = inject(FleetService);
  private toastService = inject(ToastService);
  private images = inject(EncryptedImageCacheService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/fleet/edit']);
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
    this.loadFleet();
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
    if (this.isSaveDisabled || this.isSaving || !this.fleet) return;
    this.isSaving = true;
    this.updateSaveButton();

    const payload = buildUpdateFleetRequest(this.fleet, {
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

    saveFleetUpdate(this.fleetService, payload).subscribe({
      next: result => {
        applyFleetSaveResult({
          result,
          fleetService: this.fleetService,
          toastService: this.toastService,
          images: this.images,
          router: this.router,
          previousImageId: this.fleet?.imageResourceId ?? null,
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
  }

  private get isSaveDisabled(): boolean {
    if (!this.form || this.loading || this.isSaving || this.form.invalid) return true;
    return !(this.initialFormValues !== null && formValuesChanged(this.form, this.initialFormValues));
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
    this.requireApprovalForEdits = fleet.requireApprovalForEdits ?? true;
    this.form.patchValue({
      requireApprovalForEdits: fleet.requireApprovalForEdits ?? true,
      duoVoteTimeoutMode: fleet.duoVoteTimeoutMode ?? 'AutoReject',
      autoResolveOverTime: fleet.autoResolveOverTime ?? true,
      baseAutoResolveHours: fleet.baseAutoResolveHours ?? 24,
      changeAutoResolveTimerOnFirstReject: fleet.changeAutoResolveTimerOnFirstReject ?? true,
      autoResolveHoursAfterFirstReject: fleet.autoResolveHoursAfterFirstReject ?? 168,
      allowCrewmateFileAttachments: fleet.allowCrewmateFileAttachments ?? false,
      minimumCrewmateTenureDaysForAttachments: fleet.minimumCrewmateTenureDaysForAttachments ?? 0,
      minimumContributionForAttachments: fleet.minimumContributionForAttachments ?? 0,
      minimumCrewmateTenureDaysForProposals: fleet.minimumCrewmateTenureDaysForProposals ?? 0,
      minimumContributionForProposals: fleet.minimumContributionForProposals ?? 0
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
