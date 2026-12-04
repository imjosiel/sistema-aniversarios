/// <reference types="vite/client" />

/*
 * Só para os specs que leem o CSS-fonte como texto (guarda de regressão
 * de layout): o runtime é Node (vitest) e `node:fs`/`node:path` existem
 * — faltavam só as declarações de tipos, sem instalar @types/node.
 */
declare module 'node:fs' {
  export function readFileSync(path: string, encoding: 'utf8'): string;
}
declare module 'node:path' {
  export function join(...partes: string[]): string;
}
declare const process: { cwd(): string };
