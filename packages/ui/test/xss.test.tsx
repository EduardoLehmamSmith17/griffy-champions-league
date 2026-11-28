import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { EmptyState, PageHeader } from '../src';

const payload = '<img src=x onerror="window.__xss=1"><script>window.__xss=1</script>';

describe('untrusted text is rendered as text (D10)', () => {
  it('PageHeader shows an XSS payload literally', () => {
    const { container } = render(<PageHeader title={payload} description={payload} />);
    expect(screen.getByRole('heading', { level: 1 })).toHaveTextContent(payload);
    expect(container.querySelector('img')).toBeNull();
    expect(container.querySelector('script')).toBeNull();
  });

  it('EmptyState shows an XSS payload literally', () => {
    const { container } = render(<EmptyState title={payload} description={payload} />);
    expect(screen.getByRole('heading', { level: 2 })).toHaveTextContent(payload);
    expect(container.querySelector('img')).toBeNull();
    expect(container.querySelector('script')).toBeNull();
  });
});
