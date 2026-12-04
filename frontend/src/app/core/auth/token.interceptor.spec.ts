import { provideHttpClient, HttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from './auth.service';
import { tokenInterceptor } from './token.interceptor';

describe('tokenInterceptor (JWT)', () => {
  let http: HttpTestingController;
  let cliente: HttpClient;
  let autenticacao: AuthService;
  let roteador: Router;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter([]),
        // Mesma ordem do app.config: token → erros; aqui só o comportamento do token importa.
        provideHttpClient(withInterceptors([tokenInterceptor])),
        provideHttpClientTesting(),
      ],
    });
    http = TestBed.inject(HttpTestingController);
    cliente = TestBed.inject(HttpClient);
    autenticacao = TestBed.inject(AuthService);
    roteador = TestBed.inject(Router);
  });

  afterEach(() => http.verify());

  it('anexa Authorization: Bearer quando há sessão', () => {
    autenticacao.registrarSessao({ token: 'jwt-123', expiraEmUtc: '2026-12-04T12:00:00Z' });

    cliente.get('/api/v1/usuarios').subscribe();

    const requisicao = http.expectOne('/api/v1/usuarios');
    expect(requisicao.request.headers.get('Authorization')).toBe('Bearer jwt-123');
    expect(requisicao.request.headers.get('X-Correlation-Id')).toBeTruthy();
    requisicao.flush([]);
  });

  it('401 fora do login limpa a sessão e redireciona para /login', () => {
    vi.spyOn(roteador, 'navigate');
    autenticacao.registrarSessao({ token: 'jwt-123', expiraEmUtc: '2026-12-04T12:00:00Z' });

    cliente.get('/api/v1/usuarios').subscribe({ error: () => undefined });

    const requisicao = http.expectOne('/api/v1/usuarios');
    requisicao.flush({ title: 'Credenciais inválidas.' }, { status: 401, statusText: 'Unauthorized' });

    expect(autenticacao.token()).toBeNull();
    expect(roteador.navigate).toHaveBeenCalledWith(['/login'], expect.any(Object));
  });

  it('401 do PRÓPRIO login não dispara redirecionamento', () => {
    vi.spyOn(roteador, 'navigate');

    cliente.post('/api/v1/auth/login', {}).subscribe({ error: () => undefined });

    const requisicao = http.expectOne('/api/v1/auth/login');
    requisicao.flush({ title: 'Credenciais inválidas.' }, { status: 401, statusText: 'Unauthorized' });

    expect(roteador.navigate).not.toHaveBeenCalled();
  });
});
