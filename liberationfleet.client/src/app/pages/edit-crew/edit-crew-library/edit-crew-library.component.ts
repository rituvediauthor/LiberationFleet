import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { NavigationService } from '../../../services/navigation.service';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CrewService } from '../../../services/crew.service';
import { ToastService } from '../../../components/toast/toast.component';
import { EncryptedImageCacheService } from '../../../services/encrypted-image-cache.service';
import { Crew } from '../../../models/crew.model';
import { formValuesChanged } from '../../../utils/save-button.util';
import { buildUpdateCrewRequest } from '../../../utils/update-crew-request.util';
import { applyCrewSaveResult, saveCrewUpdate } from '../edit-crew-save.util';

@Component({
  selector: 'app-edit-crew-library',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent],
  templateUrl: './edit-crew-library.component.html',
  styleUrls: ['../entity-settings-panel.css']
})
export class EditCrewLibraryComponent implements OnInit {
  form!: FormGroup;
  crew: Crew | null = null;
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
  private crewService = inject(CrewService);
  private toastService = inject(ToastService);
  private images = inject(EncryptedImageCacheService);

  ngOnInit(): void {
    this.backButton = this.navigation.createBackButton(['/app/crew/edit']);
    this.form = this.fb.group({ libraryOfThingsEnabled: [true] });
    this.updateSaveButton();
    this.form.statusChanges.subscribe(() => this.updateSaveButton());
    this.form.valueChanges.subscribe(() => this.updateSaveButton());
    this.loadCrew();
  }

  get saveButtonLabel(): string {
    return this.requireApprovalForEdits ? 'Submit proposals' : 'Save';
  }

  onSave() {
    if (this.isSaveDisabled || this.isSaving || !this.crew) return;
    this.isSaving = true;
    this.updateSaveButton();

    const payload = buildUpdateCrewRequest(this.crew, {
      libraryOfThingsEnabled: !!this.form.get('libraryOfThingsEnabled')?.value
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
    this.libraryPriorityAverage = crew.libraryPriorityAverage ?? 0;
    this.libraryPriorityTierCounts = this.normalizeTierCounts(crew.libraryPriorityTierCounts);
    this.form.patchValue({
      libraryOfThingsEnabled: crew.libraryOfThingsEnabled ?? true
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
