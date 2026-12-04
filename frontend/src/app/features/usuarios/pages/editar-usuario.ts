import { DatePipe } from '@angular/common';
import { Component, inject, signal, viewChild } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { MessageService, ConfirmationService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { TagModule } from 'primeng/tag';
import { TooltipModule } from 'primeng/tooltip';
import { EnderecoForm } from '../../enderecos/endereco-form';
import { Endereco, Usuario, UsuarioService } from '../../../core/api/usuarios';
import { ErroApi } from '../../../core/interceptors/erro-http.interceptor';
import { dataNascimentoValida } from '../../../shared/validators';
import { mensagemErroValidacao } from '../../../shared/mensagens-erro';
import { GENEROS, deDataIso, paraDataIso } from '../../../shared/opcoes';

/**
 * Edição (desafio §4.1): dados pessoais (PUT) + gestão de VÁRIOS endereços com
 * adicionar/editar/remover (confirmados) e troca do principal (PATCH atômico).
 * Endereços têm endpoints PRÓPRIOS — o PUT do usuário nunca toca neles (ADR-010).
 */
@Component({
  selector: 'app-editar-usuario',
  imports: [
    ReactiveFormsModule, RouterLink,
    ButtonModule, InputTextModule, SelectModule, DatePickerModule, DialogModule, TagModule, TooltipModule, TableModule,
    EnderecoForm,
  ],
  templateUrl: './editar-usuario.html',
})
export class EditarUsuario {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly service = inject(UsuarioService);
  private readonly mensagens = inject(MessageService);
  private readonly confirmacao = inject(ConfirmationService);
  private readonly rota = inject(ActivatedRoute);

  private readonly endereco = viewChild.required(EnderecoForm, { read: EnderecoForm });

  readonly generos = GENEROS;
  readonly hoje = new Date();

  readonly carregando = signal(true);
  readonly salvando = signal(false);
  readonly usuario = signal<Usuario | null>(null);
  readonly dialogEndereco = signal<{ modo: 'novo' | 'editar'; original?: Endereco } | null>(null);
  readonly errosPessoais = signal<Record<string, string[]>>({});

  readonly pessoal = this.fb.group({
    nome: ['', [Validators.required, Validators.maxLength(100)]],
    sobrenome: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    genero: ['', Validators.required],
    dataNascimento: [null as Date | null, [Validators.required, dataNascimentoValida()]],
  });

  constructor() {
    const id = Number(this.rota.snapshot.paramMap.get('id'));
    this.carregar(id);
  }

  carregar(id: number): void {
    this.carregando.set(true);
    this.service.obter(id).subscribe({
      next: (usuario) => {
        this.usuario.set(usuario);
        this.pessoal.patchValue({
          nome: usuario.nome,
          sobrenome: usuario.sobrenome,
          email: usuario.email,
          genero: usuario.genero,
          dataNascimento: deDataIso(usuario.dataNascimento),
        });
        this.carregando.set(false);
      },
      error: () => this.carregando.set(false),
    });
  }

  salvarPessoal(): void {
    if (this.pessoal.invalid) {
      this.pessoal.markAllAsTouched();
      return;
    }
    this.salvando.set(true);
    const p = this.pessoal.getRawValue();
    this.service
      .atualizar(this.usuario()!.id, {
        nome: p.nome.trim(),
        sobrenome: p.sobrenome.trim(),
        email: p.email.trim(),
        genero: p.genero,
        dataNascimento: paraDataIso(p.dataNascimento!),
      })
      .subscribe({
        next: (resumo) => {
          this.salvando.set(false);
          this.mensagens.add({ severity: 'success', summary: 'Dados salvos', detail: `${resumo.nome} ${resumo.sobrenome} atualizado.` });
        },
        error: (erro: ErroApi) => {
          this.salvando.set(false);
          this.aplicarErrosPessoais(erro);
        },
      });
  }

  trocarPrincipal(endereco: Endereco): void {
    this.service.definirPrincipal(this.usuario()!.id, endereco.id).subscribe({
      next: () => this.carregar(this.usuario()!.id),
      error: (erro: ErroApi) => this.mensagens.add({ severity: 'warn', summary: erro.titulo }),
    });
  }

  confirmarRemocao(endereco: Endereco): void {
    this.confirmacao.confirm({
      header: 'Remover endereço',
      message: `Remover ${endereco.logradouro}, ${endereco.numero} (${endereco.cidade}/${endereco.uf})?`,
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Remover',
      rejectLabel: 'Cancelar',
      accept: () => {
        this.service.removerEndereco(this.usuario()!.id, endereco.id).subscribe({
          next: () => {
            this.mensagens.add({ severity: 'success', summary: 'Endereço removido' });
            this.carregar(this.usuario()!.id);
          },
          error: (erro: ErroApi) => {
            // RN-13 (único endereço) chega como 422 com o motivo no detail.
            this.mensagens.add({ severity: 'warn', summary: erro.titulo, detail: erro['detail'] ?? 'Não foi possível remover.' });
          },
        });
      },
    });
  }

  abrirNovoEndereco(): void {
    this.endereco().limpar();
    this.dialogEndereco.set({ modo: 'novo' });
  }

  abrirEdicaoEndereco(endereco: Endereco): void {
    this.endereco().limpar();
    this.endereco().preencherCom(endereco);
    this.dialogEndereco.set({ modo: 'editar', original: endereco });
  }

  confirmarEnderecoDialog(): void {
    const alvo = this.dialogEndereco();
    if (!alvo || this.endereco().formulario.invalid) {
      this.endereco().formulario.markAllAsTouched();
      return;
    }

    const request = this.endereco().paraRequest();
    const chamada =
      alvo.modo === 'novo'
        ? this.service.adicionarEndereco(this.usuario()!.id, request)
        : this.service.atualizarEndereco(this.usuario()!.id, alvo.original!.id, request);

    chamada.subscribe({
      next: () => {
        this.dialogEndereco.set(null);
        this.mensagens.add({ severity: 'success', summary: alvo.modo === 'novo' ? 'Endereço adicionado' : 'Endereço atualizado' });
        this.carregar(this.usuario()!.id);
      },
      error: (erro: ErroApi) => {
        if (erro.errosPorCampo) this.endereco().aplicarErrosServidor(erro.errosPorCampo);
        this.mensagens.add({ severity: 'warn', summary: erro.titulo });
      },
    });
  }

  private aplicarErrosPessoais(erro: ErroApi): void {
    if (erro.errosPorCampo) {
      this.errosPessoais.set(erro.errosPorCampo);
      this.mensagens.add({ severity: 'warn', summary: erro.titulo, detail: 'Confira os campos destacados.' });
    } else {
      this.mensagens.add({ severity: 'warn', summary: erro.titulo, detail: erro['detail'] });
    }
  }

  /**
   * Primeira mensagem de erro de um campo (validação local + servidor), em PT.
   * Erro do servidor aparece mesmo sem o campo ter sido tocado; erro local
   * só após `touched` — como no login. Nunca devolve booleano nem objeto
   * (ver `mensagemErroValidacao`: `required`/`email` são `true`, `maxlength`
   * é um objeto).
   */
  erroPessoal(campo: 'nome' | 'sobrenome' | 'email' | 'genero' | 'dataNascimento'): string | null {
    const doServidor = this.errosPessoais()[campo];
    if (doServidor?.length) return doServidor[0];
    const controle = this.pessoal.controls[campo];
    if (!controle.touched) return null;
    const rotulos = {
      nome: 'Nome',
      sobrenome: 'Sobrenome',
      email: 'E-mail',
      genero: 'Gênero',
      dataNascimento: 'Data de nascimento',
    } as const;
    return mensagemErroValidacao(controle.errors, rotulos[campo]);
  }
}
