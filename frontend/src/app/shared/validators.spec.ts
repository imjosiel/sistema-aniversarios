import { FormControl } from '@angular/forms';
import { cepValido, dataNascimentoValida, numeroEndereco, ufValida } from './validators';

describe('Validadores compartilhados (espelham as regras do backend)', () => {
  describe('cepValido', () => {
    const validador = cepValido();

    it('aceita 8 dígitos', () => {
      expect(validador(new FormControl('01001000'))).toBeNull();
    });

    it('aceita com máscara (normaliza ao contar)', () => {
      expect(validador(new FormControl('01001-000'))).toBeNull();
    });

    it('rejeita 7 dígitos', () => {
      expect(validador(new FormControl('0100100'))).toEqual({ cep: 'O CEP deve conter 8 dígitos.' });
    });
  });

  describe('numeroEndereco', () => {
    const validador = numeroEndereco();

    it('aceita somente dígitos', () => {
      expect(validador(new FormControl('100'))).toBeNull();
    });

    it('rejeita letras', () => {
      expect(validador(new FormControl('100a'))).toEqual({ numero: 'O número deve conter somente dígitos.' });
    });
  });

  describe('dataNascimentoValida (RN-11)', () => {
    const hoje = new Date(2026, 11, 3);
    const validador = dataNascimentoValida(hoje);

    it('data nula é responsabilidade do required', () => {
      expect(validador(new FormControl(null))).toBeNull();
    });

    it('data futura é inválida', () => {
      expect(validador(new FormControl(new Date(2027, 0, 1)))).toEqual({
        dataNascimento: 'A data de nascimento não pode ser no futuro.',
      });
    });

    it('exatamente 16 anos hoje é válido (limítrofe)', () => {
      expect(validador(new FormControl(new Date(2010, 11, 3)))).toBeNull();
    });

    it('16 anos menos 1 dia é inválido', () => {
      expect(validador(new FormControl(new Date(2010, 11, 4)))).toEqual({
        dataNascimento: 'O usuário precisa ter pelo menos 16 anos.',
      });
    });
  });

  describe('ufValida', () => {
    const validador = ufValida();

    it('aceita sigla válida', () => {
      expect(validador(new FormControl('SP'))).toBeNull();
    });

    it('rejeita sigla fora da lista', () => {
      expect(validador(new FormControl('XX'))).toEqual({ uf: 'Informe uma sigla de UF válida.' });
    });
  });
});
