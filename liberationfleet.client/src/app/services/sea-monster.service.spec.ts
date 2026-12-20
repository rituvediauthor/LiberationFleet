import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { SeaMonsterService } from './sea-monster.service';
import { SeaMonster } from '../models/sea-monster.model';
import { SeaMonsterCryptoService } from './crypto/sea-monster-crypto.service';

describe('SeaMonsterService results session', () => {
  let service: SeaMonsterService;

  const monster = (id: number, remaining: number): SeaMonster => ({
    id,
    amountNeeded: 100,
    amountRemaining: remaining,
    isVanquished: false
  } as SeaMonster);

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: SeaMonsterCryptoService, useValue: {} }
      ]
    });
    service = TestBed.inject(SeaMonsterService);
  });

  it('applies partial progress to the saved target and hands the session back once', () => {
    service.saveResultsSession({
      route: '/search',
      amount: '25',
      results: [monster(1, 100), monster(2, 80)],
      scrollTop: 340
    });

    service.applyProgress(monster(2, 55));

    const session = service.takeResultsSession('/search');
    expect(session?.scrollTop).toBe(340);
    expect(session?.amount).toBe('25');
    expect(session?.results.map(m => m.amountRemaining)).toEqual([100, 55]);
    expect(service.takeResultsSession('/search')).toBeNull();
  });

  it('does not restore a session saved by a different results page', () => {
    service.saveResultsSession({ route: '/all', amount: '', results: [monster(1, 10)], scrollTop: 0 });

    expect(service.takeResultsSession('/search')).toBeNull();
    expect(service.takeResultsSession('/all')).toBeNull();
  });
});
