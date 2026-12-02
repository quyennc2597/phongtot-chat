// @ts-check
// ESLint flat config — typescript-eslint strict + eslint-plugin-vue (ADR-0026).
// Ranh giới thư viện bằng `no-restricted-imports` theo thư mục (áp cho cả .ts và .vue):
//   type:ui (chat-ui)        → chỉ được import design-tokens (type:tokens), không chat-core/api-client/pt-bridge.
//   type:data (chat-core)    → không import chat-ui, không import app, không file .vue.
//   type:feature (chat-feature) → chat-core + chat-ui, không import app.
//   type:tokens/util         → không import lib nào khác.
//   scope:chat-web ↔ scope:admin không import lẫn nhau.
const eslint = require('@eslint/js');
const tseslint = require('typescript-eslint');
const vue = require('eslint-plugin-vue');
const vueParser = require('vue-eslint-parser');

/** @param {string[]} groups @param {string} message */
const restrict = (groups, message) => ({
  'no-restricted-imports': ['error', { patterns: [{ group: groups, message }] }],
});

module.exports = tseslint.config(
  {
    ignores: ['dist/**', 'node_modules/**', 'coverage/**', 'libs/api-client/**', 'libs/pt-bridge/**', '**/*.d.ts'],
  },
  {
    files: ['**/*.ts', '**/*.vue'],
    extends: [eslint.configs.recommended, ...tseslint.configs.strict, ...tseslint.configs.stylistic, ...vue.configs['flat/recommended']],
    languageOptions: {
      parser: vueParser,
      parserOptions: { parser: tseslint.parser, extraFileExtensions: ['.vue'], sourceType: 'module' },
      globals: { window: 'readonly', document: 'readonly' },
    },
    rules: {
      '@typescript-eslint/no-explicit-any': 'error',
      '@typescript-eslint/no-non-null-assertion': 'error',
      '@typescript-eslint/consistent-type-imports': ['error', { fixStyle: 'inline-type-imports' }],
      'no-console': ['error', { allow: ['warn', 'error'] }],
      eqeqeq: ['error', 'always'],
      // Quy ước tên: component chat-ui PtXxx.vue, trang XxxPage.vue, modal XxxDialog.vue.
      'vue/multi-word-component-names': 'off',
      'vue/block-lang': ['error', { script: { lang: 'ts' } }],
      'vue/component-api-style': ['error', ['script-setup']],
      'vue/define-emits-declaration': ['error', 'type-based'],
      'vue/define-props-declaration': ['error', 'type-based'],
      'vue/no-unused-refs': 'error',
      'vue/require-default-prop': 'off',
      // Định dạng template giao cho Prettier.
      'vue/max-attributes-per-line': 'off',
      'vue/singleline-html-element-content-newline': 'off',
      'vue/multiline-html-element-content-newline': 'off',
      'vue/html-self-closing': 'off',
      'vue/html-indent': 'off',
      'vue/html-closing-bracket-newline': 'off',
    },
  },
  {
    // Script trong component / store không viết mã màu (style trong .vue do stylelint kiểm).
    files: [
      'apps/**/*.ts',
      'apps/**/*.vue',
      'libs/chat-ui/**/*.ts',
      'libs/chat-ui/**/*.vue',
      'libs/chat-core/**/*.ts',
      'libs/chat-feature/**/*.ts',
      'libs/chat-feature/**/*.vue',
    ],
    ignores: ['**/*.spec.ts'],
    rules: {
      'no-restricted-syntax': [
        'error',
        {
          selector: 'TemplateElement[value.raw=/#[0-9a-fA-F]{3}([0-9a-fA-F]{3})?[^0-9a-fA-F]|rgba?[(]/]',
          message: 'Không viết mã màu trong component — dùng var(--pt-*) từ libs/design-tokens.',
        },
      ],
    },
  },
  {
    files: ['libs/chat-ui/**/*.ts', 'libs/chat-ui/**/*.vue'],
    rules: restrict(
      ['@phongtot/chat-core', '@phongtot/chat-core/*', '@phongtot/api-client', '@phongtot/pt-bridge', '**/chat-core/**', '**/apps/**'],
      'chat-ui (type:ui) là presentational: chỉ được import design-tokens, không import chat-core/api/bridge.',
    ),
  },
  {
    files: ['libs/chat-core/**/*.ts'],
    rules: restrict(
      ['@phongtot/chat-ui', '@phongtot/chat-ui/*', '**/chat-ui/**', '**/apps/**', '*.vue', '**/*.vue'],
      'chat-core (type:data) không được import chat-ui (type:ui), component .vue hoặc code của app.',
    ),
  },
  {
    files: ['libs/chat-feature/**/*.ts', 'libs/chat-feature/**/*.vue'],
    rules: restrict(['**/apps/**'], 'chat-feature (type:feature) không import code của app; gọi API qua chat-core.'),
  },
  {
    files: ['libs/design-tokens/**/*.ts'],
    rules: restrict(['@phongtot/*', '**/apps/**'], 'design-tokens (type:tokens) không phụ thuộc lib nào.'),
  },
  {
    files: ['apps/chat-web/**/*.ts', 'apps/chat-web/**/*.vue'],
    rules: restrict(['**/apps/admin/**', '**/admin/src/**'], 'chat-web không được import scope:admin.'),
  },
  {
    files: ['apps/admin/**/*.ts', 'apps/admin/**/*.vue'],
    rules: restrict(
      ['**/apps/chat-web/**', '**/chat-web/src/**'],
      'admin không import trực tiếp code của chat-web; dùng chat-core/chat-ui.',
    ),
  },
  {
    files: ['**/*.spec.ts'],
    rules: {
      '@typescript-eslint/no-non-null-assertion': 'off',
    },
  },
  {
    files: ['*.ts', '*.js', '*.mjs', 'scripts/**'],
    languageOptions: { globals: { process: 'readonly', console: 'readonly' } },
    rules: { 'no-console': 'off', '@typescript-eslint/no-require-imports': 'off' },
  },
);
