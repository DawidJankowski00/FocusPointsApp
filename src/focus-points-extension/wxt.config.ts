import { defineConfig } from 'wxt';

export default defineConfig({
  modules: ['@wxt-dev/module-react'],
  manifest: {
    name: 'FocusPoints',
    description: 'Zdobywaj punkty za zadania i wymieniaj je na czas w rozpraszających stronach.',
    permissions: ['storage', 'alarms', 'declarativeNetRequest', 'tabs'],
    // Wymagane do przekierowań declarativeNetRequest dowolnej domeny i do wywołań API.
    host_permissions: ['<all_urls>'],
    web_accessible_resources: [{ resources: ['blocked.html'], matches: ['<all_urls>'] }],
    options_ui: { page: 'dashboard.html', open_in_tab: true },
    // Klucz publiczny daje stałe ID rozszerzenia (scripts/generate-extension-key.mjs).
    key: 'MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEAy5aTwRsZ5H1BXj/1XWXGk8lYb5ysqmowcvunAPOD/iVK8ajdxRLXAZD2qtACQAt8MMG7pJ1MH8r5TePnuL2h5Z2vct8JEym8wg8nxn57uKFCmMVexdJ5t254bW+cOlO3GeGRKZiNYvsly7zOy9B7rIqDfzOvHWiOgKbIgYrU5pRan7G/ZngpY1NhiQrmbzmi49l7DlJwvqHpiTu/gIwfyk2WVpMSTvqzMbLUQdg1rvxvXG4DxL4CbQ9iHoW/13f6CdU5Un+Ew0IxFFpY1lLaKyY87Y153fP3t7ILBgshSNj198+ofV8JWIMchXNQJKj7HGoBSHagrV0JExeiun7XBwIDAQAB',
    minimum_chrome_version: '116',
  },
});
