import { DatePipe } from '@angular/common';
import { Component, inject, signal, viewChild } from '@angular/core';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ButtonModule } from 'primeng/button';
import { DatePickerModule } from 'primeng/datepicker';
import { DialogModule } from 'primeng/dialog';
import { InputTextModule } from 'primeng/inputtext';
import { SelectModule } from 'primeng/select';
import { EnderecoForm } from '../../enderecos/endereco-form';
import { Usuario, UsuarioService } from '../../../core/api/usuarios';
import { ErroApi } from '../../../core/interceptors/erro-http.interceptor';
import { dataNascimentoValida } from '../../../shared/validators';
import { mensagemErroValidacao } from '../../../shared/mensagens-erro';
import { GENEROS, paraDataIso } from '../../../shared/opcoes';

/**
 * Cadastro em DUAS ETAPAS (desafio §4.2): dados pessoais → endereço, com botão
 * avançar condicionado à validade da etapa, janela de CONFIRMAÇÃO com o resumo
 * antes de enviar, e retorno sem perder o que foi digitado.
 */
@Component({
  selector: 'app-cadastro-usuario',
  imports: [
    ReactiveFormsModule, RouterLink, DatePipe,
    ButtonModule, InputTextModule, SelectModule, DatePickerModule, DialogModule,
    EnderecoForm,
  ],
  templateUrl: './cadastro-usuario.html',
})
export class CadastroUsuario {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly service = inject(UsuarioService);
  private readonly mensagens = inject(MessageService);
  private readonly roteador = inject(Router);

  /**
   * Opcional de propósito: o EnderecoForm só existe no DOM na ETAPA 2
   * (@if) — ler obrigatoriamente na etapa 1 derrubava o ciclo de CD (NG0951).
   */
  private readonly endereco = viewChild(EnderecoForm);

  /** Acesso seguro para template/lógica (form só existe na etapa 2). */
  get formularioEndereco(): EnderecoForm {
    const formulario = this.endereco();
    if (!formulario) throw new Error('Formulário de endereço não está montado (esperado apenas na etapa 2).');
    return formulario;
  }

  readonly generos = GENEROS;
  readonly etapa = signal(1);
  readonly salvando = signal(false);
  readonly confirmacaoVisivel = signal(false);
  readonly errosPessoais = signal<Record<string, string[]>>({});

  readonly hoje = new Date();

  readonly pessoal = this.fb.group({
    nome: ['', [Validators.required, Validators.maxLength(100)]],
    sobrenome: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    genero: ['', Validators.required],
    dataNascimento: [null as Date | null, [Validators.required, dataNascimentoValida()]],
  });

  avancar(): void {
    if (this.pessoal.invalid) {
      this.pessoal.markAllAsTouched();
      return;
    }
    this.etapa.set(2);
  }

  voltar(): void {
    this.etapa.set(1);
  }

  abrirConfirmacao(): void {
    const formulario = this.endereco();
    if (this.pessoal.invalid || !formulario || formulario.formulario.invalid) {
      formulario?.formulario.markAllAsTouched();
      return;
    }
    this.confirmacaoVisivel.set(true);
  }

  salvar(): void {
    this.confirmacaoVisivel.set(false);
    this.salvando.set(true);

    const p = this.pessoal.getRawValue();
    const enderecoRequest = this.formularioEndereco.paraRequest();

    this.service
      .criar({
        nome: p.nome.trim(),
        sobrenome: p.sobrenome.trim(),
        email: p.email.trim(),
        genero: p.genero,
        dataNascimento: paraDataIso(p.dataNascimento!),
        enderecos: [enderecoRequest],
      })
      .subscribe({
        next: (usuario: Usuario) => {
          this.mensagens.add({
            severity: 'success',
            summary: 'Usuário criado',
            detail: `${usuario.nome} ${usuario.sobrenome} foi cadastrado com sucesso.`,
          });
          this.roteador.navigate(['/usuarios']);
        },
        error: (erro: ErroApi) => {
          this.salvando.set(false);
          this.aplicarErros(erro);
        },
      });
  }

  /** Erros por campo da API: "enderecos[0].cep" → campo cep do EnderecoForm. */
  private aplicarErros(erro: ErroApi): void {
    if (!erro.errosPorCampo) {
      this.mensagens.add({ severity: erro.status === 409 ? 'warn' : 'error', summary: erro.titulo });
      return;
    }

    const pessoais: Record<string, string[]> = {};
    const doEndereco: Record<string, string[]> = {};
    for (const [campo, mensagens] of Object.entries(erro.errosPorCampo)) {
      if (campo.startsWith('enderecos[')) {
        doEndereco[campo.split('.').pop() ?? campo] = mensagens;
      } else {
        pessoais[campo] = mensagens;
      }
    }
    this.errosPessoais.set(pessoais);
    this.formularioEndereco.aplicarErrosServidor(doEndereco);
    this.mensagens.add({ severity: 'warn', summary: erro.titulo, detail: 'Confira os campos destacados.' });
  }

  /**
   * Primeira mensagem de erro de um campo (validação local + servidor), em PT.
   * Erro do servidor aparece mesmo sem o campo ter sido tocado (ele chega
   * depois de uma tentativa de envio); erro local só após `touched` — como
   * no login — para o formulário vazio não abrir cheio de "true"/erros.
   * Nunca devolve booleano nem objeto: `required`/`email` do Angular são
   * `true` e `maxlength` é um objeto — a tradução está em `mensagemErroValidacao`.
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
