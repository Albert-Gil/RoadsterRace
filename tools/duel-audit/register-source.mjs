import { registerHooks } from 'node:module';

// The game uses extensionless TypeScript imports in Vite. Resolve them for the Node 24 harness.
registerHooks({
  resolve(specifier, context, nextResolve) {
    const gameSource = context.parentURL?.endsWith('.ts') && !context.parentURL.includes('/node_modules/');
    if (gameSource && specifier.startsWith('.') && !/\.[a-z]+$/i.test(specifier)) {
      return nextResolve(specifier + '.ts', context);
    }
    return nextResolve(specifier, context);
  },
});
