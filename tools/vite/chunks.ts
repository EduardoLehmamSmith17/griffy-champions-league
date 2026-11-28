/**
 * Shared by apps/admin and apps/public: splits stable third-party code into its own chunks, so each chunk stays
 * small (no size warnings) and the browser keeps vendor code cached between releases.
 */
const groups: [name: string, packages: string[]][] = [
  ['react', ['react', 'react-dom', 'scheduler']],
  ['router', ['@tanstack']],
  ['zod', ['zod']],
  ['icons', ['lucide-react']],
];

export function vendorChunk(id: string): string | undefined {
  const path = id.replaceAll('\\', '/');
  return groups.find(([, packages]) => packages.some((p) => path.includes(`/node_modules/${p}/`)))?.[0];
}
