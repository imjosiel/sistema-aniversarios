/**
 * Paleta de referência do frontend (Fase 12) — única fonte de verdade em
 * TypeScript, espelhada pelos tokens `--cor-*` de `src/styles.css` e pelo
 * preset do PrimeNG em `app.config.ts`.
 *
 * Regra: só estes 6 tons + branco (#FFFFFF) para superfícies. Qualquer outro
 * valor de cor no preset é mistura (`color-mix`) destes 6 tons — nunca um
 * matiz novo (nada de índigo/âmbar/lilás, azul-acinzentado ou bege).
 */

/** Os 6 tons de referência, do mais escuro ao mais claro. */
export const PALETA = {
  escuro: '#051F20',
  profundo: '#0B2B26',
  musgo: '#163832',
  acento: '#235347',
  salvia: '#8EB69B',
  claro: '#DAF1DE',
} as const;

/**
 * Escala primária do PrimeNG Aura (50–950). Os degraus ancorados na paleta
 * são exatos (50, 200, 500, 700, 900, 950); os intermediários são misturas
 * dos tons vizinhos, com a proporção registrada:
 * - 100: 35% #8EB69B + 65% #DAF1DE
 * - 300: 55% #8EB69B + 45% #235347
 * - 400: 65% #235347 + 35% #8EB69B
 * - 600: 60% #235347 + 40% #163832
 * - 800: 60% #163832 + 40% #0B2B26
 */
export const ESCALA_PRIMARIA: Record<50 | 100 | 200 | 300 | 400 | 500 | 600 | 700 | 800 | 900 | 950, string> = {
  50: '#DAF1DE',
  100: '#BFDCC7',
  200: '#8EB69B',
  300: '#5E8975',
  400: '#487664',
  500: '#235347',
  600: '#1E483F',
  700: '#163832',
  800: '#12332D',
  900: '#0B2B26',
  950: '#051F20',
} as const;

/**
 * Exceções semânticas explícitas e restritas — só para estados, nunca como
 * cor de marca, fundo ou acento:
 * - sucesso: DENTRO da paleta (#235347) — "Enviado"/"Principal"/toasts de êxito.
 * - erro: ÚNICA cor fora da paleta (#B42318). Erro precisa ser inconfundível
 *   com sucesso/atenção; um verde-escuro para erro seria ambíguo e
 *   inacessível. Uso somente em texto/ícone/borda de erro e botão danger.
 * - atenção (warn) e informação (info): mantidas no padrão do PrimeNG Aura
 *   (âmbar/azul), somente em tags/toasts de estado "Pendente"/aviso e no
 *   chip de gênero — não são cores de marca e não aparecem em superfícies.
 */
export const EXCECOES_SEMANTICAS = {
  sucesso: '#235347',
  erro: '#B42318',
  erroUso: 'somente em estados de erro (texto, ícone, borda e botão danger)',
  atencao: 'âmbar padrão do Aura, somente em estados de atenção',
  informacao: 'azul padrão do Aura, somente em estados informativos',
} as const;

function luminancia(hex: string): number {
  const canais = [1, 3, 5].map((i) => {
    const v = parseInt(hex.slice(i, i + 2), 16) / 255;
    return v <= 0.04045 ? v / 12.92 : ((v + 0.055) / 1.055) ** 2.4;
  });
  return 0.2126 * canais[0] + 0.7152 * canais[1] + 0.0722 * canais[2];
}

/** Razão de contraste WCAG entre duas cores hex (ex.: 14.4). */
export function contraste(corTexto: string, corFundo: string): number {
  const claro = Math.max(luminancia(corTexto), luminancia(corFundo));
  const escuro = Math.min(luminancia(corTexto), luminancia(corFundo));
  return (claro + 0.05) / (escuro + 0.05);
}
