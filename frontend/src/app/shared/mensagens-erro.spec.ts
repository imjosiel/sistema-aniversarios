import { mensagemErroValidacao } from './mensagens-erro';

/**
 * TDD do bug do "true" perdido nos formulários: os validadores embutidos
 * devolvem booleano/objeto, não mensagem — a tradução para PT é o que
 * impede "true" e "[object Object]" de chegarem ao template.
 */
describe('mensagemErroValidacao', () => {
  it('required vira mensagem com o nome do campo, nunca booleano', () => {
    expect(mensagemErroValidacao({ required: true }, 'Nome')).toBe('Nome é obrigatório.');
  });

  it('email inválido vira mensagem em PT, nunca "true"', () => {
    expect(mensagemErroValidacao({ email: true }, 'E-mail')).toBe('Informe um e-mail válido.');
  });

  it('maxlength usa o requiredLength e nunca "[object Object]"', () => {
    expect(mensagemErroValidacao({ maxlength: { requiredLength: 100, actualLength: 101 } }, 'Nome')).toBe(
      'Máximo de 100 caracteres.',
    );
    expect(mensagemErroValidacao({ maxlength: { requiredLength: 150, actualLength: 151 } }, 'Logradouro')).toBe(
      'Máximo de 150 caracteres.',
    );
  });

  it('validador customizado: a string que ele devolve é a mensagem', () => {
    expect(mensagemErroValidacao({ dataNascimento: 'A data de nascimento não pode ser no futuro.' }, 'Data de nascimento')).toBe(
      'A data de nascimento não pode ser no futuro.',
    );
    expect(mensagemErroValidacao({ cep: 'O CEP deve conter 8 dígitos.' }, 'CEP')).toBe('O CEP deve conter 8 dígitos.');
    expect(mensagemErroValidacao({ numero: 'O número deve conter somente dígitos.' }, 'Número')).toBe(
      'O número deve conter somente dígitos.',
    );
    expect(mensagemErroValidacao({ uf: 'Informe uma sigla de UF válida.' }, 'UF')).toBe('Informe uma sigla de UF válida.');
  });

  it('sem erro retorna null', () => {
    expect(mensagemErroValidacao(null, 'Nome')).toBeNull();
  });

  it('erro desconhecido sem string vira "Valor inválido.", nunca objeto', () => {
    expect(mensagemErroValidacao({ estranho: 42 }, 'Nome')).toBe('Valor inválido.');
  });
});
