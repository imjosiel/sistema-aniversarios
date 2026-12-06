# Frontend

This project was generated using [Angular CLI](https://github.com/angular/angular-cli) version 22.3.0.

## Development server

To start a local development server, run:

```bash
ng serve
```

Once the server is running, open your browser and navigate to `http://localhost:4200/`. The application will automatically reload whenever you modify any of the source files.

## Code scaffolding

Angular CLI includes powerful code scaffolding tools. To generate a new component, run:

```bash
ng generate component component-name
```

For a complete list of available schematics (such as `components`, `directives`, or `pipes`), run:

```bash
ng generate --help
```

## Building

To build the project run:

```bash
ng build
```

This will compile your project and store the build artifacts in the `dist/` directory. By default, the production build optimizes your application for performance and speed.

## Running unit tests

To execute unit tests with the [Vitest](https://vitest.dev/) test runner, use the following command:

```bash
ng test
```

## Running end-to-end tests

Os testes E2E usam [Playwright](https://playwright.dev/) e cobrem o fluxo
completo (login → criar usuário aniversariante do dia → "Executar rotina
agora" → "Enviado" + e-mail no Mailpit). Precisam do stack no ar
(`docker compose up -d` na raiz do repo); o `ng serve` é subido
automaticamente pelo `webServer` da configuração.

```bash
npm run test:e2e
```

Para depurar com a interface do Playwright:

```bash
npm run test:e2e:ui
```

URLs e credenciais podem ser sobrescritas por variáveis de ambiente:
`E2E_BASE_URL` (default `http://localhost:4200`),
`E2E_MAILPIT_URL` (default `http://localhost:8025`),
`E2E_ADMIN_EMAIL` / `E2E_ADMIN_SENHA` (defaults do `.env.example`).

## Additional Resources

For more information on using the Angular CLI, including detailed command references, visit the [Angular CLI Overview and Command Reference](https://angular.dev/tools/cli) page.
