/** Opções prontas para selects (labels em português, valores = contrato da API). */

export const GENEROS = [
  { label: 'Masculino', value: 'Masculino' },
  { label: 'Feminino', value: 'Feminino' },
  { label: 'Outro', value: 'Outro' },
  { label: 'Prefiro não informar', value: 'PrefiroNaoInformar' },
];

export const MESES = [
  'Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
  'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro',
].map((nome, indice) => ({ label: nome, value: indice + 1 }));

export const STATUS_NOTIFICACAO = ['Pendente', 'Enviado', 'Falha'].map(v => ({ label: v, value: v }));

/** Date → "yyyy-MM-dd" LOCAL (sem deslocamento de fuso do toISOString). */
export function paraDataIso(data: Date): string {
  const ano = data.getFullYear();
  const mes = String(data.getMonth() + 1).padStart(2, '0');
  const dia = String(data.getDate()).padStart(2, '0');
  return `${ano}-${mes}-${dia}`;
}

/** "yyyy-MM-dd" → Date local (meia-noite). */
export function deDataIso(valor: string): Date {
  const [ano, mes, dia] = valor.split('-').map(Number);
  return new Date(ano, mes - 1, dia);
}
