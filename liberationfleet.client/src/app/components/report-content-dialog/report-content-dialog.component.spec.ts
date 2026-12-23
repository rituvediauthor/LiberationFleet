import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { ReportContentDialogComponent } from './report-content-dialog.component';
import { ContentReportService } from '../../services/content-report.service';
import { ToastService } from '../toast/toast.component';
import { CreateContentReportRequest } from '../../models/content-report.model';

describe('ReportContentDialogComponent', () => {
  let fixture: ComponentFixture<ReportContentDialogComponent>;
  let component: ReportContentDialogComponent;
  let sent: CreateContentReportRequest | null;

  beforeEach(async () => {
    sent = null;
    await TestBed.configureTestingModule({
      imports: [ReportContentDialogComponent],
      providers: [
        {
          provide: ContentReportService,
          useValue: {
            create: (request: CreateContentReportRequest) => {
              sent = request;
              return of({ success: true, message: 'ok', authorBlocked: !!request.alsoBlockAuthor });
            },
            buildEvidenceJson: () => '{}'
          }
        },
        { provide: ToastService, useValue: { success: () => undefined, error: () => undefined } }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(ReportContentDialogComponent);
    component = fixture.componentInstance;
    component.visible = true;
    component.targetType = 'ForumComment';
    component.targetResourceId = 5;
  });

  it('never sends an author id, so anonymous authors can be blocked without being identified', () => {
    component.mode = 'block';
    fixture.detectChanges();
    component.reason = 'Harassment';
    component.submit();

    expect(sent).not.toBeNull();
    expect('targetAuthorUserId' in sent!).toBeFalse();
    expect(sent!.alsoBlockAuthor).toBeTrue();
  });

  it('block mode always blocks the author, even when the checkbox was cleared', () => {
    component.mode = 'block';
    component.alsoBlockAuthor = false;
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('h2').textContent).toContain('Block user');
    expect(fixture.nativeElement.textContent).not.toContain('Also block this user');

    let emitted: { blocked: boolean } | null = null;
    component.submitted.subscribe(result => (emitted = result));
    component.reason = 'Other';
    component.submit();

    expect(sent?.alsoBlockAuthor).toBeTrue();
    expect(sent?.reason).toBe('Other');
    expect(emitted!.blocked).toBeTrue();
  });

  it('report mode respects the "Also block" checkbox', () => {
    fixture.detectChanges();
    component.alsoBlockAuthor = false;
    component.reason = 'Spam';
    component.submit();

    expect(sent?.alsoBlockAuthor).toBeFalse();
  });

  it('requires a reason before blocking', () => {
    component.mode = 'block';
    fixture.detectChanges();

    expect(component.canSubmit).toBeFalse();
  });
});
