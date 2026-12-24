import { Component, ElementRef, OnDestroy, OnInit, ViewChild, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { GiftService } from '../../../services/gift.service';
import { GiftLogCryptoService } from '../../../services/crypto/gift-log-crypto.service';
import { ProposalCryptoService } from '../../../services/crypto/proposal-crypto.service';
import { CrewService } from '../../../services/crew.service';
import { ProfileService } from '../../../services/profile.service';
import { ToastService } from '../../../components/toast/toast.component';
import { GiftComment, GiftDetail, GiftLogEntry, GiftVerificationAction, ContentLiker } from '../../../models/gift.model';
import { SeaMonsterAttack } from '../../../models/sea-monster.model';
import { SeaMonsterCryptoService } from '../../../services/crypto/sea-monster-crypto.service';
import { ProposalComment } from '../../../models/proposal.model';
import { EncryptionContentService, EncryptionReloadHandle } from '../../../services/encryption-content.service';
import { AuthService } from '../../../services/auth.service';
import { getUserIdFromToken } from '../../../utils/jwt.util';
import { TextFieldLimits } from '../../../utils/text-field-limits';
import { NavigationService } from '../../../services/navigation.service';
import { NotificationContentService } from '../../../services/notification-content.service';
import { MentionAutocompleteDirective } from '../../../directives/mention-autocomplete.directive';
import { isMentionSelectionPending } from '../../../utils/mention-focus.util';
import { NotificationTargetDirective } from '../../../directives/notification-target.directive';
import { MentionTextComponent } from '../../../components/mention-text/mention-text.component';
import { AuthorIdentityComponent } from '../../../components/author-identity/author-identity.component';
import { ForumEngagementBarComponent } from '../../../components/forum-engagement-bar/forum-engagement-bar.component';
import { ForumCommentLikeComponent } from '../../../components/forum-comment-like/forum-comment-like.component';
import { ContentLikersDialogComponent } from '../../../components/content-likers-dialog/content-likers-dialog.component';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { ProposalAttachmentDisplayComponent } from '../../../components/proposal-attachment-display/proposal-attachment-display.component';
import { ProposalAttachmentPickerComponent } from '../../../components/proposal-attachment-picker/proposal-attachment-picker.component';
import { AttachPermissionNoteComponent } from '../../../components/attach-permission-note/attach-permission-note.component';
import { truncateNotificationPreview } from '../../../utils/notification-preview.util';
import { mergeGiftLogEntryPreserveEngagement } from '../../../utils/gift-log-engagement.util';
import {
  clearNotificationHighlightParams,
  readNotificationHighlightId
} from '../../../utils/notification-deep-link.util';
import { ComposerFooterPadDirective } from '../../../directives/composer-footer-pad.directive';
import { LocationHeaderComponent } from '../../../components/location-header/location-header.component';
import { injectLocationHeaderInfo } from '../../../utils/inject-location-header';
import { PendingAttachment, ProposalAttachment } from '../../../models/proposal.model';
import { pendingAttachmentsAllowSubmit } from '../../../utils/pending-attachment.util';
import {
  commentRepliesNeedLoad,
  mergeCommentRepliesById
} from '../../../utils/comment-replies.util';
import { OutsideMenuCloseDirective } from '../../../directives/outside-menu-close.directive';
import { ReportContentDialogComponent } from '../../../components/report-content-dialog/report-content-dialog.component';

@Component({
    selector: 'app-gift-log-detail',
    imports: [
        CommonModule,
        FormsModule,
        MentionAutocompleteDirective,
        MentionTextComponent,
        AuthorIdentityComponent,
        ForumEngagementBarComponent,
        ForumCommentLikeComponent,
        ContentLikersDialogComponent,
        CharCounterComponent,
        ProposalAttachmentDisplayComponent,
        ProposalAttachmentPickerComponent,
        AttachPermissionNoteComponent,
        LocationHeaderComponent,
        NotificationTargetDirective,
        ComposerFooterPadDirective,
        OutsideMenuCloseDirective,
        ReportContentDialogComponent
    ],
    templateUrl: './gift-log-detail.component.html',
    styleUrl: './gift-log-detail.component.css'
})
export class GiftLogDetailComponent implements OnInit, OnDestroy {
  @ViewChild('detailScroll') detailScroll?: ElementRef<HTMLElement>;

  locationHeaderInfo = injectLocationHeaderInfo();
  gift: GiftDetail | null = null;
  loading = true;
  loadError = '';
  crewId = 0;
  canAttachFiles = false;
  authorDisplayName = '';
  commentText = '';
  readonly commentMaxLength = TextFieldLimits.message;
  mentionedUserIds: number[] = [];
  commentFocused = false;
  commentUiMinimized = false;
  pickingFile = false;
  replyParentId: number | null = null;
  commentAttachments: PendingAttachment[] = [];
  keptCommentEditAttachments: ProposalAttachment[] = [];
  posting = false;
  likingGift = false;
  likingCommentId: number | null = null;
  verifyingGiftId: number | null = null;
  completionPlatformSelection: number | '' = '';
  currentUserId: number | null = null;
  editingCommentId: number | null = null;
  editingCommentParentId: number | null = null;
  openCommentMenuId: number | null = null;
  showReportDialog = false;
  reportMode: 'report' | 'block' = 'report';
  reportTarget: GiftComment | null = null;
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
  private giftService = inject(GiftService);
  private giftLogCrypto = inject(GiftLogCryptoService);
  private monsterCrypto = inject(SeaMonsterCryptoService);
  private discussionCrypto = inject(ProposalCryptoService);
  private crewService = inject(CrewService);
  private profileService = inject(ProfileService);
  private toastService = inject(ToastService);
  private encryptionContent = inject(EncryptionContentService);
  private authService = inject(AuthService);
  private encryptionReload?: EncryptionReloadHandle;

  ngOnInit() {
    const giftId = this.giftId;
    this.highlightId = readNotificationHighlightId(this.route);
    clearNotificationHighlightParams(this.router, this.route);
    if (this.highlightId == null && giftId && this.navigation.cameFromNotifications()) {
      this.highlightId = giftId;
    }
    this.notifyPrefix = `/app/crew/gift-log/${giftId}`;
    if (giftId) {
      this.notificationContent.markVisited(this.notifyPrefix, giftId);
    }

    const token = this.authService.getToken();
    this.currentUserId = token ? getUserIdFromToken(token) : null;

    this.encryptionReload = this.encryptionContent.watchForUnlockAfterInitialLoad(() => this.loadGift());

    this.crewService.getMembership().subscribe({
      next: async membership => {
        this.crewId = membership.crewId ?? 0;
        this.canAttachFiles = membership.canAttachFilesToCrewContent ?? false;
        await this.encryptionContent.whenReady();
        this.loadGift();
        this.encryptionReload?.markInitialLoadDone();
      },
      error: () => {
        this.loading = false;
        this.toastService.error('Failed to load crew membership');
      }
    });

    this.profileService.getProfile().subscribe({
      next: profile => {
        this.authorDisplayName = profile.username;
      }
    });
  }

  ngOnDestroy() {
    this.encryptionReload?.subscription.unsubscribe();
  }

  get giftId(): number {
    return Number(this.route.snapshot.paramMap.get('id'));
  }

  get isFleetScope(): boolean {
    return this.route.snapshot.data['giftLogScope'] === 'fleet';
  }

  attackPill(attack: SeaMonsterAttack): string {
    const treasure = attack.kind === 'TreasureMap';
    const name = attack.name || (treasure ? 'Encrypted treasure map' : 'Encrypted sea monster');
    return `${treasure ? 'Voyage: ' : ''}${name} $${Number(attack.amount).toFixed(2)}`;
  }

  closeMenus() {
    this.openCommentMenuId = null;
  }

  goBack() {
    const scope = this.route.snapshot.data['giftLogScope'] === 'fleet' ? 'fleet' : 'crew';
    this.navigation.back([scope === 'fleet' ? '/app/fleet/gift-log' : '/app/crew/gift-log']);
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
      if (this.commentText.trim()
        || this.commentAttachments.length > 0
        || this.keptCommentEditAttachments.length > 0
        || this.editingCommentId != null
        || this.replyParentId != null) {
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
      if (this.commentAttachments.length > 0
        || this.keptCommentEditAttachments.length > 0
        || this.commentText.trim()
        || this.editingCommentId != null
        || this.replyParentId != null) {
        this.commentUiMinimized = false;
        this.commentFocused = true;
        return;
      }
      this.commentFocused = false;
      this.replyParentId = null;
    }, 150);
  }

  onAttachmentsChange() {
    // Triggers change detection so post button gating updates during compress.
  }

  get commentExpanded(): boolean {
    if (this.commentUiMinimized && !this.attachReasonOpen) {
      return false;
    }
    return (
      this.commentFocused ||
      !!this.replyParentId ||
      this.pickingFile ||
      this.attachReasonOpen ||
      this.commentAttachments.length > 0 ||
      this.keptCommentEditAttachments.length > 0 ||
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

  isOwnComment(comment: GiftComment): boolean {
    return this.currentUserId != null && comment.authorUserId === this.currentUserId;
  }

  toggleCommentMenu(commentId: number, event: Event) {
    event.stopPropagation();
    this.openCommentMenuId = this.openCommentMenuId === commentId ? null : commentId;
  }

  openReportComment(comment: GiftComment, event?: Event, mode: 'report' | 'block' = 'report') {
    event?.stopPropagation();
    this.openCommentMenuId = null;
    this.reportMode = mode;
    this.reportTarget = comment;
    this.showReportDialog = true;
  }

  get reportMediaIds(): string[] {
    return (this.reportTarget?.resolvedAttachments ?? []).map(a => a.resourceId);
  }

  onReportDismissed() {
    this.showReportDialog = false;
    this.reportTarget = null;
  }

  onReportSubmitted(result: { blocked: boolean }) {
    this.showReportDialog = false;
    this.reportTarget = null;
    if (result.blocked) {
      this.loadGift({ silent: true });
    }
  }

  startEditComment(comment: GiftComment, parentCommentId: number | null = null, event?: Event) {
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

  formatCommentAuthor(comment: GiftComment, siblingReplies?: GiftComment[]): string {
    if (!comment.replyToCommentId) {
      return comment.authorUsername;
    }

    const targetName = comment.replyToUsername
      ?? siblingReplies?.find(reply => reply.id === comment.replyToCommentId)?.authorUsername
      ?? 'User';
    return `${comment.authorUsername} > ${targetName}`;
  }

  startReply(comment: GiftComment) {
    this.replyParentId = comment.id;
    this.commentUiMinimized = false;
    this.commentFocused = true;
  }

  formatTimestamp(date: Date): string {
    return new Date(date).toLocaleString(undefined, {
      month: 'short',
      day: 'numeric',
      hour: 'numeric',
      minute: '2-digit'
    });
  }

  categoryLabel(entry: GiftLogEntry): string {
    switch (entry.customGiftCategory) {
      case 'cycle':
        return 'Cycle';
      case 'survivalThreshold':
        return 'Survival threshold';
      case 'emergency':
        return 'Emergency';
      case 'payback':
        return 'Pay-back';
      case 'representative':
        return 'Representative';
      case 'other':
        return 'Other';
      default:
        return '';
    }
  }

  hasAction(action: GiftVerificationAction): boolean {
    return this.gift?.availableActions?.includes(action) ?? false;
  }

  canCompleteTransfer(): boolean {
    return !!this.completionPlatformSelection;
  }

  verifyGift(action: GiftVerificationAction) {
    if (!this.gift || this.verifyingGiftId) {
      return;
    }

    let paymentPlatformId: number | undefined;
    if (action === 'completeTransfer') {
      paymentPlatformId = Number(this.completionPlatformSelection);
      if (!paymentPlatformId) {
        this.toastService.error('Select a payment platform before completing this gift.');
        return;
      }
    }

    this.verifyingGiftId = this.gift.id;
    this.giftService.verifyGift(this.gift.id, action, paymentPlatformId).subscribe({
      next: async result => {
        this.verifyingGiftId = null;
        if (!result.success) {
          this.toastService.error(result.message || 'Failed to update gift');
          return;
        }

        this.toastService.success(result.message || 'Gift updated');
        this.completionPlatformSelection = '';
        if (result.entry) {
          await this.applyUpdatedEntry(result.entry);
        }
        this.loadGift({ silent: true });
      },
      error: () => {
        this.verifyingGiftId = null;
        this.toastService.error('Failed to update gift');
        // Verification may have committed server-side before a post-save failure.
        this.loadGift({ silent: true });
      }
    });
  }

  toggleGiftLike() {
    if (!this.gift || this.likingGift) {
      return;
    }
    this.likingGift = true;
    const notificationPreview = truncateNotificationPreview(this.gift.message);
    this.giftService.toggleGiftLike(this.gift.id, notificationPreview).subscribe({
      next: response => {
        this.likingGift = false;
        if (!response.success || !this.gift) {
          this.toastService.error(response.message || 'Failed to update like');
          return;
        }
        this.gift = {
          ...this.gift,
          likedByCurrentUser: response.liked,
          likeCount: response.likeCount
        };
      },
      error: () => {
        this.likingGift = false;
        this.toastService.error('Failed to update like');
      }
    });
  }

  toggleCommentLike(comment: GiftComment) {
    if (!this.gift || this.likingCommentId === comment.id) {
      return;
    }
    this.likingCommentId = comment.id;
    const notificationPreview = truncateNotificationPreview(comment.body);
    this.giftService.toggleGiftCommentLike(this.gift.id, comment.id, notificationPreview).subscribe({
      next: response => {
        this.likingCommentId = null;
        if (!response.success) {
          this.toastService.error(response.message || 'Failed to update like');
          return;
        }
        this.patchComment(comment.id, {
          likedByCurrentUser: response.liked,
          likeCount: response.likeCount
        });
      },
      error: () => {
        this.likingCommentId = null;
        this.toastService.error('Failed to update like');
      }
    });
  }

  openGiftLikers() {
    if (!this.gift) {
      return;
    }
    this.likersDialogTitle = 'Liked by';
    this.likersDialogOpen = true;
    this.likersDialogLoading = true;
    this.likersDialogItems = [];
    this.giftService.getGiftLikers(this.gift.id).subscribe({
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

  openCommentLikers(comment: GiftComment) {
    if (!this.gift) {
      return;
    }
    this.likersDialogTitle = 'Liked by';
    this.likersDialogOpen = true;
    this.likersDialogLoading = true;
    this.likersDialogItems = [];
    this.giftService.getGiftCommentLikers(this.gift.id, comment.id).subscribe({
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

  toggleReplies(comment: GiftComment) {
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

  deleteComment(comment: GiftComment, event?: Event) {
    event?.stopPropagation();
    if (!this.gift) {
      return;
    }

    this.openCommentMenuId = null;
    this.giftService.deleteGiftComment(this.gift.id, comment.id).subscribe({
      next: result => {
        if (!result.success) {
          this.toastService.error(result.message || 'Failed to delete comment');
          return;
        }

        if (this.editingCommentId === comment.id || this.editingCommentParentId === comment.id) {
          this.cancelEditComment();
        }

        this.toastService.success(result.message || 'Comment deleted');
        this.refreshGiftPreservingScroll();
      },
      error: () => this.toastService.error('Failed to delete comment')
    });
  }

  canPostComment(): boolean {
    return Boolean(
      (this.commentText.trim() || this.commentAttachments.length > 0 || this.keptCommentEditAttachments.length > 0)
      && this.commentText.length <= this.commentMaxLength
      && pendingAttachmentsAllowSubmit(this.commentAttachments)
    );
  }

  async postComment() {
    const hasContent = this.commentText.trim() || this.commentAttachments.length > 0 || this.keptCommentEditAttachments.length > 0;
    if (!this.gift || !hasContent || this.posting || this.crewId <= 0) {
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
      const encrypted = await this.discussionCrypto.encryptCommentPayload(
        this.crewId,
        {
          body,
          authorDisplayName: this.authorDisplayName
        },
        pendingAttachments,
        this.keptCommentEditAttachments
      );

      const request$ = editingCommentId
        ? this.giftService.updateGiftComment(this.gift.id, editingCommentId, {
          ...encrypted,
          mentionedUserIds: this.mentionedUserIds
        })
        : this.giftService.createGiftComment(this.gift.id, {
          parentCommentId,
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
              this.refreshGiftPreservingScroll();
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
          this.toastService.error(result.message || (editingCommentId ? 'Failed to update comment' : 'Failed to post comment'));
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

  retryLoad() {
    this.loadGift();
  }

  private insertPostedComment(
    commentId: number,
    body: string,
    pendingAttachments: PendingAttachment[],
    parentCommentId: number | null
  ) {
    if (!this.gift) {
      return;
    }

    const authorUserId = this.currentUserId ?? 0;
    const { threadRootId, replyToCommentId, replyToUsername } = parentCommentId
      ? this.resolveReplyTargets(parentCommentId)
      : { threadRootId: null as number | null, replyToCommentId: null as number | null, replyToUsername: null as string | null };
    const newComment: GiftComment = {
      id: commentId,
      authorUserId,
      authorUsername: this.authorDisplayName,
      parentCommentId: threadRootId,
      replyToCommentId,
      replyToUsername,
      createdAt: new Date(),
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
      this.gift = {
        ...this.gift,
        commentCount: (this.gift.commentCount ?? 0) + 1,
        comments: [newComment, ...this.gift.comments]
      };
      return;
    }

    const root = this.gift.comments.find(comment => comment.id === threadRootId);
    const needsLoad = !!root && commentRepliesNeedLoad(root.replyCount, root.replies);

    this.gift = {
      ...this.gift,
      commentCount: (this.gift.commentCount ?? 0) + 1,
      comments: this.gift.comments.map(comment => {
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

  private loadCommentReplies(commentOrId: GiftComment | number, ensureReply?: GiftComment) {
    const commentId = typeof commentOrId === 'number' ? commentOrId : commentOrId.id;
    this.giftService.getGiftCommentReplies(this.giftId, commentId).subscribe({
      next: async replies => {
        if (!this.gift) {
          return;
        }
        const current = this.gift.comments.find(comment => comment.id === commentId);
        const decrypted = this.crewId > 0
          ? await this.discussionCrypto.decryptComments(
            replies as ProposalComment[],
            this.crewId
          ) as GiftComment[]
          : replies;
        const merged = mergeCommentRepliesById(
          current?.replies,
          decrypted,
          ensureReply ? [ensureReply] : undefined
        );
        this.gift = {
          ...this.gift,
          comments: this.gift.comments.map(comment => {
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
    const topLevel = this.gift!.comments.find(comment => comment.id === parentCommentId);
    if (topLevel) {
      return { threadRootId: parentCommentId, replyToCommentId: null, replyToUsername: null };
    }

    for (const comment of this.gift!.comments) {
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

  private refreshGiftPreservingScroll() {
    const scrollEl = this.detailScroll?.nativeElement;
    const scrollTop = scrollEl?.scrollTop ?? 0;
    const expandedCommentIds = new Set(
      this.gift?.comments
        .filter(comment => comment.repliesExpanded)
        .map(comment => comment.id) ?? []
    );

    this.loadGift({
      silent: true,
      preserveReplies: false,
      onLoaded: () => {
        if (!this.gift) {
          return;
        }

        for (const commentId of expandedCommentIds) {
          const comment = this.gift.comments.find(item => item.id === commentId);
          if (!comment || comment.replyCount <= 0) {
            continue;
          }
          this.loadCommentReplies(commentId);
        }

        requestAnimationFrame(() => {
          if (scrollEl) {
            scrollEl.scrollTop = scrollTop;
          }
        });
      }
    });
  }

  private patchComment(commentId: number, patch: Partial<GiftComment>) {
    if (!this.gift) {
      return;
    }

    this.gift = {
      ...this.gift,
      comments: this.gift.comments.map(comment => {
        if (comment.id === commentId) {
          return { ...comment, ...patch };
        }

        if (!comment.replies?.some(reply => reply.id === commentId)) {
          return comment;
        }

        return {
          ...comment,
          replies: comment.replies.map(reply =>
            reply.id === commentId ? { ...reply, ...patch } : reply)
        };
      })
    };
  }

  private async applyUpdatedEntry(updated: GiftLogEntry) {
    if (!this.gift) {
      return;
    }

    let entry = updated;
    if (this.crewId > 0) {
      try {
        const decrypted = await this.giftLogCrypto.decryptEntries([updated], this.crewId);
        entry = decrypted[0] ?? updated;
      } catch {
        // Keep server-provided fields if decrypt fails.
      }
    }

    this.gift = {
      ...mergeGiftLogEntryPreserveEngagement(this.gift, entry),
      comments: this.gift.comments
    };

    if (
      entry.availableActions?.includes('completeTransfer')
      && (entry.completionPlatformOptions?.length ?? 0) > 0
      && this.completionPlatformSelection == null
    ) {
      this.completionPlatformSelection = entry.completionPlatformOptions![0].id;
    }
  }

  private expandHighlightedReply() {
    if (!this.gift || !this.highlightId || this.highlightId === this.gift.id) {
      return;
    }

    if (this.gift.comments.some(comment => comment.id === this.highlightId)) {
      return;
    }

    for (const comment of this.gift.comments) {
      if (comment.replies?.some(reply => reply.id === this.highlightId)) {
        comment.repliesExpanded = true;
        return;
      }
    }

    const candidates = this.gift.comments.filter(comment => comment.replyCount > 0);
    const tryNext = (index: number) => {
      if (index >= candidates.length || !this.gift) {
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
      this.giftService.getGiftCommentReplies(this.giftId, comment.id).subscribe({
        next: async replies => {
          comment.replies = this.crewId > 0
            ? await this.discussionCrypto.decryptComments(
              replies as ProposalComment[],
              this.crewId
            ) as GiftComment[]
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

  private loadGift(options?: { silent?: boolean; onLoaded?: () => void; preserveReplies?: boolean }) {
    if (!options?.silent) {
      this.loading = true;
      this.loadError = '';
    }

    const preservedReplies = options?.silent && options.preserveReplies !== false
      ? new Map(
        (this.gift?.comments ?? [])
          .filter(comment => comment.replies?.length)
          .map(comment => [comment.id, {
            replies: comment.replies!,
            repliesExpanded: !!comment.repliesExpanded
          }] as const)
      )
      : null;

    this.giftService.getGiftDetail(this.giftId).subscribe({
      next: async detail => {
        try {
          let entry: GiftDetail = detail;
          if (this.crewId > 0) {
            const decryptedEntries = await this.giftLogCrypto.decryptEntries([detail], this.crewId);
            const decrypted = decryptedEntries[0] ?? detail;
            entry = {
              ...decrypted,
              likeCount: detail.likeCount ?? decrypted.likeCount ?? 0,
              likedByCurrentUser: detail.likedByCurrentUser ?? decrypted.likedByCurrentUser ?? false,
              commentCount: detail.commentCount ?? decrypted.commentCount ?? 0,
              comments: detail.comments,
              attacks: await this.monsterCrypto.revealAttacks(detail.attacks ?? decrypted.attacks ?? [])
            };
            entry.comments = await this.discussionCrypto.decryptComments(
              detail.comments as ProposalComment[],
              this.crewId
            ) as GiftComment[];
          }
          if (preservedReplies?.size) {
            entry.comments = entry.comments.map(comment => {
              const preserved = preservedReplies.get(comment.id);
              if (!preserved) {
                return comment;
              }
              return {
                ...comment,
                replies: preserved.replies,
                repliesExpanded: preserved.repliesExpanded
              };
            });
          }
          this.gift = entry;
          if (
            entry.availableActions?.includes('completeTransfer')
            && (entry.completionPlatformOptions?.length ?? 0) > 0
            && this.completionPlatformSelection == null
          ) {
            this.completionPlatformSelection = entry.completionPlatformOptions![0].id;
          }
          this.expandHighlightedReply();
          options?.onLoaded?.();
        } catch (error: unknown) {
          if (!options?.silent) {
            this.gift = null;
          }
          this.loadError = error instanceof Error ? error.message : 'Failed to decrypt gift';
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
        this.loadError = err?.message ?? 'Failed to load gift';
        this.toastService.error(this.loadError);
      }
    });
  }
}
