import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AuthService, LoginResponse } from './auth.service';

describe('AuthService (sessão JWT)', () => {
  let service: AuthService;
  let http: HttpTestingController;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AuthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('login envia credenciais ao endpoint correto', () => {
    let resposta: unknown;
    service.login('admin@exemplo.local', 'senha').subscribe((r: LoginResponse) => (resposta = r));

    const requisicao = http.expectOne('/api/v1/auth/login');
    expect(requisicao.request.method).toBe('POST');
    expect(requisicao.request.body).toEqual({ email: 'admin@exemplo.local', senha: 'senha' });
    requisicao.flush({ token: 'abc', expiraEmUtc: '2026-12-04T12:00:00Z' });
    expect(resposta).toBeTruthy();
  });

  it('registrarSessao guarda o token e ativa o estado autenticado', () => {
    expect(service.autenticado()).toBe(false);

    service.registrarSessao({ token: 'abc', expiraEmUtc: '2026-12-04T12:00:00Z' });

    expect(service.token()).toBe('abc');
    expect(service.autenticado()).toBe(true);
    expect(sessionStorage.getItem('aniversarios.token')).toBe('abc');
  });

  it('sair remove o token da sessão e do estado', () => {
    service.registrarSessao({ token: 'abc', expiraEmUtc: '2026-12-04T12:00:00Z' });

    service.sair();

    expect(service.token()).toBeNull();
    expect(service.autenticado()).toBe(false);
    expect(sessionStorage.getItem('aniversarios.token')).toBeNull();
  });
});
