# Fase 2.2 — desenho e dependências

Este documento registra o desenho proposto. Aportes, aplicações iniciais, pagamentos de reembolso e estornos foram iniciados. Ajuste de abertura, snapshots de fechamento e demais lacunas identificadas ainda precisam ser implementados.

## Dependências existentes

A Fase 2.1 está em alterações locais na branch atual. A API autoriza por associação do usuário à empresa e reserva alterações aos papéis Owner e Admin. Eventos de inativação são preservados ao reativar um sócio; ciclos anteriores já apagados antes da migration não podem ser recuperados. A inexistência de usuário vinculado ao sócio deve continuar permitida.

## Garantias necessárias

- Toda operação financeira confirmada deve ser transacional, com registros imutáveis e estornos explícitos. Não reutilizar ou apagar registros originais.
- Identificadores de idempotência devem ser únicos por empresa e operação. Uma repetição com os mesmos dados deve retornar o resultado original; a mesma chave com dados diferentes deve ser rejeitada. A verificação e a gravação precisam ser atômicas.
- Pagamentos concorrentes de uma obrigação precisam ser serializados por obrigação ou protegidos por concorrência otimista com nova validação do saldo. A restrição deve impedir tanto pagamentos acima do saldo quanto duplicação de saída de caixa.
- Relacionamentos entre registros financeiros, empresa e sócio precisam ser garantidos no banco com chaves compostas ou restrições equivalentes, além de verificações na API.
- Valores monetários devem usar decimal com precisão e escala explícitas; valores com mais casas decimais que a moeda aceita precisam ser rejeitados, não arredondados silenciosamente.
- Um aporte integralizado gera uma única entrada de caixa na mesma transação. O estorno gera um registro compensatório e exige motivo, autorização e verificação de referências históricas.
- Uma aplicação paga pelo sócio cria uma obrigação na mesma transação e não movimenta caixa nem capital. Cada liquidação cria uma saída de caixa, sem registrar novamente a despesa.
- O saldo é derivado das movimentações válidas. Ajuste de abertura é operação explícita auditada e não é receita ou capital.
- Participações históricas dependem da data efetiva e devem preservar snapshots usados em futuros fechamentos. Não permitir estorno que invalide fechamento consolidado sem procedimento de ajuste.

## Integração futura

Referências de origem e vínculos únicos devem permitir integração com compras, estoque, patrimônio e comprovantes sem duplicar movimentações. Compra de estoque não é automaticamente custo de mercadoria vendida; equipamento não é necessariamente despesa imediata. Capital não é receita, reembolso não é despesa adicional e reserva gerencial não é saída financeira.

## Validação necessária

Executar testes de domínio e integração em SQL Server real, incluindo repetição de requisição, concorrência entre liquidações, isolamento multiempresa, estorno e aplicação de migrations em banco limpo. O comando local `node scripts/test-local.mjs` fornece container descartável. Validar também builds, interface e fluxos manuais antes de declarar a fase pronta.
