# DESIGN.md — Decisões de design do frontend

Registro curto das decisões visuais do painel de operação (login, usuários,
notificações). A tese segue `.impeccable/direction-body.md`: painel denso de
operação, rail fixo que enquadra tabelas/filtros/estados, cabeçalho = tarefa,
tabela = resultado, chips = estado, ação principal no topo, erros e vazios
explicando o próximo passo. Estrutura, densidade, hierarquia, cantos 12–16px,
numerais tabulares e trilha de etapas são mantidos — só a cor mudou.

## Paleta de referência

| Tom | Hex | Papel |
|---|---|---|
| Escuro | `#051F20` | Rail, login, texto sobre claro |
| Profundo | `#0B2B26` | Hover do rail, ativo do primário |
| Musgo | `#163832` | Item ativo do menu, hover do botão primário |
| Acento | `#235347` | Botão primário, texto secundário, sucesso |
| Sálvia | `#8EB69B` | Acento sobre escuro, bordas, fundos, ícones |
| Claro | `#DAF1DE` | Fundo da aplicação, texto sobre escuro |

Regra: só estes 6 tons + branco (`#FFFFFF`) para superfícies (cartões,
tabelas, campos). O branco é mantido porque dá contraste com o fundo
`#DAF1DE` e mantém as superfícies legíveis. Todo o resto é mistura
(`color-mix()`/opacidade) deles.
Nada de índigo, âmbar, lilás, azul-acinzentado ou bege como cor de marca —
a paleta verde substitui o índigo/âmbar/lilás da direção antiga.

## Onde vive a paleta

- `frontend/src/styles.css` — única fonte de verdade em CSS: tokens
  `--cor-*` (os 6 tons) e `--p-*` (semânticos derivados).
- `frontend/src/app/core/theme/paleta.ts` — espelho testável em TypeScript
  (`PALETA`, `ESCALA_PRIMARIA`, `contraste()`, `EXCECOES_SEMANTICAS`),
  guardado por `paleta.spec.ts`.
- `frontend/src/app/app.config.ts` — preset do PrimeNG Aura via
  `definePreset`: `primary` e `green` (sucesso) usam a escala da paleta;
  `surface` usa tintas da paleta; `red` usa tintas do vermelho de erro.

## Contraste (WCAG, medido)

- `#DAF1DE` sobre `#051F20`: 14,4 · sobre `#0B2B26`: 12,7 · sobre
  `#163832`: 10,7 · sobre `#235347`: 7,3.
- `#051F20` sobre `#DAF1DE`: 14,4 · `#235347` sobre `#DAF1DE`: 7,3.
- `#8EB69B` sobre `#051F20`: 7,6 — mas sobre `#DAF1DE`: 1,9. Por isso a
  sálvia **nunca** é texto pequeno sobre claro; só acento sobre escuro,
  borda, fundo e ícone decorativo.
- `theme-color` do `index.html`: `#051F20` — a primeira tela é o login
  escuro, e a barra do navegador acompanha o rail/login.

## Exceções semânticas (só estados, nunca marca)

- **Erro — `#B42318` (única cor fora da paleta).** Erro precisa ser
  inconfundível com sucesso/atenção; um verde-escuro para erro seria
  ambíguo. Uso somente em texto/ícone/borda de erro e botão `danger`.
- **Sucesso — dentro da paleta (`#235347`).** Tags/toasts `success`
  ("Enviado", "Principal", "Dados salvos").
- **Atenção/info — âmbar/azul padrão do Aura**, somente em tags/toasts de
  estado ("Pendente", avisos, chip de gênero). Não aparecem em superfícies
  nem como acento. O âmbar é mantido porque distingue "Pendente" de
  "Enviado" (verde da paleta); mapear "Pendente" para sálvia/musgo
  confundiria com sucesso.

## O que não muda

Layout, copy, comportamento, rotas, lógica e backend. `prefers-reduced-motion`
e `focus-visible` (3px, `#235347`) são mantidos.
