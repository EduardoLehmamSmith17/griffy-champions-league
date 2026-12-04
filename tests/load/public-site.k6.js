/* global __ENV */
// E7: load test of the public site (static, served by Cloudflare). Run only against staging, never production:
//   k6 run -e BASE_URL=https://<staging>.pages.dev -e DATA_URL=https://<staging-data-host> tests/load/public-site.k6.js
// Simulates a live-stream spike: visitors open the home page, the manifest and the data files it lists.
import http from 'k6/http';
import { check, sleep } from 'k6';

const BASE_URL = __ENV.BASE_URL;
const DATA_URL = __ENV.DATA_URL ?? `${BASE_URL}/data`;

export const options = {
  scenarios: {
    live_spike: {
      executor: 'ramping-vus',
      startVUs: 0,
      stages: [
        { duration: '1m', target: 200 },
        { duration: '3m', target: 500 },
        { duration: '1m', target: 0 },
      ],
    },
  },
  thresholds: {
    http_req_failed: ['rate<0.01'],
    http_req_duration: ['p(95)<800'],
  },
};

export default function () {
  if (!BASE_URL) throw new Error('BASE_URL is required (staging only).');
  check(http.get(`${BASE_URL}/`), { 'home 200': (r) => r.status === 200 });
  const manifest = http.get(`${DATA_URL}/manifest.json`);
  check(manifest, { 'manifest 200': (r) => r.status === 200 });
  if (manifest.status === 200) {
    const files = Object.values(manifest.json('files') ?? {});
    for (const file of files.slice(0, 6)) {
      const res = http.get(`${DATA_URL}/${file.path}?v=${file.sha256.slice(0, 16)}`);
      check(res, { 'data 200': (r) => r.status === 200 });
    }
  }
  sleep(1);
}
