import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { distinctUntilChanged, filter, map } from 'rxjs';
import { CepService } from '../../core/api/cep.service';
import { Endereco, EnderecoRequest } from '../../core/api/usuarios';
import { ErroApi } from '../../core/interceptors/erro-http.interceptor';
import { cepValido, numeroEndereco, ufValida } from '../../shared/validators';
import { mensagemErroValidacao } from '../../shared/mensagens-erro';

/**
 * Formulário de endereço com preenchimento automático e EDITÁVEL (Fase 3 —
 * desafio §4.2/§4.3), reutilizado no cadastro em duas etapas e nos diálogos de
 * endereço da edição (Fase 5).
 *
 * - ao completar 8 dígitos do CEP, consulta o PROXY do backend (nunca o ViaCEP direto);
 * - indicador de carregamento; CEP inexistente (404) SEM apagar o digitado;
 * - indisponibilidade (502) com preenchimento manual; campos sempre editáveis;
 * - anti-requisição repetida: `distinctUntilChanged` + cache local do CepService;
 * - campos vazios no retorno (CEPs rurais) preservam o que o usuário já digitou.
 */
@Component({
  selector: 'app-endereco-form',
  imports: [ReactiveFormsModule],
  templateUrl: './endereco-form.html',
})
export class EnderecoForm {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly cepService = inject(CepService);

  readonly consultandoCep = signal(false);
  readonly cepInexistente = signal(false);
  readonly viaCepIndisponivel = signal(false);
  readonly mensagemCep = signal<string | null>(null);

  /** Erros de validação devolvidos pela API, por campo (ex.: cep, numero). */
  readonly errosDoServidor = signal<Record<string, string[]>>({});

  readonly formulario = this.fb.group({
    cep: ['', [Validators.required, cepValido()]],
    logradouro: ['', [Validators.required, Validators.maxLength(150)]],
    numero: ['', [Validators.required, numeroEndereco()]],
    complemento: ['', Validators.maxLength(100)],
    bairro: ['', [Validators.required, Validators.maxLength(100)]],
    cidade: ['', [Validators.required, Validators.maxLength(100)]],
    uf: ['', [Validators.required, ufValida()]],
  });

  constructor() {
    this.formulario.controls.cep.valueChanges
      .pipe(
        map((valor) => valor.replace(/\D/g, '')),
        filter((digitos) => digitos.length === 8),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((cep) => this.consultarCep(cep));
  }

  /** Carrega um endereço existente (edição) sem disparar consulta de CEP. */
  preencherCom(endereco: Endereco): void {
    this.formulario.patchValue(
      {
        cep: endereco.cep,
        logradouro: endereco.logradouro,
        numero: endereco.numero,
        complemento: endereco.complemento ?? '',
        bairro: endereco.bairro,
        cidade: endereco.cidade,
        uf: endereco.uf,
      },
      { emitEvent: false },
    );
  }

  limpar(): void {
    this.formulario.reset({}, { emitEvent: false });
    this.errosDoServidor.set({});
    this.mensagemCep.set(null);
    this.cepInexistente.set(false);
    this.viaCepIndisponivel.set(false);
  }

  /** Converte o estado do formulário para o contrato da API. */
  paraRequest(): EnderecoRequest {
    const v = this.formulario.getRawValue();
    return {
      cep: v.cep.replace(/\D/g, ''),
      logradouro: v.logradouro.trim(),
      numero: v.numero.trim(),
      complemento: v.complemento?.trim() || null,
      bairro: v.bairro.trim(),
      cidade: v.cidade.trim(),
      uf: v.uf.trim().toUpperCase(),
      principal: false, // troca de principal é SEMPRE via PATCH (RN-04)
    };
  }

  /** Mescla erros devolvidos pela API (ex.: "enderecos[0].cep" → "cep"). */
  aplicarErrosServidor(erros: Record<string, string[]>): void {
    this.errosDoServidor.set(erros);
  }

  /**
   * Primeira mensagem de erro de um campo (validação local + servidor), em PT.
   * Erro do servidor aparece mesmo sem o campo ter sido tocado; erro local
   * só após `touched` — como no login. Nunca devolve booleano nem objeto
   * (ver `mensagemErroValidacao`: `required` é `true`, `maxlength` é objeto).
   */
  erroDe(campo: 'cep' | 'logradouro' | 'numero' | 'complemento' | 'bairro' | 'cidade' | 'uf'): string | null {
    const errosServidor = this.errosDoServidor()[campo];
    if (errosServidor?.length) return errosServidor[0];

    const controle = this.formulario.controls[campo];
    if (!controle.touched) return null;
    const rotulos = {
      cep: 'CEP',
      logradouro: 'Logradouro',
      numero: 'Número',
      complemento: 'Complemento',
      bairro: 'Bairro',
      cidade: 'Cidade',
      uf: 'UF',
    } as const;
    return mensagemErroValidacao(controle.errors, rotulos[campo]);
  }

  private consultarCep(cep: string): void {
    this.consultandoCep.set(true);
    this.mensagemCep.set(null);
    this.cepInexistente.set(false);
    this.viaCepIndisponivel.set(false);

    this.cepService.consultar(cep).subscribe({
      next: (dados) => {
        this.consultandoCep.set(false);
        this.formulario.patchValue(
          {
            logradouro: dados.logradouro || this.formulario.controls.logradouro.value,
            bairro: dados.bairro || this.formulario.controls.bairro.value,
            cidade: dados.cidade || this.formulario.controls.cidade.value,
            uf: dados.uf || this.formulario.controls.uf.value,
          },
          { emitEvent: false }, // patch não deve disparar nova cadeia de consulta
        );
      },
      error: (erro: ErroApi) => {
        this.consultandoCep.set(false);
        // NENHUM campo é apagado em caso de falha (desafio §4.3).
        if (erro.status === 404) {
          this.cepInexistente.set(true);
          this.mensagemCep.set('CEP não encontrado. Verifique o número digitado ou preencha o endereço manualmente.');
        } else if (erro.status === 502 || erro.status === 503) {
          this.viaCepIndisponivel.set(true);
          this.mensagemCep.set('Consulta de CEP indisponível no momento. Preencha o endereço manualmente.');
        } else if (erro.status === 400) {
          this.mensagemCep.set('CEP inválido. Informe 8 dígitos.');
        } else {
          this.mensagemCep.set('Não foi possível consultar o CEP. Preencha o endereço manualmente.');
        }
      },
    });
  }
}
