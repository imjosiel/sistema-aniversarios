import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, of } from 'rxjs';
import { DadosCep } from './cep';

/**
 * Consulta de CEP pelo PROXY do backend (GET /api/v1/ceps/{cep}) — o frontend
 * NUNCA chama o ViaCEP diretamente (ADR-009/ADR-012).
 *
 * Anti-repetição de requisições ao digitar (desafio §4.3): cache local em memória
 * por CEP normalizado + debounce do input (o debounce entra com o formulário na
 * Fase 5). O backend também cacheia (30 min), então um "cache miss" local é barato.
 */
@Injectable({ providedIn: 'root' })
export class CepService {
  private readonly http = inject(HttpClient);
  private readonly cache = new Map<string, DadosCep>();

  consultar(cep: string): Observable<DadosCep> {
    const normalizado = cep.replace(/\D/g, '');
    const emCache = this.cache.get(normalizado);
    if (emCache) {
      return of(emCache);
    }

    return new Observable<DadosCep>((observador) => {
      const assinatura = this.http.get<DadosCep>(`/api/v1/ceps/${normalizado}`).subscribe({
        next: (dados) => {
          this.cache.set(normalizado, dados);
          observador.next(dados);
          observador.complete();
        },
        error: (erro) => observador.error(erro),
      });

      return () => assinatura.unsubscribe();
    });
  }
}
