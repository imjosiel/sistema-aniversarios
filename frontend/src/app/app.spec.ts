import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { providePrimeNG } from 'primeng/config';
import Aura from '@primeng/themes/aura';
import { ConfirmationService, MessageService } from 'primeng/api';
import { App } from './app';
import { AuthService } from './core/auth/auth.service';

describe('App (shell)', () => {
  let autenticacao: AuthService;

  beforeEach(async () => {
    sessionStorage.clear();
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [
        provideRouter([]),
        provideHttpClientTesting(),
        MessageService,
        ConfirmationService,
        providePrimeNG({ theme: { preset: Aura } }),
      ],
    }).compileComponents();
    autenticacao = TestBed.inject(AuthService);
  });

  it('SEM sessão esconde a navegação (rotas protegidas por guard)', () => {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const elemento = fixture.nativeElement as HTMLElement;

    expect(elemento.querySelector('nav.menu')).toBeNull();
  });

  it('COM sessão renderiza a navegação principal e o botão Sair', () => {
    autenticacao.registrarSessao({ token: 'jwt-123', expiraEmUtc: '2026-12-04T12:00:00Z' });
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    const elemento = fixture.nativeElement as HTMLElement;

    expect(elemento.querySelector('nav.menu')).toBeTruthy();
    expect(elemento.textContent).toContain('Usuários');
    expect(elemento.textContent).toContain('Notificações');
    expect(elemento.textContent).toContain('Sair');
  });
});
