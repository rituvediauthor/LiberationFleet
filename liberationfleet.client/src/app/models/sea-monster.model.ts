export interface SeaMonster {
  id: number;
  userId: number;
  name: string;
  description?: string | null;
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
  name: string;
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
}

export interface SeaMonsterAttackResponse {
  success: boolean;
  message: string;
  monster: SeaMonster | null;
  attack: SeaMonsterAttack | null;
  giftId?: number | null;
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

export const SEA_MONSTER_MANAGE_BASE = '/app/crew/battle-quarters/sea-monsters/manage';