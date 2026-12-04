import { describe, expect, it } from 'vitest';
import {
  ESCALA_PRIMARIA,
  EXCECOES_SEMANTICAS,
  PALETA,
  contraste,
} from './paleta';

/**
 * Paleta de referência (Fase 12): os únicos 6 tons de marca do frontend.
 * O teste guarda o contrato — qualquer tom novo fora da paleta quebra aqui
 * antes de chegar ao CSS/preset do PrimeNG.
 */
describe('Paleta (Fase 12)', () => {
  it('tem exatamente os 6 tons de referência, sem nenhum outro matiz', () => {
    expect(Object.values(PALETA).sort()).toEqual(
      ['#051F20', '#0B2B26', '#163832', '#235347', '#8EB69B', '#DAF1DE'].sort(),
    );
  });

  it('a escala primária do PrimeNG ancora nos 6 tons da paleta', () => {
    expect(ESCALA_PRIMARIA[50]).toBe('#DAF1DE');
    expect(ESCALA_PRIMARIA[200]).toBe('#8EB69B');
    expect(ESCALA_PRIMARIA[500]).toBe('#235347');
    expect(ESCALA_PRIMARIA[700]).toBe('#163832');
    expect(ESCALA_PRIMARIA[900]).toBe('#0B2B26');
    expect(ESCALA_PRIMARIA[950]).toBe('#051F20');
  });

  it('texto claro sobre os tons escuros e texto escuro sobre o claro têm contraste AAA (≥ 7)', () => {
    expect(contraste('#DAF1DE', '#051F20')).toBeGreaterThanOrEqual(7);
    expect(contraste('#DAF1DE', '#0B2B26')).toBeGreaterThanOrEqual(7);
    expect(contraste('#DAF1DE', '#163832')).toBeGreaterThanOrEqual(7);
    expect(contraste('#DAF1DE', '#235347')).toBeGreaterThanOrEqual(7);
    expect(contraste('#051F20', '#DAF1DE')).toBeGreaterThanOrEqual(7);
    expect(contraste('#235347', '#DAF1DE')).toBeGreaterThanOrEqual(4.5);
  });

  it('#8EB69B (sálvia) só serve como acento sobre escuro — nunca texto pequeno sobre claro', () => {
    expect(contraste('#8EB69B', '#051F20')).toBeGreaterThanOrEqual(4.5);
    expect(contraste('#8EB69B', '#DAF1DE')).toBeLessThan(4.5);
  });

  it('sucesso usa a paleta (#235347); erro mantém o vermelho semântico como única exceção documentada', () => {
    expect(EXCECOES_SEMANTICAS.sucesso).toBe('#235347');
    expect(EXCECOES_SEMANTICAS.erro).toBe('#B42318');
    expect(EXCECOES_SEMANTICAS.erroUso).toContain('somente');
  });
});
