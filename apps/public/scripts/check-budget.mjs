// E7: performance budget of the public site (gzip sizes, what the visitor downloads). Runs after `vite build`.
/* global URL, console, process */
import { readdirSync, readFileSync } from 'node:fs';
import { gzipSync } from 'node:zlib';

const budget = {
  /** Largest single chunk (React and the router are the biggest). */
  chunk: 100 * 1024,
  /** Every script together (pages are loaded on demand, so a visitor downloads less). */
  scripts: 300 * 1024,
  styles: 15 * 1024,
};

const dir = new URL('../dist/assets/', import.meta.url);
const files = readdirSync(dir).map((name) => ({
  name,
  gzip: gzipSync(readFileSync(new URL(name, dir))).length,
}));
const kb = (n) => `${(n / 1024).toFixed(1)} KB`;
const scripts = files.filter((f) => f.name.endsWith('.js'));
const styles = files.filter((f) => f.name.endsWith('.css'));
const problems = [
  ...scripts
    .filter((f) => f.gzip > budget.chunk)
    .map((f) => `${f.name}: ${kb(f.gzip)} > ${kb(budget.chunk)}`),
];
const total = scripts.reduce((n, f) => n + f.gzip, 0);
const css = styles.reduce((n, f) => n + f.gzip, 0);
if (total > budget.scripts) problems.push(`scripts: ${kb(total)} > ${kb(budget.scripts)}`);
if (css > budget.styles) problems.push(`styles: ${kb(css)} > ${kb(budget.styles)}`);

console.log(
  `Orçamento: scripts ${kb(total)} / ${kb(budget.scripts)}, estilos ${kb(css)} / ${kb(budget.styles)}`,
);
if (problems.length > 0) {
  console.error(`Orçamento de desempenho estourado:\n${problems.join('\n')}`);
  process.exit(1);
}
