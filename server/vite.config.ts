import { readFileSync } from 'node:fs';
import { resolve } from 'node:path';
import { defineConfig, type Plugin } from 'vite';
import { contractHash, contractModulePaths } from './contract.ts';

const root = resolve(import.meta.dirname, '..');
const entry = 'server/index.ts';
const lineWorker = 'server/line-compiler-worker.ts';

/** Writes dist-server/contract.json: the hash of every source module bundled into the server, plus the lockfile. */
function releaseContract(): Plugin {
  return {
    name: 'roadster-release-contract',
    generateBundle() {
      const paths = contractModulePaths(root, this.getModuleIds());
      if (!paths.includes(entry) || !paths.includes(lineWorker)) this.error('The release contract is missing a room server entry point');
      const sources = paths.map(path => ({ path, content: readFileSync(resolve(root, path), 'utf8') }));
      sources.push({ path: 'pnpm-lock.yaml', content: readFileSync(resolve(root, 'pnpm-lock.yaml'), 'utf8') });
      this.emitFile({ type: 'asset', fileName: 'contract.json', source: JSON.stringify({ contract: contractHash(sources), modules: sources.length }) + '\n' });
    },
  };
}

export default defineConfig({
  publicDir: false,
  plugins: [releaseContract()],
  build: {
    ssr: true, target: 'node24', outDir: 'dist-server', emptyOutDir: true,
    rollupOptions: { input: { index: resolve(root, entry), 'line-compiler-worker': resolve(root, lineWorker) } },
  },
});
