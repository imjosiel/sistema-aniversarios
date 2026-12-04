import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { ButtonModule } from 'primeng/button';
import { InputTextModule } from 'primeng/inputtext';
import { AuthService, LoginResponse } from '../../../core/auth/auth.service';

/**
 * Tela de login (diferencial JWT §9.2). Erro 401 mostra mensagem GENÉRICA
 * ("E-mail ou senha inválidos.") — o backend também não revela qual campo falhou.
 */
@Component({
  selector: 'app-login',
  imports: [ReactiveFormsModule, ButtonModule, InputTextModule],
  templateUrl: './login.html',
  styles: `
    .palco {
      min-block-size: 100dvh;
      display: grid;
      place-items: center;
      padding: 1.5rem;
      background:
        radial-gradient(circle at 18% 22%, color-mix(in srgb, var(--cor-acento) 18%, transparent), transparent 34%),
        radial-gradient(circle at 82% 78%, color-mix(in srgb, var(--cor-acento) 16%, transparent), transparent 38%),
        linear-gradient(145deg, var(--cor-escuro) 0%, var(--cor-profundo) 58%, var(--cor-musgo) 100%);
    }
    .cartao {
      inline-size: min(100%, 26rem);
      padding: 2.4rem 2.2rem;
      border-radius: 18px;
      background: color-mix(in srgb, var(--cor-claro) 94%, transparent);
      border: 1px solid rgba(255, 255, 255, 0.65);
      box-shadow: 0 24px 60px -20px rgba(5, 31, 32, 0.65);
      backdrop-filter: blur(10px);
      display: grid;
      gap: 1.25rem;
    }
    .marca { display: flex; align-items: center; gap: 0.6rem; color: var(--p-muted); font-weight: 600; font-size: 0.82rem; letter-spacing: 0.08em; text-transform: uppercase; }
    .marca i { color: var(--p-muted); font-size: 1.1rem; }
    h1 { font-size: 2rem; letter-spacing: -0.032em; }
    .descricao { color: var(--p-muted); }
    .campo { display: grid; gap: 0.35rem; margin-block-end: 1rem; }
    .campo label { font-weight: 600; font-size: 0.88rem; }
    .erro { color: var(--p-danger); font-size: 0.82rem; }
    .aviso { color: var(--p-muted); background: var(--cor-claro); border-radius: 8px; padding: 0.65rem 0.8rem; font-size: 0.88rem; }
    form p-button, form .p-button { inline-size: 100%; }
    @media (max-width: 560px) { .cartao { padding: 1.6rem 1.3rem; } }
  `,
})
export class Login {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly autenticacao = inject(AuthService);
  private readonly roteador = inject(Router);
  private readonly rota = inject(ActivatedRoute);

  readonly carregando = signal(false);
  readonly credenciaisInvalidas = signal(false);

  readonly formulario = this.fb.group({
    email: ['', [Validators.required, Validators.email]],
    senha: ['', Validators.required],
  });

  erroDe(campo: 'email' | 'senha'): string | null {
    const erros = this.formulario.controls[campo].errors;
    if (!erros) return null;
    return erros['required'] ? 'Campo obrigatório.' : 'E-mail inválido.';
  }

  entrar(): void {
    this.credenciaisInvalidas.set(false);
    if (this.formulario.invalid) {
      this.formulario.markAllAsTouched();
      return;
    }

    const { email, senha } = this.formulario.getRawValue();
    this.carregando.set(true);
    const destino = this.rota.snapshot.queryParamMap.get('returnUrl') ?? '/usuarios';

    this.autenticacao.login(email.trim(), senha).subscribe({
      next: (resposta: LoginResponse) => {
        this.autenticacao.registrarSessao(resposta);
        void this.roteador.navigateByUrl(destino);
      },
      error: (erro: { status?: number }) => {
        this.carregando.set(false);
        if (erro.status === 401) this.credenciaisInvalidas.set(true);
      },
    });
  }
}
