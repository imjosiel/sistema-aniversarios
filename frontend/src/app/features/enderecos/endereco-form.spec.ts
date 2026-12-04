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

  describe('erroDe (bug do "true")', () => {
    it('não mostra erro antes do campo ser tocado', () => {
      const { fixture } = configurar();
      const componente = fixture.componentInstance;
      expect(componente.erroDe('cep')).toBeNull();
      expect(componente.erroDe('logradouro')).toBeNull();
    });

    it('required vira "CEP é obrigatório.", nunca "true"', () => {
      const { fixture } = configurar();
      const componente = fixture.componentInstance;
      componente.formulario.controls.cep.markAsTouched();
      expect(componente.erroDe('cep')).toBe('CEP é obrigatório.');
    });

    it('CEP com 7 dígitos usa a mensagem do validador customizado', () => {
      const { fixture } = configurar();
      const componente = fixture.componentInstance;
      componente.formulario.controls.cep.setValue('1234567');
      componente.formulario.controls.cep.markAsTouched();
      expect(componente.erroDe('cep')).toBe('O CEP deve conter 8 dígitos.');
    });

    it('número com letras e UF inválida usam mensagens em PT', () => {
      const { fixture } = configurar();
      const componente = fixture.componentInstance;
      componente.formulario.controls.numero.setValue('12A');
      componente.formulario.controls.numero.markAsTouched();
      expect(componente.erroDe('numero')).toBe('O número deve conter somente dígitos.');
      componente.formulario.controls.uf.setValue('XX');
      componente.formulario.controls.uf.markAsTouched();
      expect(componente.erroDe('uf')).toBe('Informe uma sigla de UF válida.');
    });

    it('maxlength usa o requiredLength, nunca "[object Object]"', () => {
      const { fixture } = configurar();
      const componente = fixture.componentInstance;
      componente.formulario.controls.logradouro.setValue('x'.repeat(151));
      componente.formulario.controls.logradouro.markAsTouched();
      expect(componente.erroDe('logradouro')).toBe('Máximo de 150 caracteres.');
    });

    it('erro do servidor aparece mesmo sem o campo ter sido tocado', () => {
      const { fixture } = configurar();
      const componente = fixture.componentInstance;
      componente.aplicarErrosServidor({ cep: ['CEP já cadastrado.'] });
      expect(componente.erroDe('cep')).toBe('CEP já cadastrado.');
    });
  });
});
