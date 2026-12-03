import { Component, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { NonNullableFormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { distinctUntilChanged, filter, map } from 'rxjs';
import { CepService } from '../../core/api/cep.service';

/**
 * Formulário de endereço com preenchimento automático e EDITÁVEL (Fase 3 —
 * desafio §4.2/§4.3):
 *
 * - ao completar 8 dígitos do CEP, consulta o PROXY do backend (nunca o ViaCEP direto);
 * - indicador de carregamento enquanto aguarda (`consultandoCep`);
 * - CEP inexistente (404): mensagem clara, SEM apagar o que foi digitado;
 * - indisponibilidade (502): mensagem distinta e preenchimento manual liberado
 *   (os campos sempre ficam editáveis — o ViaCEP é auxílio, não autoridade);
 * - anti-requisição repetida: `distinctUntilChanged` + cache local do CepService;
 * - campos vazios no retorno (CEPs rurais) preservam o que o usuário já digitou.
 *
 * Número e complemento são SEMPRE manuais (não vêm do ViaCEP).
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

  readonly formulario = this.fb.group({
    cep: this.fb.control('', [Validators.required, Validators.pattern(/^\d{8}$/)]),
    logradouro: this.fb.control('', Validators.required),
    numero: this.fb.control('', [Validators.required, Validators.pattern(/^\d+$/)]),
    complemento: this.fb.control(''),
    bairro: this.fb.control('', Validators.required),
    cidade: this.fb.control('', Validators.required),
    uf: this.fb.control('', [Validators.required, Validators.pattern(/^[A-Za-z]{2}$/)]),
  });

  constructor() {
    // A consulta dispara somente quando o CEP chega a 8 dígitos E muda de valor:
    // digitar parcialmente ou voltar ao mesmo CEP não gera requisição nova.
    this.formulario.controls.cep.valueChanges
      .pipe(
        map((valor) => valor.replace(/\D/g, '')),
        filter((digitos) => digitos.length === 8),
        distinctUntilChanged(),
        takeUntilDestroyed(),
      )
      .subscribe((cep) => this.consultarCep(cep));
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
      error: (erro: HttpErrorResponse) => {
        this.consultandoCep.set(false);
        // NENHUM campo é apagado em caso de falha (desafio §4.3).
        if (erro.status === 404) {
          this.cepInexistente.set(true);
          this.mensagemCep.set('CEP não encontrado. Verifique o número digitado ou preencha o endereço manualmente.');
        } else if (erro.status === 502 || erro.status === 503 || erro.status === 0) {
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
