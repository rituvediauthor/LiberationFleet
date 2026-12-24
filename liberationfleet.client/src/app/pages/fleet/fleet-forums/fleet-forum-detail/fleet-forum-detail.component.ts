import { Component, ElementRef, OnDestroy, OnInit, ViewChild, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { FleetService } from '../../../../services/fleet.service';
import { ProposalCryptoService } from '../../../../services/crypto/proposal-crypto.service';
import { ToastService } from '../../../../components/toast/toast.component';
import { ProposalAttachmentDisplayComponent } from '../../../../components/proposal-attachment-display/proposal-attachment-display.component';
import { ProposalAttachmentPickerComponent } from '../../../../components/proposal-attachment-picker/proposal-attachment-picker.component';
import { AttachPermissionNoteComponent } from '../../../../components/attach-permission-note/attach-permission-note.component';
import { CharCounterComponent } from '../../../../components/char-counter/char-counter.component';
import { LibraryImageCarouselComponent } from '../../../../components/library-image-carousel/library-image-carousel.component';
import { AdultContentGateComponent } from '../../../../components/adult-content-gate/adult-content-gate.component';
import {
  FleetForumComment,
  FleetForumPost,
  PendingAttachment,
  ProposalAttachment
} from '../../../../models/fleet-forum.model';
import { ProposalComment, ProposalDetail, ResolvedAttachment } from '../../../../models/proposal.model';
import { AuthService } from '../../../../services/auth.service';
import { getUserIdFromToken } from '../../../../utils/jwt.util';
import { TextFieldLimits } from '../../../../utils/text-field-limits';
import { AdultContentService } from '../../../../services/adult-content.service';
import { NavigationService } from '../../../../services/navigation.service';
import { NotificationContentService } from '../../../../services/notification-content.service';
import { ContentPreferenceService } from '../../../../services/content-preference.service';
import { ProfileService } from '../../../../services/profile.service';
import { EncryptionContentService, EncryptionReloadHandle } from '../../../../services/encryption-content.service';
import { MentionAutocompleteDirective } from '../../../../directives/mention-autocomplete.directive';
import { isMentionSelectionPending } from '../../../../utils/mention-focus.util';
import { NotificationTargetDirective } from '../../../../directives/notification-target.directive';
import { MentionTextComponent } from '../../../../components/mention-text/mention-text.component';
import { ReportContentDialogComponent } from '../../../../components/report-content-dialog/report-content-dialog.component';
import { AuthorIdentityComponent } from '../../../../components/author-identity/author-identity.component';
import { ForumEngagementBarComponent } from '../../../../components/forum-engagement-bar/forum-engagement-bar.component';
import { ForumCommentLikeComponent } from '../../../../components/forum-comment-like/forum-comment-like.component';
import { ContentLikersDialogComponent } from '../../../../components/content-likers-dialog/content-likers-dialog.component';
import { ContentReportTargetType } from '../../../../models/content-report.model';
import { ContentLiker } from '../../../../models/gift.model';
import { CrewService } from '../../../../services/crew.service';
import { truncateNotificationPreview } from '../../../../utils/notification-preview.util';
import { pendingAttachmentsAllowSubmit } from '../../../../utils/pending-attachment.util';
import {
  commentRepliesNeedLoad,
  mergeCommentRepliesById
} from '../../../../utils/comment-replies.util';
import {
  clearNotificationHighlightParams,
  readNotificationHighlightId
} from '../../../../utils/notification-deep-link.util';
import { ComposerFooterPadDirective } from '../../../../directives/composer-footer-pad.directive';
import { LocationHeaderComponent } from '../../../../components/location-header/location-header.component';
import { injectLocationHeaderInfo } from '../../../../utils/inject-location-header';
import { LocationHeaderInfo } from '../../../../utils/location-header.util';
import { OutsideMenuCloseDirective } from '../../../../directives/outside-menu-close.directive';
import { EventScheduleFieldComponent } from '../../../../components/event-schedule-field/event-schedule-field.component';
import { ForumEventPanelComponent } from '../../../../components/forum-event-panel/forum-event-panel.component';
import { eventStartError, fromDateTimeLocalValue, toDateTimeLocalValue } from '../../../../utils/forum-event.util';

@Component({
    selector: 'app-fleet-forum-detail',
    imports: [
        CommonModule,
        FormsModule,
        ProposalAttachmentDisplayComponent,
        ProposalAttachmentPickerComponent,
        AttachPermissionNoteComponent,
        CharCounterComponent,
        LibraryImageCarouselComponent,
        AdultContentGateComponent,
        MentionAutocompleteDirective,
        MentionTextComponent,
        ReportContentDialogComponent,
        AuthorIdentityComponent,
        ForumEngagementBarComponent,
        ForumCommentLikeComponent,
        ContentLikersDialogComponent,
        LocationHeaderComponent,
        NotificationTargetDirective,
        ComposerFooterPadDirective,
        OutsideMenuCloseDirective,
        EventScheduleFieldComponent,
        ForumEventPanelComponent
    ],
    templateUrl: './fleet-forum-detail.component.html',
    styleUrls: ['../../../../styles/content-thread.css', './fleet-forum-detail.component.css']
})
export class FleetForumDetailComponent implements OnInit, OnDestroy {
  @ViewChild('detailScroll') detailScroll?: ElementRef<HTMLElement>;

  private readonly baseLocationHeader = injectLocationHeaderInfo();

  get locationHeaderView(): LocationHeaderInfo | null {
    if (!this.baseLocationHeader) {
      return null;
    }
    const pageLabel = this.post?.title?.trim() || this.baseLocationHeader.pageLabel;
    return { ...this.baseLocationHeader, pageLabel };
  }

  post: FleetForumPost | null = null;
  loading = true;
  loadError = '';
  fleetId = 0;
  canAttachFiles = false;
  authorDisplayName = '';
  commentText = '';
  readonly commentMaxLength = TextFieldLimits.message;
  mentionedUserIds: number[] = [];
  commentFocused = false;
  commentUiMinimized = false;
  pickingFile = false;
  replyParentId: number | null = null;
  posting = false;
  savingEdit = false;
  editing = false;
  likingPost = false;
  likingCommentId: number | null = null;
  editTitle = '';
  editDescription = '';
  editMentionedUserIds: number[] = [];
  keptEditAttachments: ProposalAttachment[] = [];
  newEditAttachments: PendingAttachment[] = [];
  editMakeEvent = false;
  editEventStartValue = '';
  commentAttachments: PendingAttachment[] = [];
  keptCommentEditAttachments: ProposalAttachment[] = [];
  editingCommentId: number | null = null;
  editingCommentParentId: number | null = null;
  openCommentMenuId: number | null = null;
  openPostMenu = false;
  currentUserId: number | null = null;
  showAdultGate = false;
  contentRevealed = true;
  showReportDialog = false;
  reportMode: 'report' | 'block' = 'report';
  reportTargetType: ContentReportTargetType = 'ForumPost';
  reportTargetResourceId: number | null = null;
  reportTargetParentId: number | null = null;
  reportEvidenceTitle = '';
  reportEvidenceText = '';
  reportEvidenceAuthorUsername = '';
  reportMediaIds: string[] = [];
  highlightId: number | null = null;
  notifyPrefix = '';
  likersDialogOpen = false;
  likersDialogLoading = false;
  likersDialogItems: ContentLiker[] = [];
  likersDialogTitle = 'Liked by';

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private notificationContent = inject(NotificationContentService);
  private fleetService = inject(FleetService);
  private forumCrypto = inject(ProposalCryptoService);
  private toastService = inject(ToastService);
  private authService = inject(AuthService);
  private adultContentService = inject(AdultContentService);
  private contentPreferenceService = inject(ContentPreferenceService);
  private profileService = inject(ProfileService);
  private crewService = inject(CrewService);
  private encryptionContent = inject(EncryptionContentService);
  private encryptionReload?: EncryptionReloadHandle;

  ngOnInit() {
    const postId = this.postId;
    this.highlightId = readNotificationHighlightId(this.route);
    clearNotificationHighlightParams(this.router, this.route);
    if (this.highlightId == null && postId && this.navigation.cameFromNotifications()) {
      this.highlightId = postId;
    }
    this.notifyPrefix = `/app/fleet/forums/${postId}`;
    if (postId) {
      this.notificationContent.markVisited(this.notifyPrefix, postId);
    }

    const token = this.authService.getToken();
    this.currentUserId = token ? getUserIdFromToken(token) : null;

    this.encryptionReload = this.encryptionContent.watchForUnlockAfterInitialLoad(() => this.loadPost());

    this.profileService.getProfile().subscribe({
      next: profile => {
        this.authorDisplayName = profile.username;
      }
    });

    this.crewService.getMembership().subscribe({
      next: membership => {
        this.canAttachFiles = membership.canAttachFilesToFleetContent ?? false;
      }
    });

    this.fleetService.getStatus().subscribe({
      next: async status => {
        this.fleetId = status.fleetId ?? 0;
        await this.encryptionContent.whenReady();
        this.contentPreferenceService.ensureLoaded().subscribe({
          next: () => this.loadPost(),
          error: () => this.loadPost()
        });
        this.encryptionReload?.markInitialLoadDone();
      },
      error: () => {
        this.loadError = 'Failed to load fleet status';
        this.loading = false;
      }
    });
  }

  ngOnDestroy() {
    this.encryptionReload?.subscription.unsubscribe();
  }

  get postId(): number {
    return Number(this.route.snapshot.paramMap.get('id'));
  }

  get carouselImages(): string[] {
    return (this.post?.resolvedAttachments ?? [])
      .filter(attachment => attachment.type === 'image' && attachment.dataUrl)
      .map(attachment => attachment.dataUrl!);
  }

  get nonImageAttachments(): ResolvedAttachment[] {
    return (this.post?.resolvedAttachments ?? []).filter(attachment => attachment.type !== 'image');
  }

  closeMenus() {
    this.openCommentMenuId = null;
    this.openPostMenu = false;
  }

  goBack() {
    this.navigation.back(['/app/fleet/forums']);
  }

  onAdultGateConfirmed() {
    const resourceKey = this.adultContentService.resourceKey('forum', this.postId);
    this.adultContentService.grantConsent(resourceKey);
    this.showAdultGate = false;
    this.contentRevealed = true;
  }

  onAdultGateDeclined() {
    this.showAdultGate = false;
    this.goBack();
  }

  onCommentFocus() {
    this.commentUiMinimized = false;
    this.commentFocused = true;
  }

  attachReasonOpen = false;

  onAttachReasonOpenChange(open: boolean) {
    this.attachReasonOpen = open;
    if (open) {
      this.commentUiMinimized = false;
      this.commentFocused = true;
    }
  }

  onCommentBlur() {
    setTimeout(() => {
      if (this.pickingFile || this.attachReasonOpen || isMentionSelectionPending()) {
        this.commentUiMinimized = false;
        this.commentFocused = true;
        return;
      }
      if (document.activeElement?.classList.contains('mention-composer-input')) {
        this.commentFocused = true;
        return;
      }
      if (this.commentText.trim() || this.commentAttachments.length > 0 || this.editingCommentId != null || this.replyParentId != null) {
        this.commentFocused = true;
        return;
      }
      this.commentFocused = false;
      this.replyParentId = null;
    }, 200);
  }

  onFileDialogOpenChange(open: boolean) {
    this.pickingFile = open;
    if (open) {
      this.commentUiMinimized = false;
      this.commentFocused = true;
      return;
    }
    setTimeout(() => {
      if (this.pickingFile) {
        return;
      }
      if (this.commentAttachments.length > 0 || this.commentText.trim() || this.editingCommentId != null || this.replyParentId != null) {
        this.commentUiMinimized = false;
        this.commentFocused = true;
        return;
      }
      this.commentFocused = false;
      this.replyParentId = null;
    }, 0);
  }

  get commentExpanded(): boolean {
    if (this.commentUiMinimized && !this.attachReasonOpen) {
      return false;
    }
    return (
      this.commentFocused ||
      this.pickingFile ||
      this.attachReasonOpen ||
      this.commentAttachments.length > 0 ||
      this.editingCommentId != null ||
      !!this.commentText.trim()
    );
  }

  minimizeCommentComposer() {
    this.commentUiMinimized = true;
    this.commentFocused = false;
    const active = document.activeElement as HTMLElement | null;
    active?.blur?.();
  }

  onBackAction() {
    if (this.commentExpanded) {
      this.minimizeCommentComposer();
      return;
    }
    this.goBack();
  }

  isOwnComment(comment: FleetForumComment): boolean {
    return this.currentUserId != null && comment.authorUserId === this.currentUserId;
  }

  get isOwnPost(): boolean {
    return this.post != null && this.currentUserId != null && this.post.authorUserId === this.currentUserId;
  }

  openReportPost(mode: 'report' | 'block' = 'report') {
    if (!this.post) {
      return;
    }
    this.openPostMenu = false;
    this.reportMode = mode;
    this.reportTargetType = 'ForumPost';
    this.reportTargetResourceId = this.post.id;
    this.reportTargetParentId = null;
    this.reportEvidenceTitle = this.post.title ?? '';
    this.reportEvidenceText = this.post.description ?? this.post.body ?? '';
    this.reportEvidenceAuthorUsername = this.post.authorUsername ?? '';
    this.reportMediaIds = (this.post.resolvedAttachments ?? []).map(a => a.resourceId);
    this.showReportDialog = true;
  }

  openReportComment(
    comment: FleetForumComment,
    _parentCommentId: number | null = null,
    event?: Event,
    mode: 'report' | 'block' = 'report'
  ) {
    event?.stopPropagation();
    this.openCommentMenuId = null;
    this.reportMode = mode;
    this.reportTargetType = 'ForumComment';
    this.reportTargetResourceId = comment.id;
    this.reportTargetParentId = this.post?.id ?? null;
    this.reportEvidenceTitle = '';
    this.reportEvidenceText = comment.body ?? '';
    this.reportEvidenceAuthorUsername = comment.authorUsername ?? '';
    this.reportMediaIds = (comment.resolvedAttachments ?? []).map(a => a.resourceId);
    this.showReportDialog = true;
  }

  onReportDismissed() {
    this.showReportDialog = false;
  }

  onReportSubmitted(result: { blocked: boolean }) {
    this.showReportDialog = false;
    if (!result.blocked) {
      return;
    }
    if (this.reportTargetType === 'ForumPost') {
      this.goBack();
    } else {
      this.loadPost({ silent: true });
    }
  }

  toggleCommentMenu(commentId: number, event: Event) {
    event.stopPropagation();
    this.openPostMenu = false;
    this.openCommentMenuId = this.openCommentMenuId === commentId ? null : commentId;
  }

  togglePostMenu(event: Event) {
    event.stopPropagation();
    this.openCommentMenuId = null;
    this.openPostMenu = !this.openPostMenu;
  }

  startEditComment(comment: FleetForumComment, parentCommentId: number | null = null, event?: Event) {
    event?.stopPropagation();
    this.openCommentMenuId = null;
    this.editingCommentId = comment.id;
    this.editingCommentParentId = parentCommentId;
    this.replyParentId = parentCommentId;
    this.commentText = comment.body ?? '';
    this.keptCommentEditAttachments = (comment.resolvedAttachments ?? []).map(attachment => ({
      resourceId: attachment.resourceId,
      type: attachment.type,
      fileName: attachment.fileName,
      mimeType: attachment.mimeType
    }));
    this.commentAttachments = [];
    this.mentionedUserIds = [];
    this.commentUiMinimized = false;
    this.commentFocused = true;
  }

  cancelEditComment() {
    this.editingCommentId = null;
    this.editingCommentParentId = null;
    this.commentText = '';
    this.mentionedUserIds = [];
    this.commentAttachments = [];
    this.keptCommentEditAttachments = [];
    this.commentFocused = false;
    this.replyParentId = null;
  }

  removeKeptCommentAttachment(index: number) {
    this.keptCommentEditAttachments.splice(index, 1);
  }

  formatCommentAuthor(comment: FleetForumComment, siblingReplies?: FleetForumComment[]): string {
    if (!comment.replyToCommentId) {
      return comment.authorUsername;
    }

    const targetName = comment.replyToUsername
      ?? siblingReplies?.find(reply => reply.id === comment.replyToCommentId)?.authorUsername
      ?? 'User';
    return `${comment.authorUsername} > ${targetName}`;
  }

  startReply(comment: FleetForumComment) {
    this.replyParentId = comment.id;
    this.commentUiMinimized = false;
    this.commentFocused = true;
  }

  startEdit() {
    if (!this.post?.canEdit) {
      return;
    }

    this.openPostMenu = false;
    this.editing = true;
    this.editTitle = this.post.title ?? '';
    this.editDescription = this.post.description ?? this.post.body ?? '';
    this.editMentionedUserIds = [];
    this.keptEditAttachments = [...(this.post.attachments ?? [])];
    this.newEditAttachments = [];
    this.editMakeEvent = !!this.post.eventStartsAt;
    this.editEventStartValue = toDateTimeLocalValue(this.post.eventStartsAt);
  }

  cancelEdit() {
    this.editing = false;
    this.editTitle = '';
    this.editDescription = '';
    this.editMentionedUserIds = [];
    this.keptEditAttachments = [];
    this.newEditAttachments = [];
    this.editMakeEvent = false;
    this.editEventStartValue = '';
  }

  get editEventError(): string | null {
    return eventStartError(this.editMakeEvent, this.editEventStartValue, this.post?.eventStartsAt);
  }

  removeKeptAttachment(index: number) {
    this.keptEditAttachments.splice(index, 1);
  }

  async saveEdit() {
    if (!this.post?.canEdit || this.savingEdit || this.fleetId <= 0) {
      return;
    }
    if (!pendingAttachmentsAllowSubmit(this.newEditAttachments)) {
      this.toastService.error('Wait for attachments to finish processing, or cancel them.');
      return;
    }

    const title = this.editTitle.trim();
    const description = this.editDescription.trim();
    if (!title || !description) {
      this.toastService.error('Title and description are required');
      return;
    }
    const eventError = this.editEventError;
    if (eventError) {
      this.toastService.error(eventError);
      return;
    }
    const eventStartsAt = this.editMakeEvent ? fromDateTimeLocalValue(this.editEventStartValue) : null;

    this.savingEdit = true;
    try {
      const encrypted = await this.forumCrypto.encryptProposalPayload(
        { fleetId: this.fleetId },
        {
          title,
          description,
          authorDisplayName: this.authorDisplayName
        },
        this.newEditAttachments,
        this.keptEditAttachments
      );

      this.fleetService.updateForum(this.post.id, {
        ...encrypted,
        mentionedUserIds: this.editMentionedUserIds,
        eventStartsAt
      }).subscribe({
        next: result => {
          this.savingEdit = false;
          if (result.success) {
            this.toastService.success('Post updated');
            this.cancelEdit();
            this.loadPost();
            return;
          }
          this.toastService.error(result.message || 'Failed to update post');
        },
        error: () => {
          this.savingEdit = false;
          this.toastService.error('Failed to update post');
        }
      });
    } catch {
      this.savingEdit = false;
      this.toastService.error('Failed to encrypt post content');
    }
  }

  async postComment() {
    const hasContent = this.commentText.trim() || this.commentAttachments.length > 0 || this.keptCommentEditAttachments.length > 0;
    if (!this.post || !hasContent || this.posting || this.fleetId <= 0) {
      return;
    }
    if (!pendingAttachmentsAllowSubmit(this.commentAttachments)) {
      this.toastService.error('Wait for attachments to finish processing, or cancel them.');
      return;
    }

    const body = this.commentText.trim();
    const pendingAttachments = [...this.commentAttachments];
    const parentCommentId = this.replyParentId;
    const editingCommentId = this.editingCommentId;

    this.posting = true;
    try {
      const encrypted = await this.forumCrypto.encryptCommentPayload(
        { fleetId: this.fleetId },
        {
          body,
          authorDisplayName: this.authorDisplayName
        },
        pendingAttachments,
        this.keptCommentEditAttachments
      );

      const request$ = editingCommentId
        ? this.fleetService.updateForumComment(this.post.id, editingCommentId, {
          ...encrypted,
          mentionedUserIds: this.mentionedUserIds
        })
        : this.fleetService.createForumComment(this.post.id, {
          parentCommentId: parentCommentId ?? undefined,
          ...encrypted,
          notificationPreview: truncateNotificationPreview(body),
          mentionedUserIds: this.mentionedUserIds
        });

      request$.subscribe({
        next: result => {
          this.posting = false;
          if (result.success) {
            if (!editingCommentId && result.commentId) {
              this.insertPostedComment(result.commentId, body, pendingAttachments, parentCommentId);
            } else {
              this.refreshPostPreservingScroll();
            }
            this.commentText = '';
            this.mentionedUserIds = [];
            this.commentAttachments = [];
            this.keptCommentEditAttachments = [];
            this.commentFocused = false;
            this.replyParentId = null;
            this.editingCommentId = null;
            this.editingCommentParentId = null;
            this.toastService.success(editingCommentId ? 'Comment updated' : 'Comment posted');
            return;
          }
          this.toastService.error(
            result.message || (editingCommentId ? 'Failed to update comment' : 'Failed to post comment')
          );
        },
        error: () => {
          this.posting = false;
          this.toastService.error(editingCommentId ? 'Failed to update comment' : 'Failed to post comment');
        }
      });
    } catch {
      this.posting = false;
      this.toastService.error('Failed to encrypt comment');
    }
  }

  togglePostLike() {
    if (!this.post || this.likingPost) {
      return;
    }
    this.likingPost = true;
    const notificationPreview = truncateNotificationPreview(
      this.post.description || this.post.body || this.post.descriptionPreview || this.post.title
    );
    this.fleetService.toggleForumPostLike(this.post.id, notificationPreview).subscribe({
      next: response => {
        this.likingPost = false;
        if (!response.success || !this.post) {
          this.toastService.error(response.message || 'Failed to update like');
          return;
        }
        this.post.likedByCurrentUser = response.liked;
        this.post.likeCount = response.likeCount;
      },
      error: () => {
        this.likingPost = false;
        this.toastService.error('Failed to update like');
      }
    });
  }

  openPostLikers() {
    if (!this.post) {
      return;
    }
    this.likersDialogTitle = 'Liked by';
    this.likersDialogOpen = true;
    this.likersDialogLoading = true;
    this.likersDialogItems = [];
    this.fleetService.getForumPostLikers(this.post.id).subscribe({
      next: items => {
        this.likersDialogLoading = false;
        this.likersDialogItems = items;
      },
      error: err => {
        this.likersDialogLoading = false;
        this.likersDialogOpen = false;
        this.toastService.error(err?.message ?? 'Failed to load likers');
      }
    });
  }

  openCommentLikers(comment: FleetForumComment) {
    if (!this.post) {
      return;
    }
    this.likersDialogTitle = 'Liked by';
    this.likersDialogOpen = true;
    this.likersDialogLoading = true;
    this.likersDialogItems = [];
    this.fleetService.getForumCommentLikers(this.post.id, comment.id).subscribe({
      next: items => {
        this.likersDialogLoading = false;
        this.likersDialogItems = items;
      },
      error: err => {
        this.likersDialogLoading = false;
        this.likersDialogOpen = false;
        this.toastService.error(err?.message ?? 'Failed to load likers');
      }
    });
  }

  closeLikersDialog() {
    this.likersDialogOpen = false;
    this.likersDialogItems = [];
  }

  toggleCommentLike(comment: FleetForumComment) {
    if (!this.post || this.likingCommentId === comment.id) {
      return;
    }
    this.likingCommentId = comment.id;
    const notificationPreview = truncateNotificationPreview(comment.body);
    this.fleetService
      .toggleForumCommentLike(this.post.id, comment.id, notificationPreview)
      .subscribe({
      next: response => {
        this.likingCommentId = null;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to update like');
          return;
        }
        comment.likedByCurrentUser = response.liked;
        comment.likeCount = response.likeCount;
      },
      error: () => {
        this.likingCommentId = null;
        this.toastService.error('Failed to update like');
      }
    });
  }

  toggleReplies(comment: FleetForumComment) {
    if (comment.repliesExpanded && comment.replies) {
      comment.repliesExpanded = false;
      return;
    }

    if (comment.replies && !commentRepliesNeedLoad(comment.replyCount, comment.replies)) {
      comment.repliesExpanded = true;
      return;
    }

    this.loadCommentReplies(comment.id);
  }

  deletePost() {
    if (!this.post?.canDelete) {
      return;
    }

    this.openPostMenu = false;
    this.fleetService.deleteForum(this.post.id).subscribe({
      next: result => {
        if (result.success) {
          this.toastService.success('Post deleted');
          this.goBack();
          return;
        }
        this.toastService.error(result.message || 'Failed to delete post');
      },
      error: () => this.toastService.error('Failed to delete post')
    });
  }

  canPostComment(): boolean {
    const hasContent = Boolean(
      this.commentText.trim() || this.commentAttachments.length > 0 || this.keptCommentEditAttachments.length > 0
    );
    return hasContent
      && this.commentText.length <= this.commentMaxLength
      && pendingAttachmentsAllowSubmit(this.commentAttachments);
  }

  attachmentsReadyForEdit(): boolean {
    return pendingAttachmentsAllowSubmit(this.newEditAttachments);
  }

  onAttachmentsChange() {
    // Triggers change detection so post/save button gating updates during compress.
  }

  retryLoad(): void {
    this.loadPost();
  }

  private insertPostedComment(
    commentId: number,
    body: string,
    pendingAttachments: PendingAttachment[],
    parentCommentId: number | null
  ) {
    if (!this.post) {
      return;
    }

    const token = this.authService.getToken();
    const authorUserId = token ? getUserIdFromToken(token) ?? 0 : 0;
    const { threadRootId, replyToCommentId, replyToUsername } = parentCommentId
      ? this.resolveReplyTargets(parentCommentId)
      : {
          threadRootId: null as number | null,
          replyToCommentId: null as number | null,
          replyToUsername: null as string | null
        };

    const newComment: FleetForumComment = {
      id: commentId,
      authorUserId,
      authorUsername: this.authorDisplayName,
      parentCommentId: threadRootId,
      replyToCommentId,
      replyToUsername,
      createdAt: new Date().toISOString(),
      replyCount: 0,
      hasEncryptedContent: true,
      body,
      resolvedAttachments: pendingAttachments.map(attachment => ({
        resourceId: attachment.resourceId,
        type: attachment.type,
        fileName: attachment.file?.name,
        mimeType: attachment.file?.type,
        dataUrl: attachment.previewUrl
      }))
    };

    if (!parentCommentId) {
      this.post = {
        ...this.post,
        comments: [newComment, ...this.post.comments]
      };
      return;
    }

    const root = this.post.comments.find(comment => comment.id === threadRootId);
    const needsLoad = !!root && commentRepliesNeedLoad(root.replyCount, root.replies);

    this.post = {
      ...this.post,
      comments: this.post.comments.map(comment => {
        if (comment.id !== threadRootId) {
          return comment;
        }

        const replies = mergeCommentRepliesById(comment.replies, [newComment]);
        return {
          ...comment,
          replyCount: Math.max(comment.replyCount + 1, replies.length),
          repliesExpanded: true,
          replies
        };
      })
    };

    if (needsLoad && threadRootId != null) {
      this.loadCommentReplies(threadRootId, newComment);
    }
  }

  private loadCommentReplies(commentOrId: FleetForumComment | number, ensureReply?: FleetForumComment) {
    const commentId = typeof commentOrId === 'number' ? commentOrId : commentOrId.id;
    this.fleetService.getForumCommentReplies(this.postId, commentId).subscribe({
      next: async response => {
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to load replies');
          return;
        }
        if (!this.post) {
          return;
        }

        const current = this.post.comments.find(comment => comment.id === commentId);
        const replies = response.items ?? [];
        const decrypted = this.fleetId > 0
          ? await this.forumCrypto.decryptComments(
            replies as unknown as ProposalComment[],
            { fleetId: this.fleetId }
          ) as unknown as FleetForumComment[]
          : replies;
        const merged = mergeCommentRepliesById(
          current?.replies,
          decrypted,
          ensureReply ? [ensureReply] : undefined
        );
        this.post = {
          ...this.post,
          comments: this.post.comments.map(comment => {
            if (comment.id !== commentId) {
              return comment;
            }
            return {
              ...comment,
              replies: merged,
              replyCount: Math.max(comment.replyCount, merged.length),
              repliesExpanded: true
            };
          })
        };
      },
      error: () => this.toastService.error('Failed to load replies')
    });
  }

  private resolveReplyTargets(parentCommentId: number): {
    threadRootId: number;
    replyToCommentId: number | null;
    replyToUsername: string | null;
  } {
    const topLevel = this.post!.comments.find(comment => comment.id === parentCommentId);
    if (topLevel) {
      return { threadRootId: parentCommentId, replyToCommentId: null, replyToUsername: null };
    }

    for (const comment of this.post!.comments) {
      const reply = comment.replies?.find(item => item.id === parentCommentId);
      if (reply) {
        return {
          threadRootId: comment.id,
          replyToCommentId: parentCommentId,
          replyToUsername: reply.authorUsername
        };
      }
    }

    return { threadRootId: parentCommentId, replyToCommentId: null, replyToUsername: null };
  }

  private refreshPostPreservingScroll() {
    const scrollEl = this.detailScroll?.nativeElement;
    const scrollTop = scrollEl?.scrollTop ?? 0;
    const expandedCommentIds = new Set(
      this.post?.comments
        .filter(comment => comment.repliesExpanded)
        .map(comment => comment.id) ?? []
    );
    const preservedReplies = new Map(
      (this.post?.comments ?? [])
        .filter(comment => comment.replies?.length)
        .map(comment => [comment.id, comment.replies!] as const)
    );

    this.loadPost({
      silent: true,
      onLoaded: () => {
        if (!this.post) {
          return;
        }

        this.post.comments = this.post.comments.map(comment => ({
          ...comment,
          replies: preservedReplies.get(comment.id) ?? comment.replies,
          repliesExpanded: expandedCommentIds.has(comment.id) ? true : comment.repliesExpanded
        }));

        requestAnimationFrame(() => {
          if (scrollEl) {
            scrollEl.scrollTop = scrollTop;
          }
        });
      }
    });
  }

  private loadPost(options?: { silent?: boolean; onLoaded?: () => void }) {
    if (!options?.silent) {
      this.loading = true;
      this.loadError = '';
    }

    this.fleetService.getForum(this.postId).subscribe({
      next: async response => {
        try {
          if (!response.success || !response.post) {
            if (!options?.silent) {
              this.post = null;
              this.loading = false;
            }
            this.loadError = response.message || 'Failed to load post';
            this.toastService.error(this.loadError);
            return;
          }

          const post = response.post;
          if (this.fleetId > 0) {
            this.post = await this.forumCrypto.decryptDetail(
              post as unknown as ProposalDetail,
              { fleetId: this.fleetId }
            ) as unknown as FleetForumPost;
          } else {
            this.post = post;
          }

          const resourceKey = this.adultContentService.resourceKey('forum', this.postId);
          if (this.adultContentService.needsAgeGate(this.post.isAdultContent, resourceKey)) {
            this.showAdultGate = true;
            this.contentRevealed = false;
          } else {
            this.contentRevealed = true;
          }

          this.expandHighlightedReply();
          options?.onLoaded?.();
        } catch (error: unknown) {
          if (!options?.silent) {
            this.post = null;
          }
          this.loadError = error instanceof Error
            ? error.message
            : 'Failed to decrypt post';
          this.toastService.error(this.loadError);
        } finally {
          if (!options?.silent) {
            this.loading = false;
          }
        }
      },
      error: err => {
        if (!options?.silent) {
          this.loading = false;
        }
        this.loadError = err?.error?.message ?? err?.message ?? 'Failed to load post';
        this.toastService.error(this.loadError);
      }
    });
  }

  private expandHighlightedReply() {
    if (!this.post || !this.highlightId || this.highlightId === this.post.id) {
      return;
    }

    if (this.post.comments.some(comment => comment.id === this.highlightId)) {
      return;
    }

    for (const comment of this.post.comments) {
      if (comment.replies?.some(reply => reply.id === this.highlightId)) {
        comment.repliesExpanded = true;
        return;
      }
    }

    const candidates = this.post.comments.filter(comment => comment.replyCount > 0);
    const tryNext = (index: number) => {
      if (index >= candidates.length || !this.post) {
        return;
      }
      const comment = candidates[index];
      if (comment.replies?.length) {
        if (comment.replies.some(reply => reply.id === this.highlightId)) {
          comment.repliesExpanded = true;
        } else {
          tryNext(index + 1);
        }
        return;
      }
      this.fleetService.getForumCommentReplies(this.postId, comment.id).subscribe({
        next: async response => {
          if (!response.success) {
            tryNext(index + 1);
            return;
          }
          const replies = response.items ?? [];
          comment.replies = this.fleetId > 0
            ? await this.forumCrypto.decryptComments(
              replies as unknown as ProposalComment[],
              { fleetId: this.fleetId }
            ) as unknown as FleetForumComment[]
            : replies;
          if (comment.replies.some(reply => reply.id === this.highlightId)) {
            comment.repliesExpanded = true;
            return;
          }
          tryNext(index + 1);
        },
        error: () => tryNext(index + 1)
      });
    };
    tryNext(0);
  }
}
