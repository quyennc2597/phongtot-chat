// Conventional Commits — PROMPT mục 16.3. Ví dụ: feat(chat): gửi ảnh, fix(admin): lọc hội thoại
export default {
  extends: ['@commitlint/config-conventional'],
  rules: {
    'scope-enum': [
      1, // cảnh báo (không chặn) khi scope lạ
      'always',
      ['chat', 'admin', 'api', 'hub', 'db', 'files', 'push', 'auth', 'ui', 'core', 'tokens', 'bridge', 'mobile', 'ci', 'deploy', 'deps', 'docs', 'repo'],
    ],
    'subject-case': [0],
    'header-max-length': [2, 'always', 100],
  },
};
