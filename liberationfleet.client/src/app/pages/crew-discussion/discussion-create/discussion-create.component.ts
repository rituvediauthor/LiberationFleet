import { Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { PageLayoutComponent, ActionBarButton } from '../../../components/page-layout/page-layout.component';
import { ProposalAttachmentPickerComponent } from '../../../components/proposal-attachment-picker/proposal-attachment-picker.component';
import { AttachPermissionNoteComponent } from '../../../components/attach-permission-note/attach-permission-note.component';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { CrewDiscussionService } from '../../../services/crew-discussion.service';
import { ProposalCryptoService } from '../../../services/crypto/proposal-crypto.service';
import { CrewService } from '../../../services/crew.service';
import { ProfileService } from '../../../services/profile.service';
import { ToastService } from '../../../components/toast/toast.component';
import { NavigationService } from '../../../services/navigation.service';
import { DiscussionConfig, DiscussionKind, getDiscussionConfig } from '../../../config/discussion.config';
import { PendingAttachment } from '../../../models/crew-discussion.model';
import { MentionAutocompleteDirective } from '../../../directives/mention-autocomplete.directive';
import { isControlInvalidForA11y } from '../../../utils/a11y-form.util';
import { TextFieldLimits } from '../../../utils/text-field-limits';
import { truncateNotificationPreview } from '../../../utils/notification-preview.util';
import { pendingAttachmentsAllowSubmit } from '../../../utils/pending-attachment.util';
import { ForumListPrefetchService } from '../../../services/forum-list-prefetch.service';
import { EventScheduleFieldComponent } from '../../../components/event-schedule-field/event-schedule-field.component';
import { eventStartError, fromDateTimeLocalValue } from '../../../utils/forum-event.util';

@Component({
  selector: 'app-discussion-create',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, PageLayoutComponent, ProposalAttachmentPickerComponent, AttachPermissionNoteComponent, MentionAutocompleteDirective, CharCounterComponent, EventScheduleFieldComponent],
  templateUrl: './discussion-create.component.html',
  styleUrl: './discussion-create.component.css'
})
export class DiscussionCreateComponent implements OnInit {
  config!: DiscussionConfig;
  form!: FormGroup;
  backButton!: ActionBarButton;
  createButton!: ActionBarButton;
  attachments: PendingAttachment[] = [];
  isSubmitting = false;
  crewId = 0;
  canAttachFiles = false;
  mentionedUserIds: number[] = [];
  authorDisplayName = '';
  makeEvent = false;
  eventStartValue = '';
  readonly titleMaxLength = TextFieldLimits.title;
  readonly descriptionMaxLength = TextFieldLimits.longBody;

  private fb = inject(FormBuilder);
  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private discussionService = inject(CrewDiscussionService);
  private discussionCrypto = inject(ProposalCryptoService);
  private crewService = inject(CrewService);
  private profileService = inject(ProfileService);
  private toastService = inject(ToastService);
  private forumPrefetch = inject(ForumListPrefetchService);

  ngOnInit() {
    const kind = this.route.snapshot.data['discussionKind'] as DiscussionKind;
    this.config = getDiscussionConfig(kind);

    this.form = this.fb.group({
      title: ['', [Validators.required, Validators.maxLength(this.titleMaxLength)]],
      description: ['', [Validators.required, Validators.maxLength(this.descriptionMaxLength)]],
      isAdultContent: [false]
    });

    this.backButton = this.navigation.createBackButton([this.config.listRoute]);

    this.updateCreateButton();

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.crewId = membership.crewId ?? 0;
        this.canAttachFiles = membership.canAttachFilesToCrewContent ?? false;
      }
    });

    this.profileService.getProfile().subscribe({
      next: profile => {
        this.authorDisplayName = profile.username;
      }
    });

    this.form.statusChanges.subscribe(() => this.updateCreateButton());
    this.form.valueChanges.subscribe(() => this.updateCreateButton());
  }

  /** Only shown once a value is entered, so an empty picker doesn't start out red. */
  get eventError(): string | null {
    return this.eventStartValue ? eventStartError(this.makeEvent, this.eventStartValue) : null;
  }

  isInvalid(controlName: string): boolean {
    return isControlInvalidForA11y(this.form?.get(controlName));
  }

  onAttachmentsChange() {
    this.updateCreateButton();
  }

  onSubmit() {
    if (this.form.invalid || this.isSubmitting || this.crewId <= 0) {
      return;
    }
    if (!pendingAttachmentsAllowSubmit(this.attachments)) {
      this.toastService.error('Wait for attachments to finish processing, or cancel them.');
      return;
    }
    const eventError = eventStartError(this.makeEvent, this.eventStartValue);
    if (eventError) {
      this.toastService.error(eventError);
      return;
    }
    const eventStartsAt = this.makeEvent ? fromDateTimeLocalValue(this.eventStartValue) : null;

    this.isSubmitting = true;
    this.updateCreateButton();

    const { title, description, isAdultContent } = this.form.getRawValue();
    this.discussionCrypto.encryptProposalPayload(
      this.crewId,
      {
        title: title.trim(),
        description: description.trim(),
        authorDisplayName: this.authorDisplayName
      },
      this.attachments
    ).then(encrypted => {
      this.discussionService.createPost(this.config, {
        ...encrypted,
        isAdultContent: !!isAdultContent,
        mentionedUserIds: this.mentionedUserIds,
        notificationPreview: truncateNotificationPreview(description.trim()),
        eventStartsAt
      }).subscribe({
        next: result => {
          if (result.success) {
            this.forumPrefetch.invalidate();
            this.toastService.success(result.message || 'Post created');
            this.router.navigate([this.config.listRoute]);
            return;
          }
          this.toastService.error(result.message || 'Failed to create post');
          this.isSubmitting = false;
          this.updateCreateButton();
        },
        error: err => {
          this.toastService.error(err?.error?.message || 'Failed to create post');
          this.isSubmitting = false;
          this.updateCreateButton();
        }
      });
    }).catch(error => {
      this.toastService.error(error instanceof Error ? error.message : 'Failed to encrypt post content.');
      this.isSubmitting = false;
      this.updateCreateButton();
    });
  }

  updateCreateButton() {
    this.createButton = {
      label: 'Create',
      type: 'primary',
      disabled: this.isSubmitting
        || this.form.invalid
        || !pendingAttachmentsAllowSubmit(this.attachments)
        || !!eventStartError(this.makeEvent, this.eventStartValue),
      onClick: () => this.onSubmit()
    };
  }
}

