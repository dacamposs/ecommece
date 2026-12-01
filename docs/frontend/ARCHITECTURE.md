# Arquitetura

As rotas de empresa usam `AppShell`, que consulta a lista de empresas autorizadas antes de montar a página e remonta a árvore ao trocar de empresa. A API continua responsável pela autorização. O cliente em `shared/api` centraliza cookies, CSRF e tratamento de respostas. As páginas legadas recebem esse cliente como dependência. Padrões visuais genéricos ficam em `design-system`; regras e mapeamentos de negócio ficam nas páginas ou features. O projeto ainda não tem cache compartilhado nem cancelamento centralizado de requisições.
