import { parseLinkSegments } from './link.util';

describe('parseLinkSegments', () => {
  const links = (text: string) =>
    parseLinkSegments(text).filter(s => s.type === 'link').map(s => ({ value: s.value, href: s.href }));

  it('detects http and https links inside text', () => {
    expect(parseLinkSegments('see https://example.org/a?b=1 now')).toEqual([
      { type: 'text', value: 'see ' },
      { type: 'link', value: 'https://example.org/a?b=1', href: 'https://example.org/a?b=1' },
      { type: 'text', value: ' now' }
    ]);
  });

  it('upgrades bare www. links to https', () => {
    expect(links('go to www.example.org')).toEqual([
      { value: 'www.example.org', href: 'https://www.example.org/' }
    ]);
  });

  it('leaves sentence punctuation and unmatched brackets outside the link', () => {
    expect(links('Read this: https://example.org/page.')).toEqual([
      { value: 'https://example.org/page', href: 'https://example.org/page' }
    ]);
    expect(links('(see https://example.org/x)')[0].value).toBe('https://example.org/x');
  });

  it('keeps balanced parentheses that belong to the URL', () => {
    expect(links('https://en.wikipedia.org/wiki/Mutual_aid_(organization)')[0].value)
      .toBe('https://en.wikipedia.org/wiki/Mutual_aid_(organization)');
  });

  it('never links non-http schemes', () => {
    expect(links('javascript:alert(1) data:text/html,hi mailto:a@b.org')).toEqual([]);
  });

  it('returns plain text when there are no links', () => {
    expect(parseLinkSegments('just words')).toEqual([{ type: 'text', value: 'just words' }]);
  });
});
