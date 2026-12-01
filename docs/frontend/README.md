# Frontend

A aplicação usa React, TypeScript, React Router e Vite. O shell das rotas de empresa está em `src/frontend/src/app/AppShell.tsx`; os tokens estão em `src/frontend/src/design-system/tokens.css`. Os módulos existentes continuam em `src/frontend/src` e consomem a função de API fornecida por `App.tsx`.

## Executar

Em `src/frontend`, execute `npm ci` e `npm run dev`. Verificações disponíveis: `npm run build`, `npm run lint` e `npm test`.

## Diagnóstico e próximos passos

As páginas existentes são empresas, configurações, sócios, aportes, aplicações, movimentações, produtos, insumos, categorias, fornecedores, compras, estoque, produção, precificação e alertas. A interface anterior usa controles nativos, estilos globais e componentes de página grandes; não há biblioteca de componentes, cliente de cache nem catálogo. Os contratos existentes e a autenticação por cookie/CSRF permanecem em uso.

A fundação visual e o shell são uma migração inicial, não um Design System completo. Faltam os componentes e templates compartilhados, catálogo de desenvolvimento, indicadores reais no dashboard, migração das telas e padronização de estados, formulários e dados. Não há testes suficientes de acessibilidade, responsividade, fluxos ou isolamento multiempresa. O seletor navega para a raiz da empresa e remonta a página, mas não cancela requisições anteriores nem substitui autorização do backend. As telas de seleção e cadastro de empresa ainda estão fora do shell. Não foram implementadas permissões de navegação específicas por módulo.

Antes de prosseguir, inventariar os contratos e testes de cada fluxo, extrair a comunicação da API de `App.tsx`, criar os padrões compartilhados e migrar dashboard, produtos e caixa como pilotos. Não criar telas ou indicadores sem suporte real no backend.

## Evolução atual

O painel inicial consulta os contratos existentes de caixa e alertas, sem dados fictícios. O cliente HTTP está em `src/frontend/src/shared/api/client.ts`; os padrões iniciais `PageHeader`, `MetricCard`, `EmptyState` e `LoadingState` estão em `src/frontend/src/design-system/patterns.tsx`. O catálogo inicial está disponível em `/design-system` somente com o servidor Vite em desenvolvimento. Ele ainda não cobre todos os componentes e estados previstos.

Para depurar no VS Code use **CommerceManager: projeto completo**. A preparação aguarda SQL Server com `sqlcmd` antigo ou versão 18 e aplica as migrations existentes. O proxy usa HTTPS local; para confiar no certificado de desenvolvimento ao acessar diretamente a API, execute `dotnet dev-certs https --trust`. O SQL Server local permanece em execução após o debug e seus dados são preservados.

Produtos, insumos e hist?rico de movimenta??es usam a tabela compartilhada. O shell aguarda a lista de empresas autorizadas antes de renderizar a p?gina. A busca de produtos ? local sobre a resposta integral da API; n?o h? pagina??o de servidor nesse contrato.
