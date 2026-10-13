import { defineConfig } from 'vitest/config';
import path from 'node:path';

export default defineConfig({
  resolve: {
    alias: {
      '@db/shared': path.resolve(__dirname, '../../packages/shared/src/index.ts'),
      '@ui': path.resolve(__dirname, 'src/app/shared/ui'),
    },
  },
  test: {
    environment: 'jsdom',
    include: ['src/**/*.spec.ts'],
    setupFiles: ['src/test-setup.ts'],
    globals: true,
  },
});
