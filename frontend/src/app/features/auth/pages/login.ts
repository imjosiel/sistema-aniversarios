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
    .cartao {
      max-width: 24rem;
      margin: 3rem auto 0;
      padding: 2rem;
      border: 1px solid var(--p-surface-200, #e2e8f0);
      border-radius: 0.75rem;
      display: grid;
      gap: 1rem;
    }
    .campo { display: grid; gap: 0.25rem; }
    .erro { color: #b91c1c; font-size: 0.875rem; }
    .aviso { color: #b91c1c; }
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
