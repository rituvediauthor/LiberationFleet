/** Sea monsters are financial hurdles; treasure maps are assets to acquire or maintain. Same mechanics. */
export type SeaMonsterKind = 'SeaMonster' | 'TreasureMap';

/** Opaque E2EE `{ name, description }`; crewId is null for the owner's personal-key copy. */
export interface SeaMonsterEncryptedContent {
  crewId: number | null;
  keyVersion: number;
  nonce: string;
  ciphertext: string;
}

export interface SeaMonsterEncryptedContentRequest {
  crewCopy?: SeaMonsterEncryptedContent | null;
  ownerCopy: SeaMonsterEncryptedContent;
}

export interface SeaMonsterSecret {
  name: string;
  description?: string | null;
}

export interface SeaMonster {
  id: number;
  userId: number;
  kind?: SeaMonsterKind;
  /** Decrypted client-side (see SeaMonsterCryptoService); legacy rows arrive as plaintext. */
  name: string;
  description?: string | null;
  hasEncryptedContent?: boolean;
  encryptedContent?: SeaMonsterEncryptedContent | null;
  ownerEncryptedContent?: SeaMonsterEncryptedContent | null;
  crewCopyCrewId?: number | null;
  /** Set client-side when the name could not be decrypted (locked or wrong key). */
  nameUnavailable?: boolean;
  amountNeeded: number;
  amountRemaining: number;
  minimumMonthlyPayment: number | null;
  monthlyLootAmount?: number | null;
  isEmergency?: boolean;
  priority: number;
  isVanquished: boolean;
  createdAt: string;
  vanquishedAt: string | null;
  combatantDisplayName?: string | null;
}

export interface SeaMonsterAttack {
  monsterId: number;
  kind?: SeaMonsterKind;
  name: string;
  encryptedContent?: SeaMonsterEncryptedContent | null;
  amount: number;
}

export interface SeaMonsterResponse {
  success: boolean;
  message: string;
  monster: SeaMonster | null;
}

export interface SeaMonsterListResponse {
  success: boolean;
  message: string;
  items: SeaMonster[];
  /** Viewer's current crew; new crew copies must be encrypted with this crew's key. */
  crewId?: number | null;
}

export interface SeaMonsterAttackResponse {
  success: boolean;
  message: string;
  monster: SeaMonster | null;
  attack: SeaMonsterAttack | null;
  giftId?: number | null;
}

/** Target list a user left for combat, restored when a partial attack or voyage sends them back. */
export interface SeaMonsterResultsSession {
  route: string;
  amount: string;
  results: SeaMonster[];
  scrollTop: number;
}

/** Router state flag asking a results page to restore its saved session. */
export interface SeaMonsterResultsReturnState {
  restoreResults: true;
}

export function formatMonsterMoney(value: number | null | undefined): string {
  return `$${Number(value ?? 0).toFixed(2)}`;
}

export function hasAtMostTwoDecimals(value: number): boolean {
  return Math.round(value * 100) === value * 100;
}

export function monsterHealthPercent(needed: number, remaining: number): number {
  if (needed <= 0) {
    return 0;
  }
  const safeRemaining = Math.min(Math.max(remaining, 0), needed);
  return (safeRemaining / needed) * 100;
}

export function monsterHealthLabel(needed: number, remaining: number): string {
  const safeRemaining = Math.min(Math.max(remaining, 0), needed);
  return `${safeRemaining.toFixed(2)}/${Number(needed).toFixed(2)}`;
}

export function treasureProgressPercent(needed: number, remaining: number): number {
  return needed <= 0 ? 0 : 100 - monsterHealthPercent(needed, remaining);
}

export function treasureProgressLabel(needed: number, remaining: number): string {
  const safeRemaining = Math.min(Math.max(remaining, 0), needed);
  return `${(needed - safeRemaining).toFixed(2)}/${Number(needed).toFixed(2)}`;
}

export function isTreasureMap(item: { kind?: SeaMonsterKind | null } | null | undefined): boolean {
  return item?.kind === 'TreasureMap';
}

export const SEA_MONSTER_MANAGE_BASE = '/app/crew/battle-quarters/sea-monsters/manage';
export const TREASURE_MAP_MANAGE_BASE = '/app/crew/battle-quarters/sea-monsters/treasure-maps';

export function manageBaseFor(kind: SeaMonsterKind): string {
  return kind === 'TreasureMap' ? TREASURE_MAP_MANAGE_BASE : SEA_MONSTER_MANAGE_BASE;
}

/** Route data `kind` selects which flavor a shared manage/form page shows. */
export function routeKind(data: Record<string, unknown> | null | undefined): SeaMonsterKind {
  return data?.['kind'] === 'TreasureMap' ? 'TreasureMap' : 'SeaMonster';
}