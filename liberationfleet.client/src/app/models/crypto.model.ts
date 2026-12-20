export type EncryptedContentType =
  | 'GiftLogEntry'
  | 'DirectMessage'
  | 'ChatRoomMessage'
  | 'ForumPost'
  | 'Proposal'
  | 'RulesDocument'
  | 'LibraryItem'
  | 'LibraryRequest'
  | 'LibraryRequestMessage'
  | 'LibraryMaintenanceRecord'
  | 'LibraryBrokenReport'
  | 'LibraryTask'
  | 'ImageAsset'
  | 'AudioAsset'
  | 'VideoAsset'
  | 'ProposalComment'
  | 'ForumComment'
  | 'ChatRoomName'
  | 'ProfileAvatar'
  | 'GiftComment'
  | 'SeaMonster'
  | 'SeaMonsterOwnerCopy';

export interface UserKeyBundle {
  userId: number;
  identityPublicKey: string;
  keyVersion: number;
  updatedAt: string;
}

export interface UserPrivateKeyBackup {
  salt: string;
  iv: string;
  ciphertext: string;
  keyVersion: number;
}

export interface CrewKeyDistribution {
  crewId: number;
  userId: number;
  keyVersion: number;
  wrappedCrewKey: string;
  wrapNonce: string;
  wrappedByUserId: number;
}

export interface CrewKeyState {
  latestKeyVersion?: number | null;
  myDistribution?: CrewKeyDistribution | null;
  /** All wraps for the current user across key versions (includes superseded versions). */
  myHistoricalDistributions?: CrewKeyDistribution[];
  distributions: CrewKeyDistribution[];
}

export interface FleetKeyDistribution {
  fleetId: number;
  userId: number;
  keyVersion: number;
  wrappedFleetKey: string;
  wrapNonce: string;
  wrappedByUserId: number;
}

export interface FleetKeyState {
  latestKeyVersion?: number | null;
  myDistribution?: FleetKeyDistribution | null;
  /** All wraps for the current user across key versions (includes superseded versions). */
  myHistoricalDistributions?: FleetKeyDistribution[];
  distributions: FleetKeyDistribution[];
}

export interface EncryptedPayload {
  keyVersion: number;
  nonce: string;
  ciphertext: string;
  /** Legacy friend-DM envelopes stamped with a crew content key. */
  crewId?: number | null;
}

export interface EncryptedContentEnvelope {
  contentType: EncryptedContentType;
  resourceId: string;
  crewId?: number | null;
  fleetId?: number | null;
  authorUserId: number;
  keyVersion: number;
  nonce: string;
  ciphertext: string;
  updatedAt: string;
}

export interface CryptoOperationResponse {
  success: boolean;
  message: string;
}

export interface GiftLogEncryptedPayload {
  message: string;
  giverName: string;
  recipientName: string;
  middlemanName?: string | null;
  platform: string;
}
