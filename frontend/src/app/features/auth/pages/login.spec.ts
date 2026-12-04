import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { provideRouter, Router } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { Login } from './login';

describe('Login (tela)', () => {
  let http: HttpTestingController;
  let autenticacao: AuthService;
  let roteador: Router;
  let fixture: ReturnType<typeof criarComponente>['fixture'];
  let componente: Login;

  function criarComponente() {
    const fixtureLocal = TestBed.createComponent(Login);
    return { fixture: fixtureLocal, componente: fixtureLocal.componentInstance as Login };
  }

  beforeEach(() => {
    sessionStorage.clear();
    TestBed.configureTestingModule({
      imports: [Login],
      providers: [provideRouter([{ path: 'usuarios', redirectTo: 'usuarios' }]), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    autenticacao = TestBed.inject(AuthService);
    roteador = TestBed.inject(Router);
    const criado = criarComponente();
    fixture = criado.fixture;
    componente = criado.componente;
  });

  afterEach(() => http.verify());

  it('formulário inválido NÃO envia requisição', () => {
    const enviar = vi.spyOn(roteador, 'navigateByUrl');

    componente.entrar();

    http.expectNone('/api/v1/auth/login');
    expect(enviar).not.toHaveBeenCalled();
  });

  it('credenciais válidas armazenam a sessão e navegam ao destino', () => {
    vi.spyOn(roteador, 'navigateByUrl');
    componente.formulario.setValue({ email: 'admin@exemplo.local', senha: 'senha' });

    componente.entrar();

    const requisicao = http.expectOne('/api/v1/auth/login');
    expect(requisicao.request.body).toEqual({ email: 'admin@exemplo.local', senha: 'senha' });
    requisicao.flush({ token: 'jwt-123', expiraEmUtc: '2026-12-04T12:00:00Z' });

    expect(autenticacao.token()).toBe('jwt-123');
    expect(roteador.navigateByUrl).toHaveBeenCalledWith('/usuarios');
  });

  it('401 marca credenciais inválidas (mensagem genérica) e não navega', () => {
    const enviar = vi.spyOn(roteador, 'navigateByUrl');
    componente.formulario.setValue({ email: 'admin@exemplo.local', senha: 'errada' });

    componente.entrar();

    const requisicao = http.expectOne('/api/v1/auth/login');
    requisicao.flush({ title: 'Credenciais inválidas.' }, { status: 401, statusText: 'Unauthorized' });

    expect(componente.credenciaisInvalidas()).toBe(true);
    expect(enviar).not.toHaveBeenCalled();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.aviso')?.textContent).toContain('E-mail ou senha inválidos.');
  });

  it('campos obrigatórios exibem mensagem junto ao campo', () => {
    componente.formulario.markAllAsTouched();
    fixture.detectChanges();

    const erros = fixture.nativeElement.querySelectorAll('.erro');
    expect(erros.length).toBe(2);
  });
});
