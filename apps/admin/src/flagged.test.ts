import { describe, expect, it } from 'vitest';
import { flaggedTerm, normalizeName } from './flagged';

describe('flagged names (warning only)', () => {
  it('ignores accents, case, spaces and common swaps', () => {
    expect(normalizeName('P4l@vr ã0')).toBe('palavrao');
    expect(flaggedTerm(['Time P4L@VR40 FC'], ['palavrão'])).toBe('palavrão');
  });

  it('returns null when nothing matches or there are no terms', () => {
    expect(flaggedTerm(['Jogador Exemplo'], ['palavrao'])).toBeNull();
    expect(flaggedTerm(['qualquer'], [])).toBeNull();
    expect(flaggedTerm([null, undefined], ['x1'])).toBeNull();
  });
});
