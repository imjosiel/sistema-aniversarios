import { expect, test, type APIRequestContext } from '@playwright/test';

/**
 * Fluxo completo do desafio (§9.2 — E2E de frontend): login → criar usuário
 * aniversariante do dia → "Executar rotina agora" → status "Enviado" e
 * e-mail no Mailpit.
 *
 * O usuário nasce no MESMO dia/mês de hoje, mas 30 anos atrás: a rotina casa
 * por dia/mês (RN-06) e a idade mínima de 16 anos (RN-11) continua valendo —
 * um usuário nascido hoje seria recusado pelo formulário e pela API.
 * O "hoje" é o de America/Sao_Paulo, o mesmo fuso da rotina: o relógio do
 * runner de CI é UTC e, perto da meia-noite, os dois dias divergem.
 *
 * O e-mail é único por execução (timestamp), então o teste não depende do
 * estado do banco nem da caixa do Mailpit — roda de novo sem limpar nada.
 */

const URL_MAILPIT = process.env.E2E_MAILPIT_URL ?? 'http://localhost:8025';
const ADMIN_EMAIL = process.env.E2E_ADMIN_EMAIL ?? 'admin@exemplo.local';
const ADMIN_SENHA = process.env.E2E_ADMIN_SENHA ?? 'senha_admin_local';

/** Dia/mês/ano de hoje em America/Sao_Paulo. */
function hojeSaoPaulo(): { dia: number; mes: number; ano: number } {
  const partes = new Intl.DateTimeFormat('pt-BR', {
    timeZone: 'America/Sao_Paulo',
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  }).formatToParts(new Date());
  const valor = (tipo: string) =>
    Number(partes.find((p) => p.type === tipo)?.value);
  return { dia: valor('day'), mes: valor('month'), ano: valor('year') };
}

/**
 * Data de nascimento do aniversariante: mesmo dia/mês de hoje, 30 anos atrás.
 * 29/02 vira 28/02 quando o ano-alvo não é bissexto (mesma regra da RN-06).
 */
function dataNascimentoAniversariante(): Date {
  const hoje = hojeSaoPaulo();
  const ano = hoje.ano - 30;
  const dia = hoje.dia === 29 && hoje.mes === 2 && ano % 4 !== 0 ? 28 : hoje.dia;
  return new Date(ano, hoje.mes - 1, dia);
}

/** Date → "dd/mm/aaaa", o formato que o p-datepicker aceita digitado. */
function formatarDataBr(data: Date): string {
  const dia = String(data.getDate()).padStart(2, '0');
  const mes = String(data.getMonth() + 1).padStart(2, '0');
  return `${dia}/${mes}/${data.getFullYear()}`;
}

interface MensagemMailpit {
  Subject: string;
  To?: { Name: string; Address: string }[];
}

/** Espera o e-mail chegar no Mailpit (a entrega é assíncrona). */
async function aguardarEmailNoMailpit(
  request: APIRequestContext,
  email: string,
): Promise<string> {
  let assunto = '';
  await expect
    .poll(
      async () => {
        const resposta = await request.get(`${URL_MAILPIT}/api/v1/messages`);
        if (!resposta.ok()) return '';
        const corpo = (await resposta.json()) as {
          messages?: MensagemMailpit[];
        };
        const achada = (corpo.messages ?? []).find((m) =>
          (m.To ?? []).some((d) => d.Address === email),
        );
        assunto = achada?.Subject ?? '';
        return assunto;
      },
      { timeout: 120_000, intervals: [5_000] },
    )
    .toContain('Feliz aniversário');
  return assunto;
}

test('fluxo completo: login, aniversariante do dia, rotina e e-mail', async ({
  page,
}) => {
  const email = `e2e${Date.now()}@exemplo.local`;
  const nome = 'Aniversariante';
  const sobrenome = 'E2E';
  const nascimento = formatarDataBr(dataNascimentoAniversariante());

  // 1. Login com o admin demo.
  await page.goto('/login');
  await page.locator('#email').fill(ADMIN_EMAIL);
  await page.locator('#senha').fill(ADMIN_SENHA);
  await page.getByRole('button', { name: 'Entrar' }).click();
  await expect(page).toHaveURL(/\/usuarios$/);

  // 2. Criar o usuário aniversariante do dia (etapa 1: dados pessoais).
  await page.getByRole('link', { name: 'Novo usuário' }).click();
  await expect(page).toHaveURL(/\/usuarios\/novo$/);
  await page.locator('#nome').fill(nome);
  await page.locator('#sobrenome').fill(sobrenome);
  await page.locator('#email').fill(email);
  await page.locator('#genero').click();
  await page.getByRole('option', { name: 'Feminino' }).click();
  // O datepicker do PrimeNG só confirma a data digitada quando cada tecla
  // gera keydown + input (onUserInput ignora o evento se não houve keydown):
  // fill() dispara só o input, o modelo fica nulo e o blur apaga o texto —
  // foi assim que o CI travou com o "Avançar" desabilitado. Por isso a data
  // é digitada tecla a tecla; o Tab fecha o calendário e o botão precisa
  // estar habilitado antes do clique.
  await page.locator('#nascimento input').click();
  await page.locator('#nascimento input').pressSequentially(nascimento);
  await page.locator('#nascimento input').press('Tab');
  await expect(
    page.getByRole('button', { name: 'Avançar' }),
  ).toBeEnabled();
  await page.getByRole('button', { name: 'Avançar' }).click();

  // Etapa 2: endereço. O CEP consulta o ViaCEP e preenche o resto; se o
  // serviço estiver fora, o cadastro permite preencher manualmente (502 →
  // fallback) — o teste cobre os dois caminhos.
  await page.locator('#cep').fill('01001000');
  await page.locator('#logradouro').click();
  try {
    await expect(page.locator('#logradouro')).not.toHaveValue('', {
      timeout: 15_000,
    });
  } catch {
    await page.locator('#logradouro').fill('Praça da Sé');
    await page.locator('#bairro').fill('Sé');
    await page.locator('#cidade').fill('São Paulo');
    await page.locator('#uf').fill('SP');
  }
  await page.locator('#numero').fill('100');
  await page.getByRole('button', { name: 'Salvar' }).click();
  await page.getByRole('button', { name: 'Confirmar e salvar' }).click();
  await expect(page.getByText('Usuário criado')).toBeVisible();
  await expect(page).toHaveURL(/\/usuarios$/);

  // 3. Disparar a rotina na tela de notificações.
  await page.goto('/notificacoes');
  await page.getByRole('button', { name: 'Executar rotina agora' }).click();
  await page.getByRole('button', { name: 'Executar', exact: true }).click();
  await expect(page.getByText('Rotina executada')).toBeVisible();

  // 4. A notificação do usuário criado fica "Enviado". A tabela não se
  // atualiza sozinha: o teste recarrega até o status mudar (a rotina é
  // assíncrona — Outbox → RabbitMQ → consumer → SMTP).
  await expect
    .poll(
      async () => {
        await page.getByRole('button', { name: 'Recarregar' }).click();
        const linha = page.locator('tbody tr', { hasText: email });
        if ((await linha.count()) === 0) return 'sem linha';
        return (await linha.first().locator('td').nth(3).innerText()).trim();
      },
      { timeout: 120_000, intervals: [5_000] },
    )
    .toBe('Enviado');

  // 5. O e-mail chegou no Mailpit, com o assunto de aniversário.
  const assunto = await aguardarEmailNoMailpit(page.request, email);
  expect(assunto).toContain(nome);
});
