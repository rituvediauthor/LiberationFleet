import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../../components/page-layout/page-layout.component';
import { FleetService } from '../../../../services/fleet.service';
import { ToastService } from '../../../../components/toast/toast.component';
import { EncryptedImageCacheService } from '../../../../services/encrypted-image-cache.service';
import { Fleet } from '../../../../models/fleet.model';
import { formValuesChanged } from '../../../../utils/save-button.util';
import { buildUpdateFleetRequest } from '../../../../utils/update-fleet-request.util';
import { applyFleetSaveResult, saveFleetUpdate } from '../edit-fleet-save.util';

@Component({
  selector: 'app-edit-fleet-library',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent],
  templateUrl: './edit-fleet-library.component.html',
  styleUrls: ['../entity-settings-panel.css']
})
export class EditFleetLibraryComponent implements OnInit {
  form!: FormGroup;
  fleet: Fleet | null = null;
  requireApprovalForEdits = true;
  libraryPriorityAverage = 0;
  libraryPriorityTierCounts: number[] = [0, 0, 0, 0, 0, 0];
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
    this.form = this.fb.group({ libraryOfThingsEnabled: [true] });
    this.updateSaveButton();
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
    this.loadFleet();
  }

  get saveButtonLabel(): string {
    return this.requireApprovalForEdits ? 'Submit proposals' : 'Save';
  }

  onSave() {
    if (this.isSaveDisabled || this.isSaving || !this.fleet) return;
    this.isSaving = true;
    this.updateSaveButton();

    const payload = buildUpdateFleetRequest(this.fleet, {
      libraryOfThingsEnabled: !!this.form.get('libraryOfThingsEnabled')?.value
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
    this.libraryPriorityAverage = fleet.libraryPriorityAverage ?? 0;
    this.libraryPriorityTierCounts = this.normalizeTierCounts(fleet.libraryPriorityTierCounts);
    this.form.patchValue({
      libraryOfThingsEnabled: fleet.libraryOfThingsEnabled ?? true
    }, { emitEvent: false });
    this.initialFormValues = this.form.getRawValue();
  }

  private normalizeTierCounts(counts: number[] | null | undefined): number[] {
    const normalized = [0, 0, 0, 0, 0, 0];
    if (!counts?.length) return normalized;
    for (let i = 0; i < Math.min(6, counts.length); i++) {
      normalized[i] = Number(counts[i]) || 0;
    }
    return normalized;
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
