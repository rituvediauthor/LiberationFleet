import { Component, EventEmitter, Input, Output } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  CONTENT_REPORT_REASONS,
  ContentReportReason,
  ContentReportTargetType,
  ReportEvidenceSnapshot
} from '../../models/content-report.model';
import { ContentReportService } from '../../services/content-report.service';
import { ToastService } from '../toast/toast.component';
import { AccessibleDialogDirective } from '../../directives/accessible-dialog.directive';
import { CharCounterComponent } from '../char-counter/char-counter.component';
import { TextFieldLimits } from '../../utils/text-field-limits';

@Component({
  selector: 'app-report-content-dialog',
  standalone: true,
  imports: [CommonModule, FormsModule, AccessibleDialogDirective, CharCounterComponent],
  templateUrl: './report-content-dialog.component.html',
  styleUrl: './report-content-dialog.component.css'
})
export class ReportContentDialogComponent {
  @Input() visible = false;
  @Input() targetType: ContentReportTargetType = 'ChatMessage';
  @Input() targetResourceId: number | null = null;
  @Input() targetParentId: number | null = null;
  @Input() crewId: number | null = null;
  @Input() fleetId: number | null = null;
  @Input() evidenceTitle = '';
  @Input() evidenceText = '';
  @Input() evidenceAuthorUsername = '';
  @Input() evidenceMediaResourceIds: string[] = [];
  /** The server resolves the author (including anonymous authors), so blocking never needs their id here. */
  @Input() allowBlock = true;
  /** `block` always blocks the author and still files the report with the platform. */
  @Input() mode: 'report' | 'block' = 'report';

  @Output() dismissed = new EventEmitter<void>();
  @Output() submitted = new EventEmitter<{ reason: ContentReportReason; blocked: boolean }>();

  readonly reasons = CONTENT_REPORT_REASONS;
  readonly noteMaxLength = TextFieldLimits.note;
  reason: ContentReportReason | '' = '';
  note = '';
  alsoBlockAuthor = true;
  involvesMinorConfirmed = false;
  submitting = false;

  readonly onEscape = () => this.close();

  constructor(
    private reportService: ContentReportService,
    private toastService: ToastService
  ) {}

  get isBlockMode(): boolean {
    return this.mode === 'block';
  }

  private get blocksAuthor(): boolean {
    return this.isBlockMode || (this.allowBlock && this.alsoBlockAuthor);
  }

  get isCsam(): boolean {
    return this.reason === 'ChildSexualExploitation';
  }

  get canSubmit(): boolean {
    if (!this.reason || this.submitting) {
      return false;
    }
    if (this.isCsam && !this.involvesMinorConfirmed) {
      return false;
    }
    return true;
  }

  onBackdropClick(event: MouseEvent) {
    if ((event.target as HTMLElement).classList.contains('report-dialog-backdrop')) {
      this.close();
    }
  }

  close() {
    if (this.submitting) {
      return;
    }
    this.dismissed.emit();
  }

  submit() {
    if (!this.canSubmit || !this.reason) {
      return;
    }

    this.submitting = true;
    const snapshot: ReportEvidenceSnapshot = {
      text: this.evidenceText,
      title: this.evidenceTitle,
      authorUsername: this.evidenceAuthorUsername,
      mediaResourceIds: this.evidenceMediaResourceIds,
      attestation:
        'I decrypted this content with my authorized key (when encrypted) and believe this snapshot matches the reported item.',
      reportedAtClient: new Date().toISOString()
    };

    this.reportService.create({
      reason: this.reason,
      targetType: this.targetType,
      targetResourceId: this.targetResourceId,
      targetParentId: this.targetParentId,
      crewId: this.crewId,
      fleetId: this.fleetId,
      reporterNote: this.note.trim() || null,
      evidencePlaintextJson: this.reportService.buildEvidenceJson(snapshot),
      alsoBlockAuthor: this.blocksAuthor
    }).subscribe({
      next: result => {
        this.submitting = false;
        if (!result.success) {
          this.toastService.error(result.message || 'Failed to submit report');
          return;
        }
        const blocked = !!result.authorBlocked;
        this.toastService.success(
          this.isBlockMode && blocked ? 'User blocked and reported to moderators' : result.message || 'Report received'
        );
        this.submitted.emit({
          reason: this.reason as ContentReportReason,
          blocked
        });
        this.resetForm();
      },
      error: err => {
        this.submitting = false;
        this.toastService.error(err?.error?.message || 'Failed to submit report');
      }
    });
  }

  private resetForm() {
    this.reason = '';
    this.note = '';
    this.alsoBlockAuthor = true;
    this.involvesMinorConfirmed = false;
  }
}
