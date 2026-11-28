import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { ClubCrest, initials, safeColor } from '../src';

describe('club crest fallback', () => {
  it('builds initials from the name', () => {
    expect(initials('Sport Club Exemplo')).toBe('SCE');
    expect(initials('Flamengo')).toBe('FLA');
    expect(initials('   ')).toBe('?');
  });

  it('never uses non-hex colors from data', () => {
    expect(safeColor('#1E3A8A', '#000000')).toBe('#1E3A8A');
    expect(safeColor('red;background:url(x)', '#000000')).toBe('#000000');
    expect(safeColor('url(javascript:alert(1))', '#000000')).toBe('#000000');
  });

  it('renders a monogram when there is no uploaded crest', () => {
    render(<ClubCrest name="Exemplo FC" shortName="EXF" primaryColor="javascript:x" />);
    const crest = screen.getByRole('img', { name: 'Monograma do Exemplo FC' });
    expect(crest).toHaveTextContent('EXF');
    expect(crest.querySelector('path')?.getAttribute('fill')).toBe('#323743');
  });
});
