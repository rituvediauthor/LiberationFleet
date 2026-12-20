import { Injectable, inject } from '@angular/core';
import { CryptoSessionService } from './crypto-session.service';
import { CryptoService } from './crypto.service';
import {
  SeaMonster,
  SeaMonsterAttack,
  SeaMonsterEncryptedContent,
  SeaMonsterEncryptedContentRequest,
  SeaMonsterSecret,
  isTreasureMap
} from '../../models/sea-monster.model';

/**
 * Sea monster / treasure map names + descriptions are E2EE. Each is stored twice: under the owner's
 * current crew key (crewmates read it) and under the owner's personal content key (the owner can
 * always read it and re-key it for a new crew). The server never sees plaintext.
 */
@Injectable({ providedIn: 'root' })
export class SeaMonsterCryptoService {
  private readonly cryptoSession = inject(CryptoSessionService);
  private readonly cryptoService = inject(CryptoService);

  isUnlocked(): boolean {
    return this.cryptoSession.isUnlocked();
  }

  async encrypt(crewId: number | null | undefined, secret: SeaMonsterSecret): Promise<SeaMonsterEncryptedContentRequest> {
    const payload: SeaMonsterSecret = {
      name: secret.name.trim(),
      description: secret.description?.trim() || null
    };
    const ownerKey = await this.cryptoSession.ensureUserContentKeyReady();
    const owner = await this.cryptoService.encryptJson(ownerKey, payload);
    const request: SeaMonsterEncryptedContentRequest = {
      ownerCopy: { crewId: null, keyVersion: 1, ...owner }
    };
    if (crewId) {
      const crewKey = await this.cryptoSession.ensureCrewKeyReady(crewId);
      const crew = await this.cryptoService.encryptJson(crewKey, payload);
      request.crewCopy = {
        crewId,
        keyVersion: this.cryptoSession.getCrewKeyVersion(crewId) ?? 1,
        ...crew
      };
    }
    return request;
  }

  /** Fill in name/description from whichever ciphertext the viewer received. */
  async reveal<T extends SeaMonster>(items: T[]): Promise<T[]> {
    return Promise.all(items.map(async item => {
      if (!item.hasEncryptedContent) {
        return item;
      }
      const secret = await this.decryptMonster(item);
      if (!secret) {
        return { ...item, name: encryptedLabel(item), description: null, nameUnavailable: true };
      }
      return { ...item, name: secret.name, description: secret.description ?? null, nameUnavailable: false };
    }));
  }

  async revealAttacks(attacks: SeaMonsterAttack[]): Promise<SeaMonsterAttack[]> {
    return Promise.all(attacks.map(async attack => {
      if (!attack.encryptedContent) {
        return attack.name ? attack : { ...attack, name: encryptedLabel(attack) };
      }
      const secret = await this.decryptCrewCopy(attack.encryptedContent);
      return { ...attack, name: secret?.name || encryptedLabel(attack) };
    }));
  }

  /**
   * Owner-side maintenance: returns re-encrypted payloads for monsters that are still plaintext
   * (created before E2EE) or whose crew copy targets a crew the owner has left.
   */
  async pendingRekeys(
    mine: SeaMonster[],
    crewId: number | null | undefined
  ): Promise<{ id: number; encrypted: SeaMonsterEncryptedContentRequest }[]> {
    if (!this.isUnlocked()) {
      return [];
    }
    const results: { id: number; encrypted: SeaMonsterEncryptedContentRequest }[] = [];
    for (const monster of mine) {
      let secret: SeaMonsterSecret | null = null;
      if (!monster.hasEncryptedContent) {
        secret = monster.name?.trim() ? { name: monster.name, description: monster.description } : null;
      } else if ((crewId ?? null) !== (monster.crewCopyCrewId ?? null) && monster.ownerEncryptedContent) {
        secret = await this.decryptOwnerCopy(monster.ownerEncryptedContent);
      }
      if (!secret) {
        continue;
      }
      try {
        results.push({ id: monster.id, encrypted: await this.encrypt(crewId, secret) });
      } catch {
        // Crew key not yet distributed; retry on a later visit.
      }
    }
    return results;
  }

  private async decryptMonster(monster: SeaMonster): Promise<SeaMonsterSecret | null> {
    if (!this.isUnlocked()) {
      return null;
    }
    if (monster.ownerEncryptedContent) {
      const owned = await this.decryptOwnerCopy(monster.ownerEncryptedContent);
      if (owned) {
        return owned;
      }
    }
    return monster.encryptedContent ? this.decryptCrewCopy(monster.encryptedContent) : null;
  }

  private async decryptOwnerCopy(content: SeaMonsterEncryptedContent): Promise<SeaMonsterSecret | null> {
    try {
      const key = await this.cryptoSession.ensureUserContentKeyReady();
      return await this.cryptoService.decryptJson<SeaMonsterSecret>(key, content.nonce, content.ciphertext);
    } catch {
      return null;
    }
  }

  private async decryptCrewCopy(content: SeaMonsterEncryptedContent): Promise<SeaMonsterSecret | null> {
    if (!this.isUnlocked() || !content.crewId) {
      return null;
    }
    try {
      return await this.cryptoSession.decryptWithCrewKeyFallback(
        content.crewId,
        content.keyVersion,
        key => this.cryptoService.decryptJson<SeaMonsterSecret>(key, content.nonce, content.ciphertext)
      );
    } catch {
      return null;
    }
  }
}

function encryptedLabel(item: { kind?: SeaMonster['kind'] }): string {
  return isTreasureMap(item) ? 'Encrypted treasure map' : 'Encrypted sea monster';
}
