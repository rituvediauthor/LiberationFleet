import { Component, OnInit, inject } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { CopyTextButtonComponent } from '../../../components/copy-text-button/copy-text-button.component';
import { NavigationService } from '../../../services/navigation.service';
import { FleetService } from '../../../services/fleet.service';
import { FleetCrewmateProfile } from '../../../models/fleet.model';

@Component({
    selector: 'app-fleet-crewmate-data',
    imports: [
    PageLayoutComponent,
    CopyTextButtonComponent
],
    templateUrl: './fleet-crewmate-data.component.html',
    styleUrl: './fleet-crewmate-data.component.css'
})
export class FleetCrewmateDataComponent implements OnInit {
  profile: FleetCrewmateProfile | null = null;
  loading = true;
  errorMessage = '';
  backButton!: ActionBarButton;

  private route = inject(ActivatedRoute);
  private navigation = inject(NavigationService);
  private fleetService = inject(FleetService);

  ngOnInit(): void {
    const userId = Number(this.route.snapshot.paramMap.get('userId'));
    this.backButton = this.navigation.createBackButton(['/app/fleet/crewmates', String(userId)]);

    if (!userId) {
      this.loading = false;
      this.errorMessage = 'Invalid crewmate.';
      return;
    }

    this.fleetService.getCrewmateProfile(userId).subscribe({
      next: response => {
        this.loading = false;
        if (!response.success || !response.profile) {
          this.errorMessage = response.message || 'Failed to load crewmate data.';
          return;
        }
        this.profile = response.profile;
      },
      error: () => {
        this.loading = false;
        this.errorMessage = 'Failed to load crewmate data.';
      }
    });
  }
}
