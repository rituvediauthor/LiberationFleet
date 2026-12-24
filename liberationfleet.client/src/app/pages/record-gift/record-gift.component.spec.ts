import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { RecordGiftComponent } from './record-gift.component';
import { GiftService } from '../../services/gift.service';
import { CrewService } from '../../services/crew.service';
import { ProfileService } from '../../services/profile.service';
import { AuthService } from '../../services/auth.service';
import { NavigationService } from '../../services/navigation.service';
import { ToastService } from '../../components/toast/toast.component';
import {
  createAuthServiceMock,
  createCrewServiceMock,
  createGiftServiceMock,
  createProfileServiceMock,
  createToastServiceMock
} from '../../testing/test-helpers';
import { provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';

describe('RecordGiftComponent', () => {
  let fixture: ComponentFixture<RecordGiftComponent>;
  let component: RecordGiftComponent;
  let giftService: jasmine.SpyObj<GiftService>;
  let toastService: jasmine.SpyObj<ToastService>;
  let router: Router;

  beforeEach(async () => {
    giftService = createGiftServiceMock();
    toastService = createToastServiceMock();
    const crewService = createCrewServiceMock();
    const profileService = createProfileServiceMock();
    const navigation = jasmine.createSpyObj<NavigationService>('NavigationService', ['createBackButton', 'back']);
    navigation.createBackButton.and.returnValue({
      label: 'back',
      type: 'back',
      onClick: () => undefined
    });

    giftService.getReceptionOrder.and.returnValue(of([]));
    giftService.getCrewMembers.and.returnValue(of([
      { id: 2, username: 'Ritu', platformIds: [1] },
      { id: 3, username: 'Ruth', platformIds: [2] }
    ]));
    giftService.recordGifts.and.returnValue(of({ success: true, message: 'Gifts recorded.' }));

    crewService.getPaymentPlatforms.and.returnValue(of([
      { id: 1, name: 'PayPal' },
      { id: 2, name: 'Cash App' }
    ]));
    crewService.getMembership.and.returnValue(of({
      hasCrew: true,
      canImpersonateGiftGiver: false,
      canEditReceptionOrder: false
    }));

    profileService.getProfile.and.returnValue(of({
      id: 1,
      username: 'James',
      email: 'james@example.com',
      paymentPlatforms: [{ id: 1, platformId: 1, platform: 'PayPal', handle: 'james' }],
      roles: [],
      inNeedOfAid: false,
      emergencyLevel: 0,
      peopleRepresentedCount: 1,
      disabilityLevel: 0,
      identityGroups: [],
      needsSurvivalAid: false,
      isSurvivalThresholdRecipient: false,
      canToggleInNeedOff: true,
      inNeedToggleThreshold: 0,
      stats: {
        sacrificeCountLastSeason: 0,
        sacrificeCountThisSeason: 0,
        averageMonthlyContributions: 0,
        membershipStatus: true,
        lifetimeContributions: 0,
        receptionThisYear: 0,
        percentBoost: 0,
        priorityScore: 0
      }
    }));

    const authService = createAuthServiceMock();
    Object.defineProperty(authService, 'currentUser$', {
      value: of({ id: 1, username: 'James', email: 'james@example.com' })
    });

    await TestBed.configureTestingModule({
    imports: [RecordGiftComponent],
    providers: [
        provideRouter([]),
        { provide: GiftService, useValue: giftService },
        { provide: CrewService, useValue: crewService },
        { provide: ProfileService, useValue: profileService },
        { provide: AuthService, useValue: authService },
        { provide: NavigationService, useValue: navigation },
        { provide: ToastService, useValue: toastService },
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting()
    ]
}).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.returnValue(Promise.resolve(true));

    fixture = TestBed.createComponent(RecordGiftComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    await fixture.whenStable();
  });

  it('should create and load reception order', () => {
    expect(component).toBeTruthy();
    expect(giftService.getReceptionOrder).toHaveBeenCalled();
    expect(component.loading).toBeFalse();
  });

  it('should show a platform dropdown on the custom gift form', () => {
    fixture.detectChanges();
    const platformSelect = fixture.nativeElement.querySelector('#customPaymentPlatformId') as HTMLSelectElement | null;
    expect(platformSelect).toBeTruthy();
    expect(component.customPlatformOptions().length).toBeGreaterThan(0);
  });

  it('should enable record when a custom gift row is complete', () => {
    component.activeUserId = 1;
    component.form.patchValue({
      customRecipientId: 2,
      customAmount: 25,
      customPaymentPlatformId: 1
    });
    fixture.detectChanges();

    expect(component.recordButton.disabled).toBeFalse();
  });

  it('should record custom gifts via recordGifts', () => {
    component.activeUserId = 1;
    component.form.patchValue({
      customRecipientId: 2,
      customAmount: 25,
      customPaymentPlatformId: 1
    });

    component.onConfirmRecord();

    expect(giftService.recordGifts).toHaveBeenCalled();
    const [giftsArg, impersonateArg] = giftService.recordGifts.calls.mostRecent().args;
    expect(giftsArg).toEqual([
      jasmine.objectContaining({
        amount: 25,
        paymentPlatformId: 1,
        recipientId: 2,
        isCustom: true
      })
    ]);
    expect(impersonateArg == null).toBeTrue();
    expect(toastService.success).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/app/crew/gift-log']);
  });

  it('should keep the active user reception entries and disable their inputs', () => {
    component.activeUserId = 1;
    giftService.getReceptionOrder.and.returnValue(of([
      {
        userId: 1,
        username: 'James',
        amountNeeded: 100,
        entryType: 'cycle',
        middlemanOptions: [],
        noSuitableMiddleman: false,
        giverPlatformIds: [1],
        recipientPlatformIds: [1],
        commonPlatformIds: [1],
        hasUnverifiedPending: false,
        pendingUnverifiedAmount: 0,
        isUnlimitedNeed: false
      },
      {
        userId: 2,
        username: 'Ritu',
        amountNeeded: 200,
        entryType: 'cycle',
        middlemanOptions: [],
        noSuitableMiddleman: false,
        giverPlatformIds: [1],
        recipientPlatformIds: [1],
        commonPlatformIds: [1],
        hasUnverifiedPending: false,
        pendingUnverifiedAmount: 0,
        isUnlimitedNeed: false
      }
    ] as any));

    component['loadReceptionOrder']();
    fixture.detectChanges();

    expect(component.receptionEntries.length).toBe(2);
    expect(component.isOwnEntry(component.receptionEntries[0])).toBeTrue();
    expect(component.entries.at(0)?.disabled).toBeTrue();
    expect(component.entries.at(1)?.disabled).toBeFalse();
  });
});
