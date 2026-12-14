import { defineConfig } from 'vite';
import { fileURLToPath } from 'node:url';
// Private browser harness: expose the existing drawing projection only in this
// isolated build. Neither Pages nor Capacitor packages this output directory.
export default defineConfig({
  resolve: process.env.ROADSTER_RADIO_OUTAGE_TEST === '1' ? {
    alias: { './radio-media': fileURLToPath(new URL('./fixtures/radio-media.ts', import.meta.url)) },
  } : undefined,
  define:{ 'import.meta.env.DEV':'true', __BUILD_ID__:JSON.stringify('duel-test') },
  build:{outDir:'artifacts/duel-test-site',target:['safari15','chrome100'],chunkSizeWarningLimit:2700},
});
