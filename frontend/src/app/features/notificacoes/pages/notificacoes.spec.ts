import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ConfirmationService, MessageService } from 'primeng/api';
import { Notificacoes } from './notificacoes';

/**
 * Regressão da tabela de Notificações: o e-mail quebrava no meio da
 * palavra ("dlq.teste@exa" / "mple.com") e "Enviado em" quebrava data e
 * hora em duas linhas. A correção é de CSS (larguras por coluna +
 * quebra só em pontos naturais + nowrap nas datas), que o jsdom não
 * mede — o que este teste trava é o conteúdo que o CSS protege: o e-mail
 * chega inteiro numa única célula e a data+hora num único texto, sem
 * quebra forçada no template.
 */
describe('Notificacoes (tabela)', () => {
  function configurar() {
    TestBed.configureTestingModule({
      imports: [Notificacoes],
      providers: [provideHttpClientTesting(), MessageService, ConfirmationService],
    });
    const fixture = TestBed.createComponent(Notificacoes);
    const http = TestBed.inject(HttpTestingController);
    return { fixture, http, componente: fixture.componentInstance };
  }

  it('e-mail inteiro numa célula e data+hora num único texto', async () => {
    const { fixture, http } = configurar();
    const pagina = {
      itens: [
        {
          id: 1,
          usuarioId: 2,
          nomeUsuario: 'Aniversariante da Demonstração',
          emailUsuario: 'aniversariante.seed@example.com',
          ano: 2026,
          status: 'Enviado',
          tentativas: 1,
          dataEnvioUtc: '2026-12-04T14:10:00Z',
          erro: null,
        },
        {
          id: 2,
          usuarioId: 3,
          nomeUsuario: 'DLQ Teste',
          emailUsuario: 'dlq.teste@example.com',
          ano: 2026,
          status: 'Falha',
          tentativas: 2,
          dataEnvioUtc: '2026-12-04T14:10:00Z',
          erro: 'Falha SMTP simulada.',
        },
      ],
      pagina: 1,
      tamanhoPagina: 20,
      totalDeItens: 2,
      totalDePaginas: 1,
    };
    // 1ª carga: constructor → carregar(1).
    http.expectOne((r) => r.url === '/api/v1/notificacoes').flush(pagina);
    await fixture.whenStable();
    fixture.detectChanges();
    // 2ª carga: o p-table dispara onLazyLoad ao montar e recarrega a página.
    http.expectOne((r) => r.url === '/api/v1/notificacoes').flush(pagina);
    await fixture.whenStable();
    fixture.detectChanges();

    const celulas = [...fixture.nativeElement.querySelectorAll('td[data-label="E-mail"]')].map((el: Element) =>
      el.textContent?.trim(),
    );
    expect(celulas).toEqual(['aniversariante.seed@example.com', 'dlq.teste@example.com']);

    const enviadoEm = [...fixture.nativeElement.querySelectorAll('td[data-label="Enviado em (UTC)"]')].map((el: Element) =>
      el.textContent?.trim(),
    );
    expect(enviadoEm).toEqual(['04/12/2026 14:10', '04/12/2026 14:10']);

    // Ações: só a linha Falha tem botão; a linha Enviado fica sem botão,
    // mas a célula existe (a coluna não some).
    const acoes = fixture.nativeElement.querySelectorAll('td[data-label="Ações"]');
    expect(acoes.length).toBe(2);
    expect(acoes[0].querySelector('button')).toBeNull();
    expect(acoes[1].querySelector('button')).not.toBeNull();

    http.verify();
  });
});
