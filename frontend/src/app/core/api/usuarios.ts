import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';

/** Contratos da API (API_CONTRACT.md) — interfaces tipadas (desafio §4.4). */

export interface Endereco {
  id: number;
  cep: string;
  logradouro: string;
  numero: string;
  complemento: string | null;
  bairro: string;
  cidade: string;
  uf: string;
  principal: boolean;
  dataCadastroUtc: string;
  dataAtualizacaoUtc: string;
}

export interface Usuario {
  id: number;
  nome: string;
  sobrenome: string;
  email: string;
  genero: string;
  dataNascimento: string;
  dataCadastroUtc: string;
  dataAtualizacaoUtc: string;
  enderecos: Endereco[];
}

export interface UsuarioResumo {
  id: number;
  nome: string;
  sobrenome: string;
  email: string;
  genero: string;
  dataNascimento: string;
  dataCadastroUtc: string;
  dataAtualizacaoUtc: string;
}

export interface Paginacao<T> {
  itens: T[];
  pagina: number;
  tamanhoPagina: number;
  totalDeItens: number;
  totalDePaginas: number;
}

export interface FiltrosUsuarios {
  pagina: number;
  tamanhoPagina: number;
  nome?: string;
  email?: string;
  genero?: string;
  mesAniversario?: number;
}

export interface EnderecoRequest {
  cep: string;
  logradouro: string;
  numero: string;
  complemento?: string | null;
  bairro: string;
  cidade: string;
  uf: string;
  principal: boolean;
}

export interface UsuarioRequest {
  nome: string;
  sobrenome: string;
  email: string;
  genero: string;
  /** "yyyy-MM-dd" — contrato da API. */
  dataNascimento: string;
  enderecos: EnderecoRequest[];
}

@Injectable({ providedIn: 'root' })
export class UsuarioService {
  private readonly http = inject(HttpClient);
  private readonly base = '/api/v1/usuarios';

  listar(filtros: FiltrosUsuarios): Observable<Paginacao<UsuarioResumo>> {
    let params = new HttpParams()
      .set('pagina', filtros.pagina)
      .set('tamanhoPagina', filtros.tamanhoPagina);
    if (filtros.nome) params = params.set('nome', filtros.nome);
    if (filtros.email) params = params.set('email', filtros.email);
    if (filtros.genero) params = params.set('genero', filtros.genero);
    if (filtros.mesAniversario) params = params.set('mesAniversario', filtros.mesAniversario);
    return this.http.get<Paginacao<UsuarioResumo>>(this.base, { params });
  }

  obter(id: number): Observable<Usuario> {
    return this.http.get<Usuario>(`${this.base}/${id}`);
  }

  criar(requisicao: UsuarioRequest): Observable<Usuario> {
    return this.http.post<Usuario>(this.base, requisicao);
  }

  /** PUT atualiza APENAS dados pessoais (ADR-010); endereços têm endpoints próprios. */
  atualizar(id: number, dados: Omit<UsuarioRequest, 'enderecos'>): Observable<UsuarioResumo> {
    return this.http.put<UsuarioResumo>(`${this.base}/${id}`, dados);
  }

  excluir(id: number): Observable<void> {
    return this.http.delete<void>(`${this.base}/${id}`);
  }

  adicionarEndereco(usuarioId: number, endereco: EnderecoRequest): Observable<Endereco> {
    return this.http.post<Endereco>(`${this.base}/${usuarioId}/enderecos`, endereco);
  }

  atualizarEndereco(usuarioId: number, enderecoId: number, endereco: EnderecoRequest): Observable<Endereco> {
    return this.http.put<Endereco>(`${this.base}/${usuarioId}/enderecos/${enderecoId}`, endereco);
  }

  removerEndereco(usuarioId: number, enderecoId: number): Observable<void> {
    return this.http.delete<void>(`${this.base}/${usuarioId}/enderecos/${enderecoId}`);
  }

  /** Troca de principal é sempre pelo PATCH atômico (RN-04). */
  definirPrincipal(usuarioId: number, enderecoId: number): Observable<Endereco> {
    return this.http.patch<Endereco>(`${this.base}/${usuarioId}/enderecos/${enderecoId}/principal`, null);
  }
}
