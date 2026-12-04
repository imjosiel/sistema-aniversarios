import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';
import { AuthService } from './auth.service';

/**
 * Anexa o token JWT e trata 401 CENTRALIZADO: limpa a sessão e volta ao login
 * (preservando returnUrl). O próprio /auth/login NÃO dispara redirecionamento —
 * a tela de login mostra a mensagem de credenciais inválidas.
 */
export const tokenInterceptor: HttpInterceptorFn = (requisicao, proximo) => {
  const autenticacao = inject(AuthService);
  const roteador = inject(Router);

  const token = autenticacao.token();
  // Mesmo ID de correlação durante a aba, propagado no header e no evento RabbitMQ.
  const correlacao = sessionStorage.getItem('aniversarios.correlacao') ?? crypto.randomUUID();
  sessionStorage.setItem('aniversarios.correlacao', correlacao);

  const autenticada = token
    ? requisicao.clone({
        setHeaders: { Authorization: `Bearer ${token}`, 'X-Correlation-Id': correlacao },
      })
    : requisicao.clone({ setHeaders: { 'X-Correlation-Id': correlacao } });

  return proximo(autenticada).pipe(
    catchError((erro: HttpErrorResponse | { status?: number }) => {
      if (erro.status === 401 && !requisicao.url.includes('/auth/login')) {
        autenticacao.sair();
        void roteador.navigate(['/login'], { queryParams: { returnUrl: roteador.url } });
      }
      return throwError(() => erro);
    }),
  );
};
