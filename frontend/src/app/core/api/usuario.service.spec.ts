import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { UsuarioService } from './usuarios';

describe('UsuarioService (contratos HTTP)', () => {
  let service: UsuarioService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClientTesting()],
    });
    service = TestBed.inject(UsuarioService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('listar repassa paginação e filtros na query string', () => {
    const paginado = { itens: [], pagina: 2, tamanhoPagina: 10, totalDeItens: 0, totalDePaginas: 0 };
    let resposta: unknown;
    service
      .listar({ pagina: 2, tamanhoPagina: 10, nome: 'Maria', genero: 'Feminino', mesAniversario: 2 })
      .subscribe(r => (resposta = r));

    const requisicao = http.expectOne(r =>
      r.url === '/api/v1/usuarios'
      && r.params.get('pagina') === '2'
      && r.params.get('tamanhoPagina') === '10'
      && r.params.get('nome') === 'Maria'
      && r.params.get('genero') === 'Feminino'
      && r.params.get('mesAniversario') === '2',
    );
    requisicao.flush(paginado);
    expect(resposta).toEqual(paginado);
  });

  it('criar envia dataNascimento em yyyy-MM-dd local (sem deslocamento de fuso)', () => {
    let resposta: unknown;
    service
      .criar({
        nome: 'Maria', sobrenome: 'Silva', email: 'm@e.com', genero: 'Feminino',
        dataNascimento: '1990-02-28',
        enderecos: [{ cep: '01001000', logradouro: 'Praça da Sé', numero: '100', complemento: null, bairro: 'Sé', cidade: 'São Paulo', uf: 'SP', principal: true }],
      })
      .subscribe(r => (resposta = r));

    const requisicao = http.expectOne('/api/v1/usuarios');
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body.dataNascimento).toBe('1990-02-28');
    requisicao.flush({ id: 1 });
    expect(resposta).toBeTruthy();
  });

  it('troca de principal usa PATCH no endpoint atômico', () => {
    let concluido = false;
    service.definirPrincipal(7, 42).subscribe(() => (concluido = true));

    const requisicao = http.expectOne('/api/v1/usuarios/7/enderecos/42/principal');
    expect(requisicao.request.method).toBe('PATCH');
    requisicao.flush({});
    expect(concluido).toBe(true);
  });
});
