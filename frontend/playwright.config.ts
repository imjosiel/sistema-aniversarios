import { defineConfig, devices } from '@playwright/test';

/**
 * E2E de frontend (diferencial §9.2 do desafio): cobre o fluxo completo
 * login → criar usuário aniversariante do dia → "Executar rotina agora" →
 * status "Enviado" + e-mail no Mailpit.
 *
 * URLs por ambiente (defaults = `docker compose up` local):
 * - E2E_BASE_URL: onde o frontend está servido (ng serve, com proxy /api).
 * - E2E_MAILPIT_URL: API do Mailpit, usada para confirmar a entrega.
 *
 * No CI o job `e2e` sobe o stack com o Compose e o `webServer` abaixo
 * serve o frontend; localmente, `reuseExistingServer` reaproveita o
 * `ng serve` já rodando (ou sobe um novo, se não houver).
 */
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:4200';

export default defineConfig({
  testDir: './e2e',
  // A rotina é assíncrona (Outbox → RabbitMQ → consumer → SMTP): o teste
  // espera o status mudar na tabela e o e-mail aparecer no Mailpit.
  timeout: 180_000,
  expect: {
    timeout: 10_000,
  },
  fullyParallel: false,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  workers: 1,
  reporter: process.env.CI
    ? [['github'], ['html', { open: 'never' }]]
    : 'list',
  use: {
    baseURL,
    trace: 'on-first-retry',
    screenshot: 'only-on-failure',
  },
  projects: [
    {
      name: 'chromium',
      use: { ...devices['Desktop Chrome'] },
    },
  ],
  webServer: {
    command: 'npm start',
    url: baseURL,
    reuseExistingServer: !process.env.CI,
    timeout: 120_000,
  },
});
