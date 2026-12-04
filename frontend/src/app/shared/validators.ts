import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

/** Mesmas 27 unidades federativas validadas no backend. */
export const UFS = [
  'AC', 'AL', 'AP', 'AM', 'BA', 'CE', 'DF', 'ES', 'GO', 'MA',
  'MT', 'MS', 'MG', 'PA', 'PB', 'PR', 'PE', 'PI', 'RJ', 'RN',
  'RS', 'RO', 'RR', 'SC', 'SP', 'SE', 'TO',
];

/** CEP com exatamente 8 dígitos (RN-14) — máscara visual é do input. */
export function cepValido(): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const digitos = (control.value ?? '').toString().replace(/\D/g, '');
    return digitos.length === 8 ? null : { cep: 'O CEP deve conter 8 dígitos.' };
  };
}

/** Número do endereço: somente dígitos (ADR-010). Vazio é responsabilidade do required. */
export function numeroEndereco(): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const valor = (control.value ?? '').toString().trim();
    if (!valor) return null;
    return /^\d+$/.test(valor) ? null : { numero: 'O número deve conter somente dígitos.' };
  };
}

/**
 * RN-11: data de nascimento não pode ser no futuro e exige idade mínima de 16 anos
 * (limítrofe: 16 anos exatos na data de hoje passam).
 */
export function dataNascimentoValida(hoje: Date = new Date()): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const valor = control.value as Date | string | null;
    if (!valor) return null;

    const data = valor instanceof Date ? valor : new Date(valor);
    if (isNaN(data.getTime())) return { dataNascimento: 'Informe uma data válida.' };
    if (data > hoje) return { dataNascimento: 'A data de nascimento não pode ser no futuro.' };

    const limiteDezesseis = new Date(hoje.getFullYear() - 16, hoje.getMonth(), hoje.getDate());
    if (data > limiteDezesseis) return { dataNascimento: 'O usuário precisa ter pelo menos 16 anos.' };

    return null;
  };
}

/** UF: sigla válida de unidade federativa (2 letras da lista). */
export function ufValida(): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const valor = (control.value ?? '').toString().trim().toUpperCase();
    return valor.length === 2 && UFS.includes(valor) ? null : { uf: 'Informe uma sigla de UF válida.' };
  };
}
