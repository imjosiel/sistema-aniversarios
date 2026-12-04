import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MessageService } from 'primeng/api';
import { describe, expect, it } from 'vitest';
import { CadastroUsuario } from '../../features/usuarios/pages/cadastro-usuario';

/**
 * Regressão dos bugs visuais do "Novo usuário" e das tabelas (prints do
 * localhost:4200 depois da correção do "true"):
 *
 * 1. O select de Gênero mostrava só "S" e a seta caía para baixo, e o
 *    datepicker ficava com ~30px sem o placeholder — porque
 *    `.campo p-select/.campo p-datepicker` usava `display: block`, que
 *    mata o `inline-flex` em linha do Aura (o host DO PrimeNG é o
 *    `.p-select`/`.p-datepicker`; o label/input interno tem `width: 1%`
 *    e só estica dentro de um flex em linha).
 * 2. A tabela estourava a página e cortava a coluna de ações e o topbar
 *    — a cadeia (`.conteudo` flex item, `.tabela-responsiva`,
 *    `p-table`, `.p-datatable`) não podia encolher abaixo do min-content
 *    da tabela, e o host raiz `app-root` (inline por padrão no Angular)
 *    deixava a largura da página ser a do conteúdo.
 * 3. O cabeçalho "TENTATIVAS" era cortado no S final (`th` com
 *    `white-space: nowrap` numa coluna de 8%) e o e-mail longo de
 *    notificações quebrava depois do ponto (coluna de 22%).
 *
 * Layout em pixels não é testável em vitest/jsdom — o que este spec
 * guarda são as regras de CSS que causaram cada bug (lidas do arquivo)
 * e, no TestBed, a estrutura renderizada com o CSS global injetado.
 */
function largurasColunas(css: string, tabela: string): number[] {
  const regex = new RegExp(
    `\\.${tabela} (?:th|td):nth-child\\((\\d+)\\)[^}]*inline-size:\\s*(\\d+)%`,
    'g',
  );
  const porColuna = new Map<number, number>();
  for (const match of css.matchAll(regex)) {
    porColuna.set(Number(match[1]), Number(match[2]));
  }
  return [...porColuna.entries()].sort((a, b) => a[0] - b[0]).map(([, largura]) => largura);
}

describe('Layout (select/datepicker e tabelas)', () => {
  const css = readFileSync(join(process.cwd(), 'src/styles.css'), 'utf8');
  const appCss = readFileSync(join(process.cwd(), 'src/app/app.css'), 'utf8');
  const templatesAcoes = [
    readFileSync(join(process.cwd(), 'src/app/features/usuarios/pages/lista-usuarios.html'), 'utf8'),
    readFileSync(join(process.cwd(), 'src/app/features/usuarios/pages/editar-usuario.html'), 'utf8'),
    readFileSync(join(process.cwd(), 'src/app/features/notificacoes/pages/notificacoes.html'), 'utf8'),
  ];

  it('o host p-select/p-datepicker dentro de .campo é flex em linha, nunca block', () => {
    expect(css).not.toMatch(/\.campo[^{]*p-select[^{]*\{[^}]*display:\s*block/);
    expect(css).not.toMatch(/\.campo[^{]*p-datepicker[^{]*\{[^}]*display:\s*block/);
    expect(css).toMatch(/\.campo\s*>\s*p-select,\s*\.campo\s*>\s*p-datepicker\s*\{\s*display:\s*flex/);
  });

  it('o label do select e o input do datepicker esticam (flex: 1, min-inline-size: 0)', () => {
    expect(css).toMatch(
      /\.campo \.p-select-label,\s*\.campo \.p-datepicker-input\s*\{\s*flex:\s*1 1 auto;\s*min-inline-size:\s*0/,
    );
  });

  it('o host raiz do Angular é block — a largura da página é a viewport, não a do conteúdo', () => {
    expect(css).toMatch(/app-root\s*\{\s*display:\s*block/);
  });

  it('a cadeia da tabela pode encolher: .conteudo, .tabela-responsiva, p-table e .p-datatable têm min-inline-size: 0', () => {
    expect(appCss).toMatch(/\.conteudo\s*\{[^}]*min-inline-size:\s*0/);
    expect(css).toMatch(/\.tabela-responsiva,\s*p-table,\s*\.p-datatable\s*\{\s*min-inline-size:\s*0/);
    expect(css).toMatch(/\.tabela-responsiva\s*\{[^}]*overflow:\s*auto/);
    expect(css).not.toMatch(/body\s*\{[^}]*overflow-x:\s*hidden/);
  });

  it('as células viram cartões sem manter as larguras percentuais da tabela', () => {
    expect(css).toMatch(/\.tabela-responsiva \.tabela-principal td\s*\{\s*inline-size:\s*auto/);
  });

  it('o cabeçalho da tabela pode quebrar entre palavras (nada de nowrap no th)', () => {
    const regraTh = /\.tabela-principal th\s*\{[^}]*\}/.exec(css)?.[0] ?? '';
    expect(regraTh).not.toContain('white-space: nowrap');
    expect(regraTh).toContain('white-space: normal');
  });

  it('as larguras das colunas somam 100% e preservam espaço para os dados', () => {
    const usuarios = largurasColunas(css, 'tabela-usuarios');
    const notificacoes = largurasColunas(css, 'tabela-notificacoes');
    const enderecos = largurasColunas(css, 'tabela-enderecos');
    expect(usuarios).toHaveLength(6);
    expect(notificacoes).toHaveLength(8);
    expect(enderecos).toHaveLength(7);
    for (const larguras of [usuarios, notificacoes, enderecos]) {
      expect(larguras.reduce((soma, largura) => soma + largura, 0)).toBe(100);
    }
    expect(notificacoes[1]).toBeGreaterThanOrEqual(23); // E-mail
    expect(notificacoes[2]).toBeGreaterThanOrEqual(6); // Ano
    expect(notificacoes[4]).toBeGreaterThanOrEqual(11); // Tentativas
    expect(notificacoes[5]).toBeGreaterThanOrEqual(15); // Enviado em
    expect(notificacoes[7]).toBeGreaterThanOrEqual(14); // Ações
  });

  it('mantém células de ações como table-cell e aplica flex apenas ao conteúdo', () => {
    for (const template of templatesAcoes) {
      expect(template).not.toMatch(/<td[^>]*class="acoes-linha"/);
      expect(template).toMatch(/<td data-label="Ações">[\s\S]*?<div class="acoes-linha">/);
    }
  });
});

describe('CadastroUsuario (select e datepicker renderizados)', () => {
  function configurar() {
    TestBed.configureTestingModule({
      imports: [CadastroUsuario],
      providers: [provideRouter([]), provideHttpClientTesting(), MessageService],
    });
    const fixture = TestBed.createComponent(CadastroUsuario);
    fixture.detectChanges();
    return { fixture, elemento: fixture.nativeElement as HTMLElement };
  }

  it('o select de Gênero renderiza o label "Selecione" inteiro e a seta, lado a lado', () => {
    const { elemento } = configurar();
    const rotulo = elemento.querySelector('.campo .p-select-label');
    expect(rotulo?.textContent?.trim()).toBe('Selecione');
    expect(elemento.querySelector('.campo .p-select-dropdown')).not.toBeNull();
  });

  it('o datepicker renderiza o input com o placeholder e o botão de calendário', () => {
    const { elemento } = configurar();
    const input = elemento.querySelector('.campo .p-datepicker-input') as HTMLInputElement | null;
    expect(input?.getAttribute('placeholder')).toBe('dd/mm/aaaa');
    expect(elemento.querySelector('.campo .p-datepicker-dropdown')).not.toBeNull();
  });

  it('com o CSS global injetado, os hosts ficam em linha (display flex), não empilhados', () => {
    const { fixture, elemento } = configurar();
    const estilo = document.createElement('style');
    estilo.textContent = readFileSync(join(process.cwd(), 'src/styles.css'), 'utf8');
    document.head.appendChild(estilo);
    try {
      fixture.detectChanges();
      const select = elemento.querySelector('.campo > p-select') as HTMLElement;
      const datepicker = elemento.querySelector('.campo > p-datepicker') as HTMLElement;
      expect(getComputedStyle(select).display).toBe('flex');
      expect(getComputedStyle(datepicker).display).toBe('flex');
    } finally {
      estilo.remove();
    }
  });
});
