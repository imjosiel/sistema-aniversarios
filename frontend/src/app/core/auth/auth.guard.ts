import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Bloqueia rotas protegidas sem sessão; guarda o destino em returnUrl. */
export const authGuard: CanActivateFn = (_rota, estado) => {
  const autenticacao = inject(AuthService);
  const roteador = inject(Router);

  if (autenticacao.autenticado()) return true;

  return roteador.createUrlTree(['/login'], { queryParams: { returnUrl: estado.url } });
};
