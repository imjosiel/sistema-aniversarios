import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable } from 'rxjs';

/** Resposta de POST /api/v1/auth/login (diferencial JWT §9.2). */
export interface LoginResponse {
  token: string;
  expiraEmUtc: string;
}

/** Token vive em sessionStorage: expira com a ABA (não persiste como localStorage). */
const CHAVE_TOKEN = 'aniversarios.token';

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly _token = signal<string | null>(sessionStorage.getItem(CHAVE_TOKEN));

  /** Estado reativo para o shell (botão Sair) e o guard. */
  readonly autenticado = computed(() => this._token() !== null);

  login(email: string, senha: string): Observable<LoginResponse> {
    return this.http.post<LoginResponse>('/api/v1/auth/login', { email, senha });
  }

  registrarSessao(resposta: LoginResponse): void {
    sessionStorage.setItem(CHAVE_TOKEN, resposta.token);
    this._token.set(resposta.token);
  }

  token(): string | null {
    return this._token();
  }

  sair(): void {
    sessionStorage.removeItem(CHAVE_TOKEN);
    this._token.set(null);
  }
}
