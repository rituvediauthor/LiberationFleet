import { LibraryRequestListItem, LibraryTaskListItem, LibraryUnitListItem } from './library.model';
import { SeaMonsterKind } from './sea-monster.model';

export type CrewDashboardPreviewKind = 'forum' | 'chat' | 'gift' | 'library';

export interface ForumDashboardPreviewItem {
  id: number;
  authorUserId: number;
  authorUsername: string;
  authorAvatarResourceId?: string | null;
  lastActivityAt: Date | string;
  title: string;
  body: string;
  thumbnailUrl?: string | null;
}

export interface ForumDashboardPreview {
  kind: 'forum';
  items: ForumDashboardPreviewItem[];
  hasMore: boolean;
}

export interface ChatDashboardPreviewItem {
  roomId: number;
  messageId: number;
  authorUserId: number;
  authorUsername: string;
  authorAvatarResourceId?: string | null;
  createdAt: string;
  body: string;
  hasAttachments: boolean;
  isAnonymous?: boolean;
}

export interface ChatDashboardPreview {
  kind: 'chat';
  items: ChatDashboardPreviewItem[];
  hasMore: boolean;
}

export interface GiftDashboardPreviewItem {
  id: number;
  message: string;
  categoryLabel: string;
  timestamp: Date | string;
  unverified: boolean;
}

export interface GiftDashboardPreview {
  kind: 'gift';
  items: GiftDashboardPreviewItem[];
  hasMore: boolean;
}

export interface LibraryUnitDashboardPreview {
  libraryKind: 'unit';
  unit: LibraryUnitListItem;
}

export interface LibraryQuestDashboardPreview {
  libraryKind: 'quest';
  task: LibraryTaskListItem;
  dueLabel: string;
}

export interface LibraryRequestDashboardPreview {
  libraryKind: 'request';
  request: LibraryRequestListItem;
  startLabel: string;
}

export type LibraryDashboardPreviewItem =
  | LibraryUnitDashboardPreview
  | LibraryQuestDashboardPreview
  | LibraryRequestDashboardPreview;

export interface LibraryDashboardPreview {
  kind: 'library';
  items: LibraryDashboardPreviewItem[];
  hasMore: boolean;
}

export interface AidDashboardPreviewItem {
  userId: number;
  username: string;
  headline: string;
  typeLabel: string;
}

export interface AidDashboardPreview {
  kind: 'aid';
  items: AidDashboardPreviewItem[];
  hasMore: boolean;
}

export interface MonsterDashboardPreviewItem {
  id: number;
  monsterKind?: SeaMonsterKind;
  name: string;
  combatantDisplayName?: string | null;
  amountNeeded: number;
  amountRemaining: number;
  monthlyLootAmount?: number | null;
}

export interface MonsterDashboardPreview {
  kind: 'monster';
  items: MonsterDashboardPreviewItem[];
  hasMore: boolean;
}

export type CrewDashboardPreview =
  | ForumDashboardPreview
  | ChatDashboardPreview
  | GiftDashboardPreview
  | LibraryDashboardPreview
  | AidDashboardPreview
  | MonsterDashboardPreview;

export type CrewDashboardPreviewOpenTarget =
  | ForumDashboardPreviewItem
  | ChatDashboardPreviewItem
  | GiftDashboardPreviewItem
  | LibraryDashboardPreviewItem
  | AidDashboardPreviewItem
  | MonsterDashboardPreviewItem;

export interface CrewDashboardPreviews {
  forum: ForumDashboardPreview | null;
  chat: ChatDashboardPreview | null;
  gift: GiftDashboardPreview | null;
  library: LibraryDashboardPreview | null;
}
