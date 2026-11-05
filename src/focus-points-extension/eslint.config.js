import js from '@eslint/js';
import reactHooks from 'eslint-plugin-react-hooks';
import globals from 'globals';
import tseslint from 'typescript-eslint';

const timerBan = {
  'no-restricted-globals': [
    'error',
    {
      name: 'setTimeout',
      message: 'Service Worker usypia się: używaj chrome.alarms.',
    },
    {
      name: 'setInterval',
      message: 'Service Worker usypia się: używaj chrome.alarms.',
    },
  ],
};

export default tseslint.config(
  { ignores: ['.output/', '.wxt/', 'node_modules/', 'test-results/', 'playwright-report/'] },
  js.configs.recommended,
  ...tseslint.configs.recommended,
  {
    files: ['**/*.{ts,tsx}'],
    languageOptions: { globals: { ...globals.browser, ...globals.webextensions } },
    plugins: { 'react-hooks': reactHooks },
    rules: {
      'react-hooks/rules-of-hooks': 'error',
      'react-hooks/exhaustive-deps': 'error',
      '@typescript-eslint/no-non-null-assertion': 'off',
    },
  },
  {
    files: ['entrypoints/background.ts', 'lib/blocking/**/*.ts'],
    rules: timerBan,
  },
  {
    files: ['**/*.cjs', 'scripts/**/*.mjs', 'tests/e2e/**/*.ts', 'playwright.config.ts'],
    languageOptions: { globals: globals.node },
    rules: { '@typescript-eslint/no-require-imports': 'off' },
  },
);
