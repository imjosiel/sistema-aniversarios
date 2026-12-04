import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { Paginacao } from './usuarios';

export interface Notificacao {
  id: number;
  usuarioId: number;
  nomeUsuario: string;
  emailUsuario: string;
  ano: number;
  status: 'Pendente' | 'Enviado' | 'Falha';
  tentativas: number;
  dataEnvioUtc: string | null;
  erro: string | null;
}

export interface FiltrosNotificacoes {
  pagina: number;
  tamanhoPagina: number;
  status?: string;
  /** "yyyy-MM-dd" — dia UTC do envio. */
  dataInicio?: string;
  dataFim?: string;
}

export interface RotinaExecutada {
  dataReferencia: string;
  totalAniversariantes: number;
  novasNotificacoes: number;
  jaProcessadas: number;
}

/** Resposta do reprocessamento da DLQ (novo evento na Outbox). */
export interface ReprocessarResponse {
  notificacaoId: number;
  mensagemId: string;
  reprocessadoEmUtc: string;
}

@Injectable({ providedIn: 'root' })
export class NotificacoesService {
  private readonly http = inject(HttpClient);

  listar(filtros: FiltrosNotificacoes): Observable<Paginacao<Notificacao>> {
    let params = new HttpParams()
      .set('pagina', filtros.pagina)
      .set('tamanhoPagina', filtros.tamanhoPagina);
    if (filtros.status) params = params.set('status', filtros.status);
    if (filtros.dataInicio) params = params.set('dataInicio', filtros.dataInicio);
    if (filtros.dataFim) params = params.set('dataFim', filtros.dataFim);
    return this.http.get<Paginacao<Notificacao>>('/api/v1/notificacoes', { params });
  }

  /** POST /api/v1/rotinas/aniversariantes/execucoes — 202 com contagens (padrão: hoje SP). */
  executarRotina(): Observable<RotinaExecutada> {
    return this.http.post<RotinaExecutada>('/api/v1/rotinas/aniversariantes/execucoes', {});
  }

  /** POST /api/v1/notificacoes/{id}/reprocessar — 202 com o id da nova mensagem. */
  reprocessar(id: number): Observable<ReprocessarResponse> {
    return this.http.post<ReprocessarResponse>(`/api/v1/notificacoes/${id}/reprocessar`, null);
  }
}
