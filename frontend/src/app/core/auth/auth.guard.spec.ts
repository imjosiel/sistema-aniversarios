import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, provideRouter, RouterStateSnapshot } from '@angular/router';
import { authGuard } from './auth.guard';
import { AuthService } from './auth.service';

describe('authGuard', () => {
  let autenticacao: AuthService;

  const rota = {} as ActivatedRouteSnapshot;
  const estado = { url: '/usuarios' } as RouterStateSnapshot;

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
    autenticacao = TestBed.inject(AuthService);
  });

  it('sem sessão devolve UrlTree para /login com returnUrl', () => {
    const resultado = TestBed.runInInjectionContext(() => authGuard(rota, estado));

    expect(resultado).toBeInstanceOf(Object);
    expect(String(resultado)).toContain('/login');
    expect(String(resultado)).toContain('returnUrl');
  });

  it('com sessão permite o acesso', () => {
    autenticacao.registrarSessao({ token: 'jwt-123', expiraEmUtc: '2026-12-04T12:00:00Z' });

    expect(TestBed.runInInjectionContext(() => authGuard(rota, estado))).toBe(true);
  });
});
