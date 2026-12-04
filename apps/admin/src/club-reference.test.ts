import { describe, expect, it } from 'vitest';
import { clubReference, referenceCountries, referenceShortName } from './club-reference';

describe('club reference (FC 27)', () => {
  it('has no repeated club inside a league and gives every club a usable sigla', () => {
    for (const league of clubReference) {
      expect(new Set(league.clubs).size).toBe(league.clubs.length);
      for (const club of league.clubs) {
        const sigla = referenceShortName(club);
        expect(sigla).toMatch(/^[A-Z0-9]{2,20}$/);
      }
    }
  });

  it('uses known siglas and builds the others from the main words', () => {
    expect(referenceShortName('Real Madrid')).toBe('RMA');
    expect(referenceShortName('Sevilla FC')).toBe('SEV');
    expect(referenceShortName('1. FC Kaiserslautern')).toBe('FCK');
    expect(referenceShortName('Stade Rennais FC')).toBe('STR');
  });

  it('lists each country once', () => {
    expect(new Set(referenceCountries).size).toBe(referenceCountries.length);
    expect(referenceCountries).toContain('Espanha');
  });
});
