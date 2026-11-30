// Serves a built static site (default apps/public/dist) applying its Cloudflare Pages `_headers` file, so security
// scans (OWASP ZAP in .github/workflows/security.yml) see the same headers as production.
// Usage: node tools/serve-static.mjs [dir] [port]. Binds to 127.0.0.1 only; for CI and local checks, never production.
import { createReadStream, existsSync, readFileSync, statSync } from 'node:fs';
import { createServer } from 'node:http';
import { extname, join, normalize, resolve, sep } from 'node:path';

const root = resolve(process.argv[2] ?? 'apps/public/dist');
const port = Number(process.argv[3] ?? 4180);
const host = process.env.SERVE_HOST ?? '127.0.0.1';

const types = {
  '.html': 'text/html; charset=utf-8',
  '.js': 'text/javascript; charset=utf-8',
  '.css': 'text/css; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.svg': 'image/svg+xml',
  '.png': 'image/png',
  '.webp': 'image/webp',
  '.woff2': 'font/woff2',
  '.txt': 'text/plain; charset=utf-8',
};

/** Parses `_headers`: a path pattern line followed by indented `Name: value` lines. */
function parseHeaders(file) {
  const rules = [];
  if (!existsSync(file)) return rules;
  let current = null;
  for (const line of readFileSync(file, 'utf8').split(/\r?\n/)) {
    if (!line.trim() || line.trim().startsWith('#')) continue;
    if (!/^\s/.test(line)) {
      current = { pattern: line.trim(), headers: [] };
      rules.push(current);
    } else if (current) {
      const i = line.indexOf(':');
      if (i > 0) current.headers.push([line.slice(0, i).trim(), line.slice(i + 1).trim()]);
    }
  }
  return rules;
}

const matches = (pattern, path) =>
  pattern.endsWith('*') ? path.startsWith(pattern.slice(0, -1)) : pattern === path;
const rules = parseHeaders(join(root, '_headers'));

createServer((req, res) => {
  const url = new URL(req.url ?? '/', 'http://localhost');
  let path = decodeURIComponent(url.pathname);
  let file = normalize(join(root, path));
  if (!file.startsWith(root + sep) && file !== root) {
    res.writeHead(400).end();
    return;
  }
  if (existsSync(file) && statSync(file).isDirectory()) {
    file = join(file, 'index.html');
    path = path.endsWith('/') ? `${path}index.html` : `${path}/index.html`;
  }
  const found = existsSync(file) && statSync(file).isFile() && !file.endsWith(`${sep}_headers`);
  for (const rule of rules) {
    if (matches(rule.pattern, path) || matches(rule.pattern, url.pathname)) {
      for (const [name, value] of rule.headers) res.setHeader(name, value);
    }
  }
  if (req.method !== 'GET' && req.method !== 'HEAD') {
    res.writeHead(405, { Allow: 'GET, HEAD' }).end();
    return;
  }
  if (!found) {
    res.writeHead(404, { 'Content-Type': 'text/plain; charset=utf-8' }).end('Not found');
    return;
  }
  res.writeHead(200, { 'Content-Type': types[extname(file)] ?? 'application/octet-stream' });
  if (req.method === 'HEAD') res.end();
  else createReadStream(file).pipe(res);
}).listen(port, host, () => {
  console.log(`Serving ${root} on http://${host}:${String(port)}`);
});
