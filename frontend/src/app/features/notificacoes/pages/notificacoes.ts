import { DatePipe, SlicePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { ConfirmationService } from 'primeng/api';
import { DatePickerModule } from 'primeng/datepicker';
import { SelectModule } from 'primeng/select';
import { TableLazyLoadEvent } from 'primeng/table';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TooltipModule } from 'primeng/tooltip';
import { Notificacao, NotificacoesService } from '../../../core/api/notificacoes';
import { ErroApi } from '../../../core/interceptors/erro-http.interceptor';
import { STATUS_NOTIFICACAO, paraDataIso } from '../../../shared/opcoes';

/**
 * Histórico de notificações (desejável §4.1): tabela paginada pelo servidor com
 * filtros por status e por dia de envio, e botão para executar a rotina de
 * aniversariantes sob demanda (passa pela mesma fila da execução agendada).
 */
@Component({
  selector: 'app-notificacoes',
  imports: [TableModule, ButtonModule, SelectModule, DatePickerModule, TagModule, TooltipModule, FormsModule, DatePipe, SlicePipe],
  templateUrl: './notificacoes.html',
})
export class Notificacoes {
  private readonly service = inject(NotificacoesService);
  private readonly mensagens = inject(MessageService);
  private readonly confirmacao = inject(ConfirmationService);

  readonly opcoesStatus = STATUS_NOTIFICACAO;

  readonly carregando = signal(false);
  readonly executando = signal(false);
  readonly notificacoes = signal<Notificacao[]>([]);
  readonly total = signal(0);
  readonly tamanhoPagina = signal(20);

  status = '';
  dataInicio: Date | null = null;
  dataFim: Date | null = null;

  constructor() {
    this.carregar(1);
  }

  carregar(pagina: number): void {
    this.carregando.set(true);
    this.service
      .listar({
        pagina,
        tamanhoPagina: this.tamanhoPagina(),
        status: this.status || undefined,
        dataInicio: this.dataInicio ? paraDataIso(this.dataInicio) : undefined,
        dataFim: this.dataFim ? paraDataIso(this.dataFim) : undefined,
      })
      .subscribe({
        next: (paginado) => {
          this.notificacoes.set(paginado.itens);
          this.total.set(paginado.totalDeItens);
          this.carregando.set(false);
        },
        error: () => this.carregando.set(false),
      });
  }

  filtrar(): void {
    this.carregar(1);
  }

  aoPaginar(evento: TableLazyLoadEvent): void {
    const linhas = evento.rows ?? 20;
    this.tamanhoPagina.set(linhas);
    this.carregar(Math.floor((evento.first ?? 0) / linhas) + 1);
  }

  severidade(status: Notificacao['status']): 'success' | 'warn' | 'danger' {
    return status === 'Enviado' ? 'success' : status === 'Pendente' ? 'warn' : 'danger';
  }

  /** DLQ: reenfileira um NOVO evento para uma notificação Falha (ADR-019). */
  reprocessar(notificacao: Notificacao): void {
    this.confirmacao.confirm({
      header: 'Reprocessar notificação',
      message: `Reenviar o e-mail para ${notificacao.nomeUsuario}? A mensagem morta permanece na DLQ como evidência; um novo evento será enfileirado.`,
      icon: 'pi pi-refresh',
      acceptLabel: 'Reprocessar',
      rejectLabel: 'Cancelar',
      accept: () => {
        this.service.reprocessar(notificacao.id).subscribe({
          next: () => {
            this.mensagens.add({
              severity: 'success',
              summary: 'Reprocessamento enfileirado',
              detail: `Novo evento criado para ${notificacao.nomeUsuario}.`,
            });
            this.filtrar();
          },
          error: (erro: ErroApi) => {
            this.mensagens.add({
              severity: 'warn',
              summary: erro.titulo ?? 'Não foi possível reprocessar.',
              detail: erro.detail,
            });
          },
        });
      },
    });
  }

  /** Disparo sob demanda (§4.1) — 202 do backend não espera o envio terminar. */
  executarRotina(): void {
    this.confirmacao.confirm({
      header: 'Executar rotina de aniversariantes',
      message: 'Identifica os aniversariantes de HOJE (fuso America/Sao_Paulo) e enfileira os e-mails. A execução é idempotente: rodar duas vezes não duplica mensagens.',
      icon: 'pi pi-send',
      acceptLabel: 'Executar',
      rejectLabel: 'Cancelar',
      accept: () => {
        this.executando.set(true);
        this.service.executarRotina().subscribe({
          next: (resultado) => {
            this.executando.set(false);
            this.mensagens.add({
              severity: 'success',
              summary: 'Rotina executada',
              detail: `${resultado.novasNotificacoes} nova(s) notificação(ões) de ${resultado.totalAniversariantes} aniversariante(s) em ${resultado.dataReferencia} (${resultado.jaProcessadas} já processadas).`,
            });
            this.carregar(1);
          },
          error: () => this.executando.set(false),
        });
      },
    });
  }
}
