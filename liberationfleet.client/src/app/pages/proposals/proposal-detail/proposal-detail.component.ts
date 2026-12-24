import { Component, OnInit, OnDestroy, inject, ViewChild, ElementRef } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ProposalService } from '../../../services/proposal.service';
import { ProposalCryptoService } from '../../../services/crypto/proposal-crypto.service';
import { CrewService } from '../../../services/crew.service';
import { FleetService } from '../../../services/fleet.service';
import { ProfileService } from '../../../services/profile.service';
import { ToastService } from '../../../components/toast/toast.component';
import { ProposalAttachmentDisplayComponent } from '../../../components/proposal-attachment-display/proposal-attachment-display.component';
import { ProposalAttachmentPickerComponent } from '../../../components/proposal-attachment-picker/proposal-attachment-picker.component';
import { AttachPermissionNoteComponent } from '../../../components/attach-permission-note/attach-permission-note.component';
import { CharCounterComponent } from '../../../components/char-counter/char-counter.component';
import { LibraryImageCarouselComponent } from '../../../components/library-image-carousel/library-image-carousel.component';
import { KickReasonDialogComponent } from '../../../components/kick-reason-dialog/kick-reason-dialog.component';
import {
  PendingAttachment,
  ProposalAttachment,
  ProposalComment,
  ProposalDetail,
  ProposalVoteChoice,
  ResolvedAttachment
} from '../../../models/proposal.model';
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
import { ReportContentDialogComponent } from '../../../components/report-content-dialog/report-content-dialog.component';
import { ContentReportTargetType } from '../../../models/content-report.model';
import { AccessibleDialogDirective } from '../../../directives/accessible-dialog.directive';
import { UserAvatarComponent } from '../../../components/user-avatar/user-avatar.component';
import { EncryptedImageCacheService } from '../../../services/encrypted-image-cache.service';
import { truncateNotificationPreview } from '../../../utils/notification-preview.util';
import { pendingAttachmentsAllowSubmit } from '../../../utils/pending-attachment.util';
import {
  commentRepliesNeedLoad,
  mergeCommentRepliesById
} from '../../../utils/comment-replies.util';
import {
  clearNotificationHighlightParams,
  readNotificationHighlightId
} from '../../../utils/notification-deep-link.util';
import { ComposerFooterPadDirective } from '../../../directives/composer-footer-pad.directive';
import { LocationHeaderComponent } from '../../../components/location-header/location-header.component';
import { injectLocationHeaderInfo } from '../../../utils/inject-location-header';
import { LocationHeaderInfo } from '../../../utils/location-header.util';
import { OutsideMenuCloseDirective } from '../../../directives/outside-menu-close.directive';

@Component({
    selector: 'app-proposal-detail',
    imports: [
        CommonModule,
        FormsModule,
        ProposalAttachmentDisplayComponent,
        ProposalAttachmentPickerComponent,
        AttachPermissionNoteComponent,
        CharCounterComponent,
        LibraryImageCarouselComponent,
        KickReasonDialogComponent,
        MentionAutocompleteDirective,
        MentionTextComponent,
        ReportContentDialogComponent,
        AccessibleDialogDirective,
        UserAvatarComponent,
        LocationHeaderComponent,
        NotificationTargetDirective,
        ComposerFooterPadDirective,
        OutsideMenuCloseDirective
    ],
    templateUrl: './proposal-detail.component.html',
    styleUrls: ['../../../styles/content-thread.css', './proposal-detail.component.css']
})
export class ProposalDetailComponent implements OnInit, OnDestroy {
  @ViewChild('detailScroll') detailScroll?: ElementRef<HTMLElement>;

  private readonly baseLocationHeader = injectLocationHeaderInfo();

  get locationHeaderView(): LocationHeaderInfo | null {
    if (!this.baseLocationHeader) {
      return null;
    }
    const pageLabel = this.proposal?.title?.trim() || this.baseLocationHeader.pageLabel;
    return { ...this.baseLocationHeader, pageLabel };
  }

  proposal: ProposalDetail | null = null;
  loading = true;
  crewId = 0;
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
  showVoteDialog = false;
  showKickReasonDialog = false;
  pendingKickCommentId: number | null = null;
  selectedVote: ProposalVoteChoice | '' = '';
  attachmentsExpanded = true;
  posting = false;
  rerollingAlias = false;
  savingEdit = false;
  editing = false;
  editTitle = '';
  editDescription = '';
  editMentionedUserIds: number[] = [];
  keptEditAttachments: ProposalAttachment[] = [];
  newEditAttachments: PendingAttachment[] = [];
  commentAttachments: PendingAttachment[] = [];
  keptCommentEditAttachments: ProposalAttachment[] = [];
  editingCommentId: number | null = null;
  editingCommentParentId: number | null = null;
  openCommentMenuId: number | null = null;
  openProposalAuthorMenu = false;
  countdownTick = 0;
  showReportDialog = false;
  reportMode: 'report' | 'block' = 'report';
  reportTargetType: ContentReportTargetType = 'Proposal';
  reportTargetResourceId: number | null = null;
  reportTargetParentId: number | null = null;
  reportEvidenceTitle = '';
  reportEvidenceText = '';
  reportEvidenceAuthorUsername = '';
  reportMediaIds: string[] = [];
  currentUserId: number | null = null;
  proposedImageSrc: string | null = null;
  highlightId: number | null = null;
  notifyPrefix = '';

  private route = inject(ActivatedRoute);
  private router = inject(Router);
  private navigation = inject(NavigationService);
  private notificationContent = inject(NotificationContentService);
  private proposalService = inject(ProposalService);
  private proposalCrypto = inject(ProposalCryptoService);
  private crewService = inject(CrewService);
  private fleetService = inject(FleetService);
  private profileService = inject(ProfileService);
  private toastService = inject(ToastService);
  private encryptionContent = inject(EncryptionContentService);
  private authService = inject(AuthService);
  private images = inject(EncryptedImageCacheService);
  private countdownIntervalId?: ReturnType<typeof setInterval>;
  private encryptionReload?: EncryptionReloadHandle;
  isFleetScope = false;

  ngOnInit() {
    this.isFleetScope = this.route.snapshot.data['scope'] === 'fleet'
      || this.router.url.startsWith('/app/fleet/proposals');
    this.highlightId = readNotificationHighlightId(this.route);
    clearNotificationHighlightParams(this.router, this.route);
    const token = this.authService.getToken();
    this.currentUserId = token ? getUserIdFromToken(token) : null;
    const proposalId = this.proposalId;
    if (proposalId) {
      const prefix = this.isFleetScope ? '/app/fleet/proposals' : '/app/crew/proposals';
      this.notifyPrefix = `${prefix}/${proposalId}`;
      this.notificationContent.markVisited(this.notifyPrefix, proposalId);
    }
    this.encryptionReload = this.encryptionContent.watchForUnlockAfterInitialLoad(() => this.loadProposal());

    this.countdownIntervalId = setInterval(() => {
      this.countdownTick++;
    }, 1000);

    this.crewService.getMembership().subscribe({
      next: async membership => {
        this.crewId = membership.crewId ?? 0;
        this.canAttachFiles = this.isFleetScope
          ? (membership.canAttachFilesToFleetContent ?? false)
          : (membership.canAttachFilesToCrewContent ?? false);
        if (this.isFleetScope) {
          this.fleetService.getStatus().subscribe({
            next: async status => {
              this.fleetId = status.fleetId ?? 0;
              await this.encryptionContent.whenReady();
              this.loadProposal();
              this.encryptionReload?.markInitialLoadDone();
            },
            error: () => {
              this.loading = false;
              this.toastService.error('Failed to load fleet status');
            }
          });
          return;
        }

        await this.encryptionContent.whenReady();
        this.loadProposal();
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
    if (this.countdownIntervalId) {
      clearInterval(this.countdownIntervalId);
    }
    this.encryptionReload?.subscription.unsubscribe();
  }

  closeMenus() {
    this.openCommentMenuId = null;
    this.openProposalAuthorMenu = false;
  }

  toggleCommentMenu(commentId: number, event: Event) {
    event.stopPropagation();
    this.openProposalAuthorMenu = false;
    this.openCommentMenuId = this.openCommentMenuId === commentId ? null : commentId;
  }

  toggleProposalAuthorMenu(event: Event) {
    event.stopPropagation();
    this.openCommentMenuId = null;
    this.openProposalAuthorMenu = !this.openProposalAuthorMenu;
  }

  get isOwnProposal(): boolean {
    return this.proposal != null
      && this.currentUserId != null
      && this.proposal.authorUserId === this.currentUserId;
  }

  openReportProposal(mode: 'report' | 'block' = 'report') {
    if (!this.proposal) {
      return;
    }
    this.openProposalAuthorMenu = false;
    this.reportMode = mode;
    this.reportTargetType = 'Proposal';
    this.reportTargetResourceId = this.proposal.id;
    this.reportTargetParentId = null;
    this.reportEvidenceTitle = this.proposal.title ?? '';
    this.reportEvidenceText = this.proposal.description ?? '';
    this.reportEvidenceAuthorUsername = this.proposal.authorUsername ?? '';
    this.reportMediaIds = (this.proposal.resolvedAttachments ?? []).map(a => a.resourceId);
    this.showReportDialog = true;
  }

  openReportComment(comment: ProposalComment, event?: Event, mode: 'report' | 'block' = 'report') {
    event?.stopPropagation();
    this.openCommentMenuId = null;
    this.reportMode = mode;
    this.reportTargetType = 'ProposalComment';
    this.reportTargetResourceId = comment.id;
    this.reportTargetParentId = this.proposal?.id ?? null;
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
    // Custom proposals from blocked users are hidden; system proposals (settings, membership) stay votable.
    if (this.reportTargetType === 'Proposal' && this.proposal?.kind === 'General') {
      this.goBack();
    } else {
      this.loadProposal();
    }
  }

  rerollNickname(event: Event) {
    event.stopPropagation();
    this.openCommentMenuId = null;
    if (!this.proposal || this.rerollingAlias || (this.proposal.aliasRerollsRemaining ?? 0) <= 0) {
      return;
    }

    this.rerollingAlias = true;
    this.proposalService.rerollAlias(this.proposal.id).subscribe({
      next: result => {
        this.rerollingAlias = false;
        if (!result.success) {
          this.toastService.error(result.message || 'Failed to regenerate alias');
          if (typeof result.aliasRerollsRemaining === 'number' && this.proposal) {
            this.proposal = { ...this.proposal, aliasRerollsRemaining: result.aliasRerollsRemaining };
          }
          return;
        }
        this.toastService.success(`Your alias is now ${result.alias ?? 'updated'}`);
        if (this.proposal && result.alias) {
          this.proposal = {
            ...this.proposal,
            viewerAlias: result.alias,
            aliasRerollsRemaining: result.aliasRerollsRemaining ?? Math.max(0, (this.proposal.aliasRerollsRemaining ?? 1) - 1),
            comments: this.proposal.comments.map(comment => this.applyAliasToOwnComment(comment, result.alias!))
          };
        }
      },
      error: () => {
        this.rerollingAlias = false;
        this.toastService.error('Failed to regenerate alias');
      }
    });
  }

  kickFromComment(comment: ProposalComment, event: Event) {
    event.stopPropagation();
    this.openCommentMenuId = null;
    if (!this.proposal) {
      return;
    }

    this.pendingKickCommentId = comment.id;
    this.showKickReasonDialog = true;
  }

  kickFromProposalAuthor(event: Event) {
    event.stopPropagation();
    this.openProposalAuthorMenu = false;
    if (!this.proposal) {
      return;
    }

    this.pendingKickCommentId = null;
    this.showKickReasonDialog = true;
  }

  onConfirmKickProposal(reason: string) {
    this.showKickReasonDialog = false;
    if (!this.proposal) {
      return;
    }

    const request = this.pendingKickCommentId != null
      ? this.proposalService.kickFromComment(this.proposal.id, this.pendingKickCommentId, reason)
      : this.proposalService.kickFromProposalAuthor(this.proposal.id, reason);

    this.pendingKickCommentId = null;

    request.subscribe({
      next: result => {
        const proposalBase = this.isFleetScope ? '/app/fleet/proposals' : '/app/crew/proposals';
        if (!result.success) {
          this.toastService.error(result.message || 'Failed to submit kick proposal');
          if (result.proposalId) {
            this.router.navigate([proposalBase, result.proposalId]);
          }
          return;
        }
        this.toastService.success(result.message || 'Kick proposal submitted');
        if (result.proposalId) {
          this.router.navigate([proposalBase, result.proposalId]);
        }
      },
      error: () => this.toastService.error('Failed to submit kick proposal')
    });
  }

  onCancelKickProposal() {
    this.showKickReasonDialog = false;
    this.pendingKickCommentId = null;
  }

  get proposalId(): number {
    return Number(this.route.snapshot.paramMap.get('id'));
  }

  goBack() {
    const fallback = this.proposal
      ? [this.isFleetScope ? '/app/fleet/proposals/list' : '/app/crew/proposals/list', this.proposal.status.toLowerCase()]
      : [this.isFleetScope ? '/app/fleet/proposals' : '/app/crew/proposals'];
    this.navigation.back(fallback);
  }

  toggleAttachments() {
    this.attachmentsExpanded = !this.attachmentsExpanded;
  }

  showKickVoteRestriction(): boolean {
    return this.proposal?.status === 'Pending' && !!this.proposal?.isKickVoteTarget;
  }

  openVoteDialog() {
    if (!this.proposal?.canVote) {
      return;
    }
    this.showVoteDialog = true;
    this.selectedVote = this.proposal.currentUserVote ?? '';
  }

  closeVoteDialog = () => {
    this.showVoteDialog = false;
    this.selectedVote = '';
  };

  submitVote() {
    if (!this.proposal || !this.selectedVote) {
      return;
    }

    this.proposalService.vote(this.proposal.id, this.selectedVote as ProposalVoteChoice).subscribe({
      next: result => {
        this.closeVoteDialog();
        if (result.success) {
          this.toastService.success(result.message || 'Vote recorded');
          this.loadProposal();
          return;
        }
        this.toastService.error(result.message || 'Failed to vote');
      },
      error: () => this.toastService.error('Failed to vote')
    });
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

  startEditComment(comment: ProposalComment, parentCommentId: number | null = null, event?: Event) {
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

  formatCommentAuthor(comment: ProposalComment, siblingReplies?: ProposalComment[]): string {
    if (!comment.replyToCommentId) {
      return comment.authorUsername;
    }

    const targetName = comment.replyToUsername
      ?? siblingReplies?.find(reply => reply.id === comment.replyToCommentId)?.authorUsername
      ?? 'User';
    return `${comment.authorUsername} > ${targetName}`;
  }

  startReply(comment: ProposalComment) {
    this.replyParentId = comment.id;
    this.commentUiMinimized = false;
    this.commentFocused = true;
  }

  startEdit() {
    if (!this.proposal?.canEdit) {
      return;
    }

    this.editing = true;
    this.editTitle = this.proposal.title ?? '';
    this.editDescription = this.proposal.description ?? '';
    this.editMentionedUserIds = [];
    this.keptEditAttachments = [...(this.proposal.attachments ?? [])];
    this.newEditAttachments = [];
  }

  cancelEdit() {
    this.editing = false;
    this.editTitle = '';
    this.editDescription = '';
    this.editMentionedUserIds = [];
    this.keptEditAttachments = [];
    this.newEditAttachments = [];
  }

  removeKeptAttachment(index: number) {
    this.keptEditAttachments.splice(index, 1);
  }

  async saveEdit() {
    const cryptoScope = this.cryptoScope;
    if (!this.proposal?.canEdit || this.savingEdit || !cryptoScope) {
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

    this.savingEdit = true;
    try {
      const encrypted = await this.proposalCrypto.encryptProposalPayload(
        cryptoScope,
        {
          title,
          description,
          authorDisplayName: this.authorDisplayName
        },
        this.newEditAttachments,
        this.keptEditAttachments
      );

      this.proposalService.updateProposal(this.proposal.id, {
        ...encrypted,
        mentionedUserIds: this.editMentionedUserIds
      }).subscribe({
        next: result => {
          this.savingEdit = false;
          if (result.success) {
            this.toastService.success('Proposal updated');
            this.cancelEdit();
            this.loadProposal();
            return;
          }
          this.toastService.error(result.message || 'Failed to update proposal');
        },
        error: () => {
          this.savingEdit = false;
          this.toastService.error('Failed to update proposal');
        }
      });
    } catch {
      this.savingEdit = false;
      this.toastService.error('Failed to encrypt proposal content');
    }
  }

  async postComment() {
    const hasContent = this.commentText.trim() || this.commentAttachments.length > 0 || this.keptCommentEditAttachments.length > 0;
    const cryptoScope = this.cryptoScope;
    if (!this.proposal || !hasContent || this.posting || !cryptoScope) {
      return;
    }
    if (!pendingAttachmentsAllowSubmit(this.commentAttachments)) {
      this.toastService.error('Wait for attachments to finish processing, or cancel them.');
      return;
    }

    this.posting = true;
    const body = this.commentText.trim();
    const pendingAttachments = [...this.commentAttachments];
    const parentCommentId = this.replyParentId;
    const editingCommentId = this.editingCommentId;

    try {
      const encrypted = await this.proposalCrypto.encryptCommentPayload(
        cryptoScope,
        {
          body,
          authorDisplayName: this.proposal.viewerAlias ?? 'Anonymous'
        },
        pendingAttachments,
        this.keptCommentEditAttachments
      );

      const request$ = editingCommentId
        ? this.proposalService.updateComment(this.proposal.id, editingCommentId, {
          ...encrypted,
          mentionedUserIds: this.mentionedUserIds
        })
        : this.proposalService.postComment(this.proposal.id, {
          parentCommentId,
          ...encrypted,
          body: truncateNotificationPreview(body),
          mentionedUserIds: this.mentionedUserIds
        });

      request$.subscribe({
        next: result => {
          this.posting = false;
          if (result.success) {
            if (result.alias && this.proposal) {
              this.proposal = { ...this.proposal, viewerAlias: result.alias };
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
            if (!editingCommentId && result.commentId) {
              this.insertPostedComment(result.commentId, body, pendingAttachments, parentCommentId);
            } else {
              this.loadProposal();
            }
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

  toggleReplies(comment: ProposalComment) {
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

  deleteProposalFromMenu(event: Event) {
    event.stopPropagation();
    this.closeMenus();
    this.deleteProposal();
  }

  deleteProposal() {
    if (!this.proposal?.canDelete) {
      return;
    }

    this.proposalService.deleteProposal(this.proposal.id).subscribe({
      next: result => {
        if (result.success) {
          this.toastService.success('Proposal deleted');
          this.goBack();
          return;
        }
        this.toastService.error(result.message || 'Failed to delete proposal');
      },
      error: () => this.toastService.error('Failed to delete proposal')
    });
  }

  countdownText(): string | null {
    void this.countdownTick;
    if (!this.proposal || this.proposal.status !== 'Pending') {
      return null;
    }
    return this.proposalService.formatCountdown(this.proposal.approvalTimerEndsAt ?? null);
  }

  get carouselImages(): string[] {
    return (this.proposal?.resolvedAttachments ?? [])
      .filter(attachment => attachment.type === 'image' && attachment.dataUrl)
      .map(attachment => attachment.dataUrl!);
  }

  get nonImageAttachments(): ResolvedAttachment[] {
    return (this.proposal?.resolvedAttachments ?? []).filter(attachment => attachment.type !== 'image');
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

  private insertPostedComment(
    commentId: number,
    body: string,
    pendingAttachments: PendingAttachment[],
    parentCommentId: number | null
  ) {
    if (!this.proposal) {
      return;
    }

    const token = this.authService.getToken();
    const authorUserId = token ? getUserIdFromToken(token) ?? 0 : 0;
    const displayName = this.proposal.viewerAlias ?? 'Anonymous';
    const { threadRootId, replyToCommentId, replyToUsername } = parentCommentId
      ? this.resolveReplyTargets(parentCommentId)
      : { threadRootId: null as number | null, replyToCommentId: null as number | null, replyToUsername: null as string | null };
    const newComment: ProposalComment = {
      id: commentId,
      authorUserId,
      authorUsername: displayName,
      parentCommentId: threadRootId,
      replyToCommentId,
      replyToUsername,
      createdAt: new Date(),
      replyCount: 0,
      hasEncryptedContent: true,
      isOwnComment: true,
      canKick: false,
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
      this.proposal = {
        ...this.proposal,
        comments: [newComment, ...this.proposal.comments]
      };
      return;
    }

    const root = this.proposal.comments.find(comment => comment.id === threadRootId);
    const needsLoad = !!root && commentRepliesNeedLoad(root.replyCount, root.replies);

    this.proposal = {
      ...this.proposal,
      comments: this.proposal.comments.map(comment => {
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

  private loadCommentReplies(commentOrId: ProposalComment | number, ensureReply?: ProposalComment) {
    const commentId = typeof commentOrId === 'number' ? commentOrId : commentOrId.id;
    this.proposalService.getCommentReplies(this.proposalId, commentId).subscribe({
      next: async replies => {
        if (!this.proposal) {
          return;
        }
        const current = this.proposal.comments.find(comment => comment.id === commentId);
        const scope = this.cryptoScope;
        const decrypted = scope
          ? await this.proposalCrypto.decryptComments(replies, scope, this.proposal?.usesAnonymousComments ?? true)
          : replies;
        const merged = mergeCommentRepliesById(
          current?.replies,
          decrypted,
          ensureReply ? [ensureReply] : undefined
        );
        this.proposal = {
          ...this.proposal,
          comments: this.proposal.comments.map(comment => {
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
    const topLevel = this.proposal!.comments.find(comment => comment.id === parentCommentId);
    if (topLevel) {
      return { threadRootId: parentCommentId, replyToCommentId: null, replyToUsername: null };
    }

    for (const comment of this.proposal!.comments) {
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

  private applyAliasToOwnComment(comment: ProposalComment, alias: string): ProposalComment {
    const updated: ProposalComment = {
      ...comment,
      authorUsername: comment.isOwnComment ? alias : comment.authorUsername,
      replies: comment.replies?.map(reply => this.applyAliasToOwnComment(reply, alias))
    };
    return updated;
  }

  get cryptoScope(): { crewId: number } | { fleetId: number } | null {
    if (this.isFleetScope) {
      return this.fleetId > 0 ? { fleetId: this.fleetId } : null;
    }

    return this.crewId > 0 ? { crewId: this.crewId } : null;
  }

  private loadProposal() {
    this.loading = true;
    this.proposalService.getProposal(this.proposalId).subscribe({
      next: async proposal => {
        const scope = this.cryptoScope;
        if (scope) {
          this.proposal = await this.proposalCrypto.decryptDetail(proposal, scope);
        } else {
          this.proposal = proposal;
        }
        await this.refreshProposedImage();
        this.expandHighlightedReply();
        this.loading = false;
      },
      error: err => {
        this.loading = false;
        this.toastService.error(err?.message ?? 'Failed to load proposal');
      }
    });
  }

  private expandHighlightedReply() {
    if (!this.proposal || !this.highlightId) {
      return;
    }

    if (this.proposal.comments.some(comment => comment.id === this.highlightId)) {
      return;
    }

    for (const comment of this.proposal.comments) {
      if (comment.replies?.some(reply => reply.id === this.highlightId)) {
        comment.repliesExpanded = true;
        return;
      }
    }

    const candidates = this.proposal.comments.filter(comment => comment.replyCount > 0);
    const tryNext = (index: number) => {
      if (index >= candidates.length || !this.proposal) {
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
      this.proposalService.getCommentReplies(this.proposalId, comment.id).subscribe({
        next: async replies => {
          const scope = this.cryptoScope;
          comment.replies = scope
            ? await this.proposalCrypto.decryptComments(replies, scope, this.proposal?.usesAnonymousComments ?? true)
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

  isAnonymousAuthor(userId: number | null | undefined): boolean {
    return !userId || userId === 0;
  }

  private async refreshProposedImage(): Promise<void> {
    this.proposedImageSrc = null;
    const proposal = this.proposal;
    if (!proposal || proposal.settingField !== 'ImageResourceId' || !proposal.settingNewValue?.trim()) {
      return;
    }

    const scope = this.cryptoScope;
    if (!scope) {
      return;
    }

    this.proposedImageSrc = await this.images.getDataUrl(
      scope,
      proposal.settingNewValue.trim(),
      'ImageAsset'
    );
  }
}

