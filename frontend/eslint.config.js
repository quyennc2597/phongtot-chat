// @ts-check
// ESLint flat config — angular-eslint + typescript-eslint strict.
// Workspace dùng Angular CLI (không Nx) → ranh giới thư viện thay @nx/enforce-module-boundaries bằng
// `no-restricted-imports` theo thư mục (xem ADR trong docs/handoff/20261119-frontend-angular.md):
//   type:ui (chat-ui)        → chỉ được import design-tokens (type:tokens), không chat-core/api-client/pt-bridge.
//   type:data (chat-core)    → không import chat-ui, không import app.
//   type:tokens/util         → không import lib nào khác.
//   scope:chat-web           → không import scope:admin (apps/admin).
const eslint = require('@eslint/js');
const tseslint = require('typescript-eslint');
const angular = require('angular-eslint');

/** @param {string[]} groups @param {string} message */
const restrict = (groups, message) => ({
  'no-restricted-imports': ['error', { patterns: [{ group: groups, message }] }],
});

module.exports = tseslint.config(
  {
    ignores: ['dist/**', 'node_modules/**', 'coverage/**', '.angular/**', 'libs/api-client/**', 'libs/pt-bridge/**'],
  },
  {
    files: ['**/*.ts'],
    extends: [
      eslint.configs.recommended,
      ...tseslint.configs.strict,
      ...tseslint.configs.stylistic,
      ...angular.configs.tsRecommended,
    ],
    processor: angular.processInlineTemplates,
    rules: {
      '@angular-eslint/prefer-on-push-component-change-detection': 'error',
      '@angular-eslint/prefer-standalone': 'error',
      // Quy ước PROMPT 2A.2: *.page.ts (container theo route) → hậu tố Page; modal → Dialog.
      '@angular-eslint/component-class-suffix': ['error', { suffixes: ['Component', 'Page', 'Dialog'] }],
      '@angular-eslint/component-selector': ['error', { type: 'element', prefix: 'pt', style: 'kebab-case' }],
      '@angular-eslint/directive-selector': ['error', { type: 'attribute', prefix: 'pt', style: 'camelCase' }],
      '@typescript-eslint/no-explicit-any': 'error',
      '@typescript-eslint/no-non-null-assertion': 'error',
      '@typescript-eslint/consistent-type-imports': ['error', { fixStyle: 'inline-type-imports' }],
      'no-console': ['error', { allow: ['warn', 'error'] }],
      eqeqeq: ['error', 'always'],
    },
  },
  {
    // Style inline trong component không qua stylelint → chặn mã màu hex/rgb trong template literal (trừ design-tokens).
    files: ['apps/**/*.ts', 'libs/chat-ui/**/*.ts', 'libs/chat-core/**/*.ts'],
    ignores: ['**/*.spec.ts'],
    rules: {
      'no-restricted-syntax': [
        'error',
        {
          // esquery: không dùng \b / \( (dễ hỏng khi escape trong chuỗi JS) — [^0-9a-fA-F] và [(] tương đương.
          selector: 'TemplateElement[value.raw=/#[0-9a-fA-F]{3}([0-9a-fA-F]{3})?[^0-9a-fA-F]|rgba?[(]/]',
          message: 'Không viết mã màu trong component — dùng var(--pt-*) từ libs/design-tokens.',
        },
      ],
    },
  },
  {
    files: ['libs/chat-ui/**/*.ts'],
    rules: restrict(
      ['@phongtot/chat-core', '@phongtot/chat-core/*', '@phongtot/api-client', '@phongtot/pt-bridge', '**/chat-core/**', '**/apps/**', '@angular/common/http'],
      'chat-ui (type:ui) là presentational: chỉ được import design-tokens, không import chat-core/api/bridge/HttpClient.',
    ),
  },
  {
    files: ['libs/chat-core/**/*.ts'],
    rules: restrict(
      ['@phongtot/chat-ui', '@phongtot/chat-ui/*', '**/chat-ui/**', '**/apps/**'],
      'chat-core (type:data) không được import chat-ui (type:ui) hoặc code của app.',
    ),
  },
  {
    // type:feature — khung chat dùng chung: ghép chat-core (store) + chat-ui (hiển thị); không phụ thuộc app.
    files: ['libs/chat-feature/**/*.ts'],
    rules: restrict(['**/apps/**', '@angular/common/http'], 'chat-feature (type:feature) không import code của app hay HttpClient; gọi API qua chat-core.'),
  },
  {
    files: ['libs/design-tokens/**/*.ts'],
    rules: restrict(['@phongtot/*', '**/apps/**'], 'design-tokens (type:tokens) không phụ thuộc lib nào.'),
  },
  {
    files: ['apps/chat-web/**/*.ts'],
    rules: restrict(['**/apps/admin/**', '**/admin/src/**'], 'chat-web không được import scope:admin.'),
  },
  {
    files: ['apps/admin/**/*.ts'],
    rules: restrict(['**/apps/chat-web/**', '**/chat-web/src/**'], 'admin không import trực tiếp code của chat-web; dùng chat-core/chat-ui.'),
  },
  {
    files: ['**/*.spec.ts'],
    rules: {
      '@typescript-eslint/no-non-null-assertion': 'off',
    },
  },
  {
    files: ['**/*.html'],
    extends: [...angular.configs.templateRecommended, ...angular.configs.templateAccessibility],
    rules: {
      '@angular-eslint/template/prefer-control-flow': 'error',
      '@angular-eslint/template/button-has-type': 'error',
    },
  },
);
