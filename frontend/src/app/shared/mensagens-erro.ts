import type { ValidationErrors } from '@angular/forms';

/**
 * Traduz os erros de um FormControl para uma mensagem em PT, sempre string.
 *
 * Porquê: os validadores embutidos do Angular não devolvem mensagens —
 * `Validators.required` retorna `{ required: true }` e `Validators.email`
 * retorna `{ email: true }`. Quem devolvia o valor do erro direto para o
 * template (`erros['required'] ?? ...`) renderizava "true" na tela; e
 * `Validators.maxLength` retorna um objeto (`{ requiredLength, ... }`),
 * que renderizaria "[object Object]". Os validadores customizados
 * (`shared/validators.ts`) já devolvem `{ chave: 'mensagem em PT' }` e são
 * aproveitados aqui: qualquer valor string do erro vira a mensagem.
 */
export function mensagemErroValidacao(erros: ValidationErrors | null, rotulo: string): string | null {
  if (!erros) return null;
  if (erros['required']) return `${rotulo} é obrigatório.`;
  if (erros['email']) return 'Informe um e-mail válido.';
  if (erros['maxlength']) {
    const maximo = erros['maxlength'].requiredLength;
    return typeof maximo === 'number' ? `Máximo de ${maximo} caracteres.` : 'Texto muito longo.';
  }
  for (const valor of Object.values(erros)) {
    if (typeof valor === 'string' && valor) return valor;
  }
  return 'Valor inválido.';
}
