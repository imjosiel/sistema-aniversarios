/**
 * Contrato do GET /api/v1/ceps/{cep} (API_CONTRACT.md §3).
 * Número e complemento NUNCA vêm daqui — o usuário sempre os preenche.
 * Campos podem vir vazios (CEPs rurais): o formulário trata como edição manual.
 */
export interface DadosCep {
  cep: string;
  logradouro: string;
  complemento: string;
  bairro: string;
  cidade: string;
  uf: string;
}
