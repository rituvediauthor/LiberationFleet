import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { provideRouter } from '@angular/router';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { of, throwError } from 'rxjs';
import { CreateCrewComponent } from './create-crew.component';
import { CrewService } from '../../services/crew.service';
import { NavigationService } from '../../services/navigation.service';
import { ToastService } from '../../components/toast/toast.component';
import { createCrewServiceMock, createToastServiceMock } from '../../testing/test-helpers';
import { provideHttpClient, withInterceptorsFromDi } from '@angular/common/http';

describe('CreateCrewComponent', () => {
  let fixture: ComponentFixture<CreateCrewComponent>;
  let component: CreateCrewComponent;
  let crewService: jasmine.SpyObj<CrewService>;
  let toastService: jasmine.SpyObj<ToastService>;
  let router: Router;

  beforeEach(async () => {
    crewService = createCrewServiceMock();
    toastService = createToastServiceMock();

    await TestBed.configureTestingModule({
    imports: [CreateCrewComponent],
    providers: [
        provideRouter([]),
        { provide: CrewService, useValue: crewService },
        { provide: ToastService, useValue: toastService },
        provideHttpClient(withInterceptorsFromDi()),
        provideHttpClientTesting()
    ]
}).compileComponents();

    router = TestBed.inject(Router);
    spyOn(router, 'navigate').and.returnValue(Promise.resolve(true));

    fixture = TestBed.createComponent(CreateCrewComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create with invalid form and disabled create button', () => {
    expect(component.form.invalid).toBeTrue();
    expect(component.createButton.disabled).toBeTrue();
  });

  it('should not submit when form is invalid', () => {
    component.onSubmit();
    expect(crewService.create).not.toHaveBeenCalled();
  });

  it('should create crew and navigate on success', () => {
    crewService.create.and.returnValue(of({ success: true, message: 'Crew created successfully' }));

    component.form.setValue({
      name: 'My Crew',
      maxSize: 6,
      privacy: 'Public',
      scope: 'Online',
      countryCode: null,
      allowedZipCodes: []
    });
    component.onSubmit();

    expect(crewService.create).toHaveBeenCalledWith({
      name: 'My Crew',
      maxSize: 6,
      privacy: 'Public',
      scope: 'Online',
      countryCode: null,
      allowedZipCodes: []
    });
    expect(toastService.success).toHaveBeenCalledWith('Crew created successfully');
    expect(router.navigate).toHaveBeenCalledWith(['/app/crew']);
  });

  it('should include country and allowed zip codes for local crews', () => {
    crewService.create.and.returnValue(of({ success: true, message: 'Crew created successfully' }));

    component.form.setValue({
      name: 'Local Crew',
      maxSize: 6,
      privacy: 'Public',
      scope: 'Local',
      countryCode: 'US',
      allowedZipCodes: ['90210', '90001']
    });
    component.onSubmit();

    expect(crewService.create).toHaveBeenCalledWith(jasmine.objectContaining({
      scope: 'Local',
      countryCode: 'US',
      allowedZipCodes: ['90210', '90001']
    }));
  });

  it('should keep Create disabled for a local crew with no postal codes', () => {
    component.form.setValue({
      name: 'Local Crew',
      maxSize: 6,
      privacy: 'Public',
      scope: 'Local',
      countryCode: 'US',
      allowedZipCodes: []
    });

    expect(component.form.invalid).toBeTrue();
    expect(component.createButton.disabled).toBeTrue();
    component.onSubmit();
    expect(crewService.create).not.toHaveBeenCalled();
  });

  it('should show error toast on failure response', () => {
    crewService.create.and.returnValue(of({ success: false, message: 'Already in a crew' }));

    component.form.setValue({
      name: 'My Crew',
      maxSize: 6,
      privacy: 'Public',
      scope: 'Online',
      countryCode: null,
      allowedZipCodes: []
    });
    component.onSubmit();

    expect(toastService.error).toHaveBeenCalledWith('Already in a crew');
    expect(component.isLoading).toBeFalse();
  });

  it('should show error toast on HTTP error', () => {
    crewService.create.and.returnValue(throwError(() => ({ error: { message: 'Server error' } })));

    component.form.setValue({
      name: 'My Crew',
      maxSize: 6,
      privacy: 'Public',
      scope: 'Online',
      countryCode: null,
      allowedZipCodes: []
    });
    component.onSubmit();

    expect(toastService.error).toHaveBeenCalledWith('Server error');
  });

  it('should navigate back to crew home', () => {
    const navigation = TestBed.inject(NavigationService);
    spyOn(navigation, 'back');
    component.backButton.onClick?.();
    expect(navigation.back).toHaveBeenCalledWith(['/app/crew']);
  });
});
