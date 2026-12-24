import { TestBed, fakeAsync, tick } from '@angular/core/testing';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { HttpErrorResponse, provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';
import { AuthService } from './auth.service';
import { CryptoSessionService } from './crypto/crypto-session.service';
import { CrewDashboardPreviewService } from './crew-dashboard-preview.service';
import { FleetDashboardPreviewService } from './fleet-dashboard-preview.service';
import { ForumListPrefetchService } from './forum-list-prefetch.service';
import { NotificationHubService } from './notification-hub.service';
import { PushNotificationRegistrationService } from './push-notification-registration.service';
import { APP_ENVIRONMENT } from '../config/app-environment';
import { clearAuthStorage } from '../testing/test-helpers';
import {
  AUTH_TOKEN_STORAGE_KEY,
  PERSISTENT_RECOVERY_PHRASES_STORAGE_KEY,
  REMEMBER_LOGIN_STORAGE_KEY,
  SAVE_DECRYPTION_KEY_STORAGE_KEY
} from './storage/storage-keys';
import { SavedRecoveryPhraseService } from './saved-recovery-phrase.service';

/** Minimal unexpired JWT so isAuthenticated() does not wipe the test token. */
function testJwt(userId = 1, expiresInSeconds = 3600): string {
  const header = btoa(JSON.stringify({ alg: 'none', typ: 'JWT' }));
  const payload = btoa(JSON.stringify({
    sub: String(userId),
    exp: Math.floor(Date.now() / 1000) + expiresInSeconds
  }));
  return `${header}.${payload}.sig`;
}

describe('AuthService', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  let forumPrefetch: jasmine.SpyObj<ForumListPrefetchService>;
  let crewDashboardPreview: jasmine.SpyObj<CrewDashboardPreviewService>;
  let fleetDashboardPreview: jasmine.SpyObj<FleetDashboardPreviewService>;

  beforeEach(() => {
    clearAuthStorage();
    localStorage.setItem(REMEMBER_LOGIN_STORAGE_KEY, 'true');
    forumPrefetch = jasmine.createSpyObj<ForumListPrefetchService>('ForumListPrefetchService', [
      'clearSessionCache',
      'invalidate'
    ]);
    crewDashboardPreview = jasmine.createSpyObj<CrewDashboardPreviewService>('CrewDashboardPreviewService', [
      'clearSessionCache'
    ]);
    fleetDashboardPreview = jasmine.createSpyObj<FleetDashboardPreviewService>('FleetDashboardPreviewService', [
      'clearSessionCache'
    ]);

    TestBed.configureTestingModule({
    imports: [],
    providers: [
        AuthService,
        { provide: APP_ENVIRONMENT, useValue: { production: false, apiBaseUrl: '' } },
        // Break AuthService ↔ NotificationHubService construction cycle in unit tests.
        {
            provide: NotificationHubService,
            useValue: jasmine.createSpyObj<NotificationHubService>('NotificationHubService', [
                'connect',
                'disconnect'
            ])
        },
        {
            provide: PushNotificationRegistrationService,
            useValue: jasmine.createSpyObj<PushNotificationRegistrationService>('PushNotificationRegistrationService', ['start', 'stopAndUnregister'])
        },
        { provide: ForumListPrefetchService, useValue: forumPrefetch },
        { provide: CrewDashboardPreviewService, useValue: crewDashboardPreview },
        { provide: FleetDashboardPreviewService, useValue: fleetDashboardPreview },
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting()
    ]
});

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    clearAuthStorage();
  });

  it('should be created', () => {
    expect(service).toBeTruthy();
  });

  it('login should post credentials and store token on success', () => {
    const token = testJwt(2);
    const response = {
      success: true,
      token,
      user: { id: 2, username: 'fleet', email: 'fleet@example.com' }
    };

    service.login({ usernameOrEmail: 'fleet@example.com', password: 'password123' }).subscribe();

    const req = httpMock.expectOne('/api/auth/login');
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ usernameOrEmail: 'fleet@example.com', password: 'password123' });
    req.flush(response);

    expect(service.getToken()).toBe(token);
  });

  it('login should not store token when MFA is required', () => {
    service.login({ usernameOrEmail: 'fleet@example.com', password: 'password123' }).subscribe(result => {
      expect(result.requiresMfa).toBeTrue();
      expect(result.mfaChallengeToken).toBe('challenge');
    });

    const req = httpMock.expectOne('/api/auth/login');
    req.flush({
      success: true,
      requiresMfa: true,
      mfaChallengeToken: 'challenge',
      message: 'Code sent'
    });

    expect(service.getToken()).toBeNull();
  });

  it('establishSession should store token and user', () => {
    let latestUser: unknown = 'unset';
    service.currentUser$.subscribe(user => latestUser = user);
    const token = testJwt(1);

    service.establishSession({
      success: true,
      token,
      user: { id: 1, username: 'user', email: 'user@example.com' }
    });

    expect(service.getToken()).toBe(token);
    expect(service.isAuthenticated()).toBeTrue();
    expect(latestUser).toEqual({ id: 1, username: 'user', email: 'user@example.com' });
  });

  it('establishSession should clear prior crypto keys before unlocking the new session', () => {
    const cryptoSession = TestBed.inject(CryptoSessionService);
    spyOn(cryptoSession, 'clearSession');

    service.establishSession({
      success: true,
      token: testJwt(1),
      user: { id: 1, username: 'user', email: 'user@example.com' }
    });

    expect(cryptoSession.clearSession).toHaveBeenCalled();
  });

  it('logout and establishSession should clear forum prefetch plaintext cache', () => {
    service.logout();
    expect(forumPrefetch.clearSessionCache).toHaveBeenCalled();
    expect(crewDashboardPreview.clearSessionCache).toHaveBeenCalled();
    expect(fleetDashboardPreview.clearSessionCache).toHaveBeenCalled();

    forumPrefetch.clearSessionCache.calls.reset();
    crewDashboardPreview.clearSessionCache.calls.reset();
    fleetDashboardPreview.clearSessionCache.calls.reset();
    service.establishSession({
      success: true,
      token: testJwt(1),
      user: { id: 1, username: 'user', email: 'user@example.com' }
    });
    expect(forumPrefetch.clearSessionCache).toHaveBeenCalled();
    expect(crewDashboardPreview.clearSessionCache).toHaveBeenCalled();
    expect(fleetDashboardPreview.clearSessionCache).toHaveBeenCalled();
  });


  it('establishSession should not store token when response has no token', () => {
    service.establishSession({ success: false, message: 'Failed' });
    expect(service.getToken()).toBeNull();
  });

  it('logout should clear token and current user', () => {
    service.setToken('token-to-clear');
    let latestUser: unknown = 'unset';

    service.currentUser$.subscribe(user => latestUser = user);
    service.logout();

    expect(service.getToken()).toBeNull();
    expect(service.isAuthenticated()).toBeFalse();
    expect(latestUser).toBeNull();
  });

  it('setToken and removeToken should manage persistent storage', () => {
    service.setToken('abc');
    expect(localStorage.getItem(AUTH_TOKEN_STORAGE_KEY)).toBe('abc');

    service.removeToken();
    expect(localStorage.getItem(AUTH_TOKEN_STORAGE_KEY)).toBeNull();
  });
});

describe('AuthService token loading', () => {
  let service: AuthService;
  let httpMock: HttpTestingController;
  const validToken = [
    btoa(JSON.stringify({ alg: 'none', typ: 'JWT' })),
    btoa(JSON.stringify({ exp: Math.floor(Date.now() / 1000) + 3600, sub: '1' })),
    'sig'
  ].join('.');

  beforeEach(() => {
    clearAuthStorage();
    localStorage.setItem(REMEMBER_LOGIN_STORAGE_KEY, 'true');
    localStorage.setItem(AUTH_TOKEN_STORAGE_KEY, validToken);

    TestBed.configureTestingModule({
    imports: [],
    providers: [
        AuthService,
        { provide: APP_ENVIRONMENT, useValue: { production: false, apiBaseUrl: '' } },
        {
            provide: NotificationHubService,
            useValue: jasmine.createSpyObj<NotificationHubService>('NotificationHubService', [
                'connect',
                'disconnect'
            ])
        },
        {
            provide: PushNotificationRegistrationService,
            useValue: jasmine.createSpyObj<PushNotificationRegistrationService>('PushNotificationRegistrationService', ['start', 'stopAndUnregister'])
        },
        {
            provide: ForumListPrefetchService,
            useValue: jasmine.createSpyObj<ForumListPrefetchService>('ForumListPrefetchService', [
                'clearSessionCache',
                'invalidate'
            ])
        },
        {
            provide: CrewDashboardPreviewService,
            useValue: jasmine.createSpyObj<CrewDashboardPreviewService>('CrewDashboardPreviewService', [
                'clearSessionCache'
            ])
        },
        {
            provide: FleetDashboardPreviewService,
            useValue: jasmine.createSpyObj<FleetDashboardPreviewService>('FleetDashboardPreviewService', [
                'clearSessionCache'
            ])
        },
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting()
    ]
});

    service = TestBed.inject(AuthService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    httpMock.verify();
    clearAuthStorage();
  });

  it('should recognize existing token from localStorage on init', () => {
    expect(service.getToken()).toBe(validToken);
    expect(service.isAuthenticated()).toBeTrue();
    expect(TestBed.inject(PushNotificationRegistrationService).start).toHaveBeenCalled();

    // loadToken() may kick off a remember-me refresh
    const refresh = httpMock.expectOne('/api/auth/refresh');
    refresh.flush({ success: true, token: validToken });
  });
});

describe('AuthService remembered recovery phrase auto-unlock', () => {
  const phrase = 'abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about';
  const token = testJwt(7);

  function setup(unlockImpl: jasmine.Spy): {
    service: AuthService;
    httpMock: HttpTestingController;
    savedPhrases: SavedRecoveryPhraseService;
  } {
    clearAuthStorage();
    localStorage.setItem(REMEMBER_LOGIN_STORAGE_KEY, 'true');
    localStorage.setItem(AUTH_TOKEN_STORAGE_KEY, token);
    localStorage.setItem(SAVE_DECRYPTION_KEY_STORAGE_KEY, 'true');
    localStorage.setItem(PERSISTENT_RECOVERY_PHRASES_STORAGE_KEY, JSON.stringify({ '7': phrase }));

    TestBed.configureTestingModule({
    imports: [],
    providers: [
        AuthService,
        { provide: APP_ENVIRONMENT, useValue: { production: false, apiBaseUrl: '' } },
        {
            provide: NotificationHubService,
            useValue: jasmine.createSpyObj<NotificationHubService>('NotificationHubService', [
                'connect',
                'disconnect'
            ])
        },
        {
            provide: PushNotificationRegistrationService,
            useValue: jasmine.createSpyObj<PushNotificationRegistrationService>('PushNotificationRegistrationService', ['start', 'stopAndUnregister'])
        },
        {
            provide: ForumListPrefetchService,
            useValue: jasmine.createSpyObj<ForumListPrefetchService>('ForumListPrefetchService', [
                'clearSessionCache',
                'invalidate'
            ])
        },
        {
            provide: CrewDashboardPreviewService,
            useValue: jasmine.createSpyObj<CrewDashboardPreviewService>('CrewDashboardPreviewService', [
                'clearSessionCache'
            ])
        },
        {
            provide: FleetDashboardPreviewService,
            useValue: jasmine.createSpyObj<FleetDashboardPreviewService>('FleetDashboardPreviewService', [
                'clearSessionCache'
            ])
        },
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting()
    ]
});

    const cryptoSession = TestBed.inject(CryptoSessionService);
    spyOn(cryptoSession, 'unlockFromRecoveryPhrase').and.callFake(unlockImpl);
    const savedPhrases = TestBed.inject(SavedRecoveryPhraseService);
    const service = TestBed.inject(AuthService);
    const httpMock = TestBed.inject(HttpTestingController);

    const refresh = httpMock.expectOne('/api/auth/refresh');
    refresh.flush({ success: true, token });
    return { service, httpMock, savedPhrases };
  }

  afterEach(() => {
    clearAuthStorage();
  });

  it('keeps the saved phrase when unlock fails from a transient API outage', fakeAsync(() => {
    const unlock = jasmine.createSpy('unlock').and.returnValue(
      Promise.reject(new HttpErrorResponse({ status: 0, statusText: 'Unknown Error' }))
    );
    const { service, httpMock, savedPhrases } = setup(unlock);

    tick();
    expect(unlock).toHaveBeenCalled();
    expect(savedPhrases.getPhrase(7)).toBe(phrase);

    tick(2_000);
    const health = httpMock.expectOne('/healthz');
    health.flush('unhealthy', { status: 503, statusText: 'Service Unavailable' });
    tick();
    expect(savedPhrases.getPhrase(7)).toBe(phrase);

    service.logout();
    httpMock.verify();
  }));

  it('clears the saved phrase only on definitive crypto failure', fakeAsync(() => {
    const unlock = jasmine.createSpy('unlock').and.returnValue(
      Promise.reject(new Error('Invalid recovery key. Check all 12 words and try again.'))
    );
    const { service, httpMock, savedPhrases } = setup(unlock);

    tick();
    expect(savedPhrases.getPhrase(7)).toBeNull();

    service.logout();
    httpMock.verify();
  }));

  it('retryAutoUnlockIfNeeded re-attempts unlock after the API recovers', fakeAsync(() => {
    let calls = 0;
    const unlock = jasmine.createSpy('unlock').and.callFake(async () => {
      calls += 1;
      if (calls === 1) {
        throw new HttpErrorResponse({ status: 503, statusText: 'Service Unavailable' });
      }
    });
    const { service, httpMock, savedPhrases } = setup(unlock);

    tick();
    expect(savedPhrases.getPhrase(7)).toBe(phrase);
    expect(unlock).toHaveBeenCalledTimes(1);

    service.retryAutoUnlockIfNeeded();
    tick();
    expect(unlock).toHaveBeenCalledTimes(2);
    expect(savedPhrases.getPhrase(7)).toBe(phrase);

    service.logout();
    httpMock.verify();
  }));
});
