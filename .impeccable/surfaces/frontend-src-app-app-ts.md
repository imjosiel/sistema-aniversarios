---
version: 1
slug: "frontend-src-app-app-ts"
primary_target: "frontend/src/app/app.ts"
related_targets: ["frontend/src/app/features/usuarios/pages/lista-usuarios.ts","frontend/src/app/features/notificacoes/pages/notificacoes.ts","frontend/src/app/features/auth/pages/login.ts"]
---

Scope: authenticated web app shell (login, usuários, notificações). Mode: Operate.

Audience: administrador/operador e avaliador técnico. Job: cadastrar usuários/endereços, conferir o histórico e disparar/reprocessar notificações. Action principal: chegar rapidamente à lista de usuários e ao status das notificações. Constraints: português, JWT, 16+, e-mail único, endereço principal, Outbox/RabbitMQ. Prova: seed de aniversariante do dia e e-mail entregue no Mailpit.

## Direction contract

THESIS: Um painel de operação com densidade de ferramenta e hierarquia de produto: a navegação some até o login, depois vira uma trilha índigo fixa que enquadra tabelas, filtros e estados sem competir com eles. Recusa o painel SaaS genérico de cards iguais e o dashboard escuro sem informação.

OWN-WORLD: Índigo profundo no rail, canvas claro quente, superfícies brancas com borda fria, acento amarelo/âmbar apenas em ação primária e estado de atenção; tipografia sans única com escala curta (1.125–1.2), numerais tabulares nas tabelas, cantos 12–16px, sombra suave com offset. Sem violeta/lavanda: a referência lilás é traduzida para azul-frio/índigo claro. O "glass" do login é um painel translúcido contido sobre fundo índigo com textura sutil, não decoración em todas as telas.

STORY: O usuário entende onde está em um olhar: rail = áreas, cabeçalho = tarefa, filtros = escopo, tabela = resultado, chips = estado. A ação principal fica no topo da área de trabalho; erros e vazios explicam o próximo passo.

FIRST VIEWPORT: Após login, 1440x900: rail índigo à esquerda com marca, Usuários, Notificações e Sair; cabeçalho com título, contadores e botão "Novo usuário" em âmbar; filtros em uma linha compacta; tabela com cabeçalhos fixos, linhas alternadas sutis, chips de gênero/status e ações alinhadas à direita. A assinatura é a trilha de progresso: a etapa ativa do wizard e o status da notificação usam o mesmo vocabulário de passos.

FORM: Pinned pela escolha do usuário — seed: none (pinned) — "Mesclar referências (recomendado): sidebar índigo escura + canvas claro, cards lilás/amarelo e login glass contido (referências 1-4)". A parte lilás é traduzida para índigo claro/azul-frio por ser ban do Taste Skill.

FINISH: unreviewed and undocumented is unfinished; this build ends with the finish review, the verdict, DESIGN.md, and every shipping raster carrying its provenance.
