import { describe, expect, it } from 'vitest';
import { formatUsage } from './usage';

describe('formatUsage (limites gratuitos)', () => {
  it('shows bytes in a readable unit', () => {
    expect(formatUsage(512, 'bytes')).toBe('512 B');
    expect(formatUsage(512 * 1024 * 1024, 'bytes')).toBe('512 MB');
    expect(formatUsage(10 * 1024 ** 3, 'bytes')).toBe('10 GB');
    expect(formatUsage(1536, 'bytes')).toBe('1,5 KB');
  });

  it('keeps other units as numbers', () => {
    expect(formatUsage(1000000, 'operações')).toBe('1.000.000');
  });
});
