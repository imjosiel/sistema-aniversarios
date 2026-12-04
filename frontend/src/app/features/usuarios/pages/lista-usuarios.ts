import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmationService } from 'primeng/api';
import { InputTextModule } from 'primeng/inputtext';
import { TableLazyLoadEvent } from 'primeng/table';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { UsuarioResumo, UsuarioService } from '../../../core/api/usuarios';
import { GENEROS, MESES } from '../../../shared/opcoes';

/** Listagem paginada PELO SERVIDOR com filtros (nome, e-mail, gênero, mês) — desafio §4.1. */
@Component({
  selector: 'app-lista-usuarios',
  imports: [TableModule, ButtonModule, InputTextModule, SelectModule, TagModule, ReactiveFormsModule, RouterLink, DatePipe],
  templateUrl: './lista-usuarios.html',
})
export class ListaUsuarios {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly service = inject(UsuarioService);
  private readonly confirmacao = inject(ConfirmationService);
  private readonly mensagens = inject(MessageService);
  private readonly roteador = inject(Router);

  readonly generos = GENEROS;
  readonly meses = MESES;

  readonly carregando = signal(false);
  readonly usuarios = signal<UsuarioResumo[]>([]);
  readonly total = signal(0);
  readonly tamanhoPagina = signal(20);

  readonly filtros = this.fb.group({
    nome: [''],
    email: [''],
    genero: [''],
    mesAniversario: [null as number | null],
  });

  constructor() {
    // Volta da edição/cadastro mantendo os filtros da sessão anterior é escopo de Fase 6;
    // por ora carrega a primeira página imediatamente.
    this.carregar(1);
  }

  carregar(pagina: number): void {
    this.carregando.set(true);
    const f = this.filtros.getRawValue();
    this.service
      .listar({
        pagina,
        tamanhoPagina: this.tamanhoPagina(),
        nome: f.nome.trim() || undefined,
        email: f.email.trim() || undefined,
        genero: f.genero || undefined,
        mesAniversario: f.mesAniversario ?? undefined,
      })
      .subscribe({
        next: (paginado) => {
          this.usuarios.set(paginado.itens);
          this.total.set(paginado.totalDeItens);
          this.carregando.set(false);
        },
        error: () => this.carregando.set(false), // toast já exibido pelo interceptor
      });
  }

  filtrar(): void {
    this.carregar(1);
  }

  limparFiltros(): void {
    this.filtros.reset({ nome: '', email: '', genero: '', mesAniversario: null });
    this.carregar(1);
  }

  aoPaginar(evento: TableLazyLoadEvent): void {
    const linhas = evento.rows ?? 20;
    this.tamanhoPagina.set(linhas);
    this.carregar(Math.floor((evento.first ?? 0) / linhas) + 1);
  }

  editar(u: UsuarioResumo): void {
    this.roteador.navigate(['/usuarios', u.id, 'editar']);
  }

  confirmarExclusao(u: UsuarioResumo): void {
    this.confirmacao.confirm({
      header: 'Excluir usuário',
      message: `Excluir ${u.nome} ${u.sobrenome}? Endereços e histórico de notificações serão removidos juntos.`,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Excluir',
      rejectLabel: 'Cancelar',
      accept: () => {
        this.service.excluir(u.id).subscribe({
          next: () => {
            this.mensagens.add({ severity: 'success', summary: 'Usuário excluído', detail: `${u.nome} ${u.sobrenome} foi removido.` });
            this.carregar(1);
          },
          error: () => undefined, // interceptor/tela já mostraram
        });
      },
    });
  }
}
