import { Component, EventEmitter, Input, OnChanges, OnDestroy, OnInit, Output, SimpleChanges, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { Router } from '@angular/router';
import { Subscription } from 'rxjs';
import { DonationService } from '../../services/donation.service';
import { DonationCampaignUrgency } from '../../models/donation.model';
import { navigateToDonate, shouldShowDonateCtas, shouldShowDonateCtas$ } from '../../utils/donation-nav.util';

@Component({
  selector: 'app-donation-campaign-widget',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './donation-campaign-widget.component.html',
  styleUrl: './donation-campaign-widget.component.css'
})
export class DonationCampaignWidgetComponent implements OnInit, OnChanges, OnDestroy {
  @Input() variant: 'crew' | 'fleet' = 'crew';
  @Input() enabled = true;
  @Output() visibilityChange = new EventEmitter<boolean>();

  visible = false;
  message = '';
  urgency: DonationCampaignUrgency = 'normal';
  private acknowledged = false;
  private donateCtasAllowed = shouldShowDonateCtas();
  private subscription = new Subscription();

  private donationService = inject(DonationService);
  private router = inject(Router);

  ngOnInit() {
    this.subscription.add(
      shouldShowDonateCtas$().subscribe(allowed => {
        this.donateCtasAllowed = allowed;
        this.refreshPrompt();
      })
    );
  }

  ngOnChanges(changes: SimpleChanges) {
    if (changes['enabled'] || changes['variant']) {
      this.refreshPrompt();
    }
  }

  ngOnDestroy() {
    this.subscription.unsubscribe();
  }

  goDonate(event?: Event) {
    event?.stopPropagation();
    if (!this.donateCtasAllowed) {
      return;
    }
    this.acknowledgeOnce();
    navigateToDonate(this.router);
  }

  dismiss(event: Event) {
    event.stopPropagation();
    this.acknowledgeOnce();
    this.setVisible(false);
  }

  private refreshPrompt() {
    if (!this.enabled || !this.donateCtasAllowed) {
      this.setVisible(false);
      return;
    }
    this.loadPrompt();
  }

  private loadPrompt() {
    this.donationService.getCampaignPrompt(this.variant).subscribe({
      next: prompt => {
        if (!this.donateCtasAllowed) {
          this.setVisible(false);
          return;
        }
        this.message = prompt.message;
        this.urgency = this.normalizeUrgency(prompt.urgency);
        this.setVisible(!!prompt.show);
        if (prompt.show) {
          this.acknowledgeOnce();
        }
      },
      error: () => this.setVisible(false)
    });
  }

  private normalizeUrgency(value: string | undefined): DonationCampaignUrgency {
    if (value === 'yellow' || value === 'red') {
      return value;
    }
    return 'normal';
  }

  private acknowledgeOnce() {
    if (this.acknowledged) {
      return;
    }
    this.acknowledged = true;
    this.donationService.acknowledgeCampaignPrompt().subscribe({ error: () => undefined });
  }

  private setVisible(show: boolean) {
    this.visible = show;
    this.visibilityChange.emit(show);
  }
}
