import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ZipCodeListEditorComponent } from './zip-code-list-editor.component';

describe('ZipCodeListEditorComponent', () => {
  let fixture: ComponentFixture<ZipCodeListEditorComponent>;
  let component: ZipCodeListEditorComponent;
  let emitted: string[][];

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ZipCodeListEditorComponent]
    }).compileComponents();

    fixture = TestBed.createComponent(ZipCodeListEditorComponent);
    component = fixture.componentInstance;
    emitted = [];
    component.zipCodesChange.subscribe(z => emitted.push(z));
    fixture.detectChanges();
  });

  it('adds a valid typed code when the field loses focus', () => {
    component.draft = '15213';
    component.onDraftBlur();

    expect(emitted).toEqual([['15213']]);
    expect(component.draft).toBe('');
  });

  it('leaves invalid or duplicate input alone on blur without showing an error', () => {
    component.zipCodes = ['15213'];
    component.draft = '15213';
    component.onDraftBlur();
    component.draft = '!';
    component.onDraftBlur();

    expect(emitted).toEqual([]);
    expect(component.draftError).toBe('');
  });
});
