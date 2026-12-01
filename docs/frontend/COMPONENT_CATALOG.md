# Catálogo de componentes

- `PageHeader`, `MetricCard`, `EmptyState` e `LoadingState`: `patterns.tsx`.
- `DataTable`, `FilterBar` e `StatusBadge`: `DataTable.tsx`. A tabela é controlada pelo consumidor; não simula paginação no servidor. Pesquisa de produtos é local sobre os dados retornados integralmente pelo contrato atual.
- `PhoneInput` (`shared/inputs/PhoneInput.tsx`): entrada controlada para telefone; aplica a apresentação `(DD) 99999-9999` a até 11 dígitos e preserva números internacionais, de acordo com o contrato de cadastro. A validação do número permanece responsabilidade do consumidor e do servidor.
- `CurrencyInput` (`shared/inputs/CurrencyInput.tsx`): entrada monetária controlada em centavos inteiros, com apresentação pt-BR na moeda selecionada e limite explícito; o consumidor valida e converte para o contrato da API.
- Controles nativos recebem estilos globais. Componentes de diálogo, drawer e os demais controles avançados ainda não foram implementados como componentes compartilhados.

O catálogo interativo em `/design-system` ainda é parcial e usa exemplos fictícios apenas para documentação.
