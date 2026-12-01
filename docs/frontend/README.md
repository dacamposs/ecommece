# Frontend

A aplicação utiliza React, TypeScript, React Router e Vite. As rotas de empresa usam `src/frontend/src/app/AppShell.tsx`; os tokens ficam em `src/frontend/src/design-system/tokens.css` e o cliente HTTP em `src/frontend/src/shared/api/client.ts`. Os módulos legados ainda estão em `src/frontend/src`.

## Executar

Em `src/frontend`, execute `npm ci` e `npm run dev`. Os comandos de verificação são `npm run build`, `npm run lint` e `npm test`. O catálogo parcial está em `/design-system` somente em desenvolvimento.

Para depurar no VS Code, use **CommerceManager: projeto completo**. A preparação aguarda o SQL Server e aplica as migrations existentes. Para confiar no certificado de desenvolvimento ao acessar a API diretamente, execute `dotnet dev-certs https --trust`. O banco local e seus dados são preservados ao encerrar o debug.

## Situação da migração

O painel usa dados reais de caixa e alertas. Produtos, insumos, histórico de movimentações e alertas usam padrões compartilhados de tabela; a busca de produtos é local sobre a resposta integral da API, cujo contrato não oferece paginação. O shell aguarda a lista de empresas autorizadas antes de renderizar a página e remonta a árvore ao trocar de empresa. O backend continua responsável por autorização e isolamento.

A migração está em andamento. Faltam componentes e templates previstos, migração das demais páginas, cobertura dos fluxos de negócio e validações abrangentes de acessibilidade e responsividade. Não há cache compartilhado nem cancelamento centralizado de requisições. Consulte [arquitetura](ARCHITECTURE.md), [catálogo](COMPONENT_CATALOG.md) e [checklist](FRONTEND_CHECKLIST.md).

As telas de estoque e compras passaram a usar tabelas compartilhadas para lotes, contagens, movimentações e compras, mantendo os formulários e operações existentes. As consultas iniciais ignoram respostas após desmontagem da página e não apresentam falhas como listas vazias.
A lista de sócios usa o mesmo padrão de tabela e aplica o filtro pela API. Respostas de filtros anteriores são ignoradas quando o usuário altera a seleção.

A autenticação usa layout próprio, `autocomplete` e prevenção de envios simultâneos. Após login/cadastro, uma empresa autorizada é aberta automaticamente; com várias, a seleção é explícita. Em caso de falha na consulta, a seleção oferece nova tentativa. O shell ainda usa o seletor anterior para trocar de empresa e os formulários legados ainda não possuem proteção compartilhada para alterações não salvas. As máscaras especializadas e sua normalização ainda precisam ser implementadas e validadas antes de serem adotadas; não substitua os campos atuais por componentes que alterem contratos ou precisão.

O catálogo de produtos usa uma apresentação centrada na lista, indicadores calculados dos registros carregados e formulário de cadastro ou edição sob demanda. Os mesmos padrões de painel e formulário também atendem ao cadastro de insumos. A pesquisa continua local sobre a resposta integral da API.

Quando a conta não possui empresas, a seleção exibe o painel zerado com acesso ao cadastro da primeira empresa. Após criar a empresa, o usuário acessa o painel com dados reais.

O cadastro de empresa abre em um diálogo e permite incluir sócios e seus aportes iniciais. A empresa e os aportes são gravados juntos; diante de uma resposta indeterminada, o usuário deve consultar as empresas antes de repetir o cadastro.
