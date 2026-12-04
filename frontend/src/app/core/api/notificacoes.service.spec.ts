import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { NotificacoesService } from './notificacoes';

describe('NotificacoesService (contrato HTTP)', () => {
  let service: NotificacoesService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(NotificacoesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reprocessar POST no endpoint da notificação com status 202', () => {
    let resposta: unknown;
    service.reprocessar(42).subscribe(r => (resposta = r));

    const requisicao = http.expectOne('/api/v1/notificacoes/42/reprocessar');
    expect(requisicao.request.method).toBe('POST');
    requisicao.flush({ notificacaoId: 42, mensagemId: 'abc', reprocessadoEmUtc: '2026-12-04T12:00:00Z' });

    expect(resposta).toBeTruthy();
  });

  it('listar repassa filtros de status e data na query string', () => {
    service.listar({ pagina: 2, tamanhoPagina: 10, status: 'Falha', dataInicio: '2026-12-01' }).subscribe();

    const requisicao = http.expectOne(r =>
      r.url === '/api/v1/notificacoes'
      && r.params.get('pagina') === '2'
      && r.params.get('status') === 'Falha'
      && r.params.get('dataInicio') === '2026-12-01');
    requisicao.flush({ itens: [], pagina: 2, tamanhoPagina: 10, totalDeItens: 0, totalDePaginas: 0 });
  });
});
