import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { of } from 'rxjs';
import { ProfileComponent } from './profile.component';
import { AuthService } from '../../services/auth.service';
import { ProfileService } from '../../services/profile.service';
import { ToastService } from '../../components/toast/toast.component';
import {
  createAuthServiceMock,
  createProfileServiceMock,
  createToastServiceMock,
  provideAppShellMocks
} from '../../testing/test-helpers';

describe('ProfileComponent', () => {
  let fixture: ComponentFixture<ProfileComponent>;
  let component: ProfileComponent;
  let profileService: jasmine.SpyObj<ProfileService>;
  let authService: jasmine.SpyObj<AuthService>;
  let router: Router;

  const mockProfile = {
    id: 4,
    username: 'James',
    email: 'james@example.com',
    paymentPlatforms: [{ id: 1, platformId: 1, platform: 'PayPal', handle: 'james@example.com' }],
    roles: ['Organizer'],
    inNeedOfAid: true,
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
      membershipStatus: false,
      lifetimeContributions: 0,
      receptionThisYear: 0,
      percentBoost: 0,
      priorityScore: 0
    }
  };

  beforeEach(async () => {
    profileService = createProfileServiceMock();
    authService = createAuthServiceMock();
    profileService.getProfile.and.returnValue(of(mockProfile));

    await TestBed.configureTestingModule({
      imports: [ProfileComponent],
      providers: [
        provideRouter([]),
        ...provideAppShellMocks(),
        { provide: AuthService, useValue: authService },
        { provide: ProfileService, useValue: profileService },
        { provide: ToastService, useValue: createToastServiceMock() }
      ]
    }).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate');

    fixture = TestBed.createComponent(ProfileComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create and load profile from API', () => {
    expect(component).toBeTruthy();
    expect(profileService.getProfile).toHaveBeenCalled();
    expect(component.profile?.username).toBe('James');
  });

  it('should navigate to child settings segments', () => {
    component.goTo('mutual-aid');
    expect(router.navigate).toHaveBeenCalledWith(['/app/profile/user', 'mutual-aid']);
  });

  it('should log out and navigate to sign-in', () => {
    component.onLogout();
    expect(authService.logout).toHaveBeenCalled();
    expect(router.navigate).toHaveBeenCalledWith(['/sign-in']);
  });
});
