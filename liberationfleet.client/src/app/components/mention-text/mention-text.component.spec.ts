import { ComponentFixture, TestBed } from '@angular/core/testing';
import { MentionTextComponent } from './mention-text.component';

describe('MentionTextComponent', () => {
  let fixture: ComponentFixture<MentionTextComponent>;

  function render(text: string, mentions = true): HTMLElement {
    fixture = TestBed.createComponent(MentionTextComponent);
    fixture.componentRef.setInput('text', text);
    fixture.componentRef.setInput('mentions', mentions);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [MentionTextComponent] });
  });

  it('renders links as safe external anchors', () => {
    const anchor = render('hi @alice see https://example.org/x').querySelector('a.text-link') as HTMLAnchorElement;
    expect(anchor.getAttribute('href')).toBe('https://example.org/x');
    expect(anchor.target).toBe('_blank');
    expect(anchor.rel).toContain('noopener');
    expect(anchor.textContent).toBe('https://example.org/x');
  });

  it('still highlights mentions outside links but not "@" inside a URL', () => {
    const el = render('@alice https://example.org/@bob');
    const mentions = Array.from(el.querySelectorAll('.mention-highlight')).map(m => m.textContent);
    expect(mentions).toEqual(['alice']);
    expect(el.querySelector('a.text-link')?.textContent).toBe('https://example.org/@bob');
  });

  it('can skip mention highlighting while still linking', () => {
    const el = render('@alice www.example.org', false);
    expect(el.querySelector('.mention-highlight')).toBeNull();
    expect(el.querySelector('a.text-link')?.getAttribute('href')).toBe('https://www.example.org/');
  });
});
