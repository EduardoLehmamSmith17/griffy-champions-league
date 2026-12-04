import { fireEvent, render, screen } from '@testing-library/react';
import { useState } from 'react';
import { describe, expect, it } from 'vitest';
import { Tabs } from '../src';

const tabs = [
  { id: 'all', label: 'Geral' },
  { id: 'ut', label: 'Ultimate Team' },
  { id: 'clubs', label: 'Clubs' },
] as const;

function Harness() {
  const [active, setActive] = useState<(typeof tabs)[number]['id']>('all');
  return <Tabs tabs={tabs} active={active} onChange={setActive} label="Modalidade" />;
}

describe('tabs keyboard (ARIA tabs pattern)', () => {
  it('keeps only the active tab in the Tab order', () => {
    render(<Harness />);
    expect(screen.getByRole('tab', { name: 'Geral' })).toHaveAttribute('tabindex', '0');
    expect(screen.getByRole('tab', { name: 'Clubs' })).toHaveAttribute('tabindex', '-1');
  });

  it('moves and selects with arrows, wrapping, Home and End', () => {
    render(<Harness />);
    const first = screen.getByRole('tab', { name: 'Geral' });
    first.focus();
    fireEvent.keyDown(first, { key: 'ArrowRight' });
    const ut = screen.getByRole('tab', { name: 'Ultimate Team' });
    expect(ut).toHaveAttribute('aria-selected', 'true');
    expect(ut).toHaveFocus();
    fireEvent.keyDown(ut, { key: 'End' });
    expect(screen.getByRole('tab', { name: 'Clubs' })).toHaveAttribute('aria-selected', 'true');
    fireEvent.keyDown(screen.getByRole('tab', { name: 'Clubs' }), { key: 'ArrowRight' });
    expect(first).toHaveAttribute('aria-selected', 'true');
    fireEvent.keyDown(first, { key: 'ArrowLeft' });
    expect(screen.getByRole('tab', { name: 'Clubs' })).toHaveAttribute('aria-selected', 'true');
    fireEvent.keyDown(screen.getByRole('tab', { name: 'Clubs' }), { key: 'Home' });
    expect(first).toHaveFocus();
  });
});
