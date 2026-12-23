import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ContentReportService } from './content-report.service';
import { BlockCacheInvalidationService } from './block-cache-invalidation.service';

describe('ContentReportService', () => {
  let service: ContentReportService;
  let http: HttpTestingController;
  let blockCaches: jasmine.SpyObj<BlockCacheInvalidationService>;

  beforeEach(() => {
    blockCaches = jasmine.createSpyObj<BlockCacheInvalidationService>('BlockCacheInvalidationService', ['invalidate']);
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: BlockCacheInvalidationService, useValue: blockCaches }
      ]
    });
    service = TestBed.inject(ContentReportService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  const request = {
    reason: 'Harassment',
    targetType: 'ForumPost',
    targetResourceId: 7,
    evidencePlaintextJson: '{}',
    alsoBlockAuthor: true
  } as Parameters<ContentReportService['create']>[0];

  it('drops cached content lists when the author was blocked', () => {
    service.create(request).subscribe();
    http.expectOne('/api/reports').flush({ success: true, message: '', authorBlocked: true });
    expect(blockCaches.invalidate).toHaveBeenCalledTimes(1);
  });

  it('keeps cached content lists for a report without a block', () => {
    service.create(request).subscribe();
    http.expectOne('/api/reports').flush({ success: true, message: '', authorBlocked: false });
    expect(blockCaches.invalidate).not.toHaveBeenCalled();
  });
});
