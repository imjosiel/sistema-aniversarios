import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { MessageService } from 'primeng/api';
import { catchError, throwError } from 'rxjs';

/** Erro da API já convertido do Problem Details (RFC 9457) para o formato da UI. */
export interface ErroApi {
  status: number;
  titulo: string;
  /** Motivo legível (ex.: "Não é permitido remover o único endereço do usuário."). */
  detail?: string;
  /** Erros por campo em português (chaves = nome do campo na API). */
  errosPorCampo?: Record<string, string[]>;
}

export function parseErroApi(erro: HttpErrorResponse): ErroApi {
  const corpo = erro.error as { title?: string; detail?: string; errors?: Record<string, string[]> } | null;
  return {
    status: erro.status,
    titulo: corpo?.title ?? 'Erro inesperado.',
    detail: corpo?.detail,
    errosPorCampo: corpo?.errors,
  };
}

/**
 * Tratamento de erros CENTRALIZADO (desafio §4.4):
 * - 0 (sem conexão) e 5xx inesperados viram toast — a tela não precisa repetir isso;
 * - 400/404/409/422 são convertidos em ErroApi e DELEGADOS à tela, que mostra o erro
 *   junto ao campo ou confirmação específica (evita feedback duplicado);
 * - nunca expõe stack trace/SQL (o backend já garante isso no Problem Details).
 */
export const erroHttpInterceptor: HttpInterceptorFn = (requisicao, proximo) => {
  const mensagens = inject(MessageService);

  return proximo(requisicao).pipe(
    catchError((erro: HttpErrorResponse) => {
      if (erro.status === 0) {
        mensagens.add({
          severity: 'error',
          summary: 'Falha de comunicação',
          detail: 'Não foi possível falar com o servidor. Tente novamente.',
        });
      } else if (erro.status >= 500) {
        mensagens.add({
          severity: 'error',
          summary: 'Erro interno',
          detail: 'Ocorreu um erro inesperado. Tente novamente.',
        });
      }
      return throwError(() => parseErroApi(erro));
    }),
  );
};
