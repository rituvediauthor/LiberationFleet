export type LibraryLotScope = 'crew' | 'fleet';
export type LibraryLotTab = 'requests' | 'library' | 'quests' | 'garage';

export function libraryLotHomePath(scope: LibraryLotScope, tab: LibraryLotTab = 'library'): string {
  if (scope === 'fleet') {
    return `/app/fleet/library/home/${tab}`;
  }
  return `/app/crew/library-of-things/home/${tab}`;
}

export function libraryLotParentHome(scope: LibraryLotScope): string[] {
  return scope === 'fleet' ? ['/app/fleet'] : ['/app/crew'];
}

export function libraryLotBrowsePath(
  scope: LibraryLotScope,
  section: 'durable' | 'consumable' | 'services' | 'digital' | 'favorites'
): string {
  if (section === 'digital') {
    return '/app/crew/library-of-things/digital';
  }
  if (scope === 'fleet') {
    return `/app/fleet/library/${section}`;
  }
  return `/app/crew/library-of-things/${section}`;
}

export function resolveLibraryLotScope(value: unknown): LibraryLotScope {
  return value === 'fleet' ? 'fleet' : 'crew';
}
