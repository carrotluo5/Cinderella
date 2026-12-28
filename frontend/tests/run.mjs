import { spawnSync } from 'node:child_process';
import { mkdtempSync, readdirSync, rmSync } from 'node:fs';
import { join, resolve } from 'node:path';
import { build } from 'vite';

const tests = readdirSync('tests').filter((name) => name.endsWith('.test.ts'));
if (!tests.length) throw new Error('No frontend tests found');
const outDir = mkdtempSync(resolve('node_modules', '.cinderella-tests-'));
try {
  await build({
    configFile: false,
    logLevel: 'error',
    resolve: {
      alias: {
        '@launcher-kit/ui': resolve('../shared/launcher-kit/ui/src'),
        react: resolve('node_modules/react'),
        'react-dom': resolve('node_modules/react-dom'),
        'framer-motion': resolve('node_modules/framer-motion'),
        'lucide-react': resolve('node_modules/lucide-react'),
      },
      dedupe: ['react', 'react-dom', 'framer-motion', 'lucide-react'],
    },
    esbuild: { jsx: 'automatic' },
    build: {
      ssr: true,
      outDir,
      emptyOutDir: false,
      rollupOptions: {
        input: tests.map((file) => resolve('tests', file)),
        output: { entryFileNames: '[name].mjs' },
      },
    },
  });
  const files = tests.map((file) => join(outDir, file.replace(/\.ts$/, '.mjs')));
  const run = spawnSync(process.execPath, ['--test', ...files], { stdio: 'inherit' });
  if (run.error) throw run.error;
  process.exitCode = run.status ?? 1;
} finally {
  rmSync(outDir, { recursive: true, force: true });
}
