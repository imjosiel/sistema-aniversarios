import { provideHttpClient } from '@angular/common/http';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { EnderecoForm } from './endereco-form';

/**
 * TDD Fase 3 (frontend) — desafio §7: testes do formulário e da consulta de CEP,
 * incluindo CEP inexistente e falha de comunicação (sem rede real — HttpTestingController).
 */
describe('EnderecoForm', () => {
  const dados = {
    cep: '01001000',
    logradouro: 'Praça da Sé',
    complemento: '',
    bairro: 'Sé',
    cidade: 'São Paulo',
    uf: 'SP',
  };

  function configurar() {
    TestBed.configureTestingModule({
      imports: [EnderecoForm],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(EnderecoForm);
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    return { fixture, http };
  }

  it('consulta ao completar 8 dígitos e preenche campos que permanecem editáveis', async () => {
    const { fixture, http } = configurar();
    const componente = fixture.componentInstance;

    componente.formulario.controls.cep.setValue('01001000');
    http.expectOne('/api/v1/ceps/01001000').flush(dados);
    await fixture.whenStable();
    fixture.detectChanges();

    expect(componente.formulario.controls.logradouro.value).toBe('Praça da Sé');
    expect(componente.formulario.controls.cidade.value).toBe('São Paulo');
    expect(componente.formulario.controls.uf.value).toBe('SP');
    expect(componente.consultandoCep()).toBe(false);

    // PREENCHIMENTO EDITÁVEL: o usuário corrige o que veio do ViaCEP.
    componente.formulario.controls.logradouro.setValue('Praça da Sé, lado ímpar');
    expect(componente.formulario.controls.logradouro.value).toBe('Praça da Sé, lado ímpar');

    http.verify();
  });

  it('CEP inexistente (404): mensagem clara SEM apagar o que foi digitado', async () => {
    const { fixture, http } = configurar();
    const componente = fixture.componentInstance;

    componente.formulario.controls.cep.setValue('99999999');
    http
      .expectOne('/api/v1/ceps/99999999')
      .flush({}, { status: 404, statusText: 'Not Found' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(componente.cepInexistente()).toBe(true);
    expect(componente.mensagemCep()).toContain('não encontrado');
    // O CEP digitado permanece; nenhum campo é apagado ou inventado.
    expect(componente.formulario.controls.cep.value).toBe('99999999');
    expect(componente.formulario.controls.cidade.value).toBe('');

    http.verify();
  });

  it('indisponibilidade (502): mensagem distinta e preenchimento manual liberado', async () => {
    const { fixture, http } = configurar();
    const componente = fixture.componentInstance;

    componente.formulario.controls.cep.setValue('01001000');
    http
      .expectOne('/api/v1/ceps/01001000')
      .flush({}, { status: 502, statusText: 'Bad Gateway' });
    await fixture.whenStable();
    fixture.detectChanges();

    expect(componente.viaCepIndisponivel()).toBe(true);
    expect(componente.cepInexistente()).toBe(false);
    expect(componente.mensagemCep()).toContain('manualmente');
    expect(componente.formulario.controls.cep.value).toBe('01001000');

    // Fallback manual: os campos continuam habilitados e aceitam digitação.
    componente.formulario.controls.logradouro.setValue('Rua manual');
    componente.formulario.controls.cidade.setValue('Cidade manual');
    expect(componente.formulario.controls.logradouro.value).toBe('Rua manual');

    http.verify();
  });

  it('não refaz requisição para o mesmo CEP (anti-repetição, desafio §4.3)', async () => {
    const { fixture, http } = configurar();
    const componente = fixture.componentInstance;

    componente.formulario.controls.cep.setValue('01001000');
    http.expectOne('/api/v1/ceps/01001000').flush(dados);
    await fixture.whenStable();

    // Usuário apaga um dígito e redigita o mesmo CEP: nenhuma nova requisição
    // (distinctUntilChanged + cache local do CepService atendem).
    componente.formulario.controls.cep.setValue('0100100');
    componente.formulario.controls.cep.setValue('01001000');
    await fixture.whenStable();
    fixture.detectChanges();

    expect(componente.formulario.controls.cidade.value).toBe('São Paulo');
    http.verify(); // falharia se existisse requisição pendente extra
  });

  it('retorno com campos vazios (CEP rural) preserva o que o usuário digitou', async () => {
    const { fixture, http } = configurar();
    const componente = fixture.componentInstance;

    componente.formulario.controls.logradouro.setValue('Estrada rural manual');
    componente.formulario.controls.cep.setValue('59970000');
    http.expectOne('/api/v1/ceps/59970000').flush({
      cep: '59970000',
      logradouro: '',
      complemento: '',
      bairro: '',
      cidade: '',
      uf: '',
    });
    await fixture.whenStable();

    // ViaCEP sem dados não sobrescreve a edição manual do usuário.
    expect(componente.formulario.controls.logradouro.value).toBe('Estrada rural manual');

    http.verify();
  });
});
