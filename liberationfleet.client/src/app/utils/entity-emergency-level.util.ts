/** Collective emergency tier from sum of crewmate emergency levels (SEL) and count (NC). */
export function formatEntityEmergencyLevel(
  emergencyLevelSum: number | null | undefined,
  memberCount: number | null | undefined
): string {
  const sel = Math.max(0, Number(emergencyLevelSum) || 0);
  const nc = Math.max(0, Number(memberCount) || 0);

  if (sel === 0) {
    return 'Stable';
  }
  if (nc <= 0) {
    return '—';
  }
  if (sel < nc) {
    return 'Low';
  }
  if (sel < nc * 2) {
    return 'Medium';
  }
  if (sel < nc * 3) {
    return 'High';
  }
  return 'Critical';
}

export function formatMoneyStat(value: number | null | undefined): string {
  if (value == null || !Number.isFinite(Number(value))) {
    return '$0';
  }
  return `$${Number(value).toLocaleString(undefined, {
    minimumFractionDigits: 0,
    maximumFractionDigits: 2
  })}`;
}
