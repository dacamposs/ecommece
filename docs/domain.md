# Domínio

Fase 1: usuário Identity, empresa, configurações iniciais (moeda e fuso), associação usuário-empresa com papel e auditoria. O criador recebe o papel Owner. Empresas podem existir sem sócios. Identificadores de empresas são sempre verificados contra a associação do usuário autenticado.

Vendas e relatórios completos permanecem planejados. Sócios, financeiro inicial, catálogo, compras, estoque e produção estão implementados conforme descrito abaixo. Pedidos surpresa só devem baixar estoque após a composição real, atomicamente; custo e margem permanecem pendentes até então. Valores e quantidades futuros devem usar decimal; históricos financeiros e de estoque não devem sofrer exclusões em cascata.

## Gestão de sócios (Fase 2.1)

Cada sócio pertence a uma empresa e é independente de usuários. CPF ou CNPJ é opcional, validado e armazenado somente com dígitos; entre sócios ativos, é único por empresa. A mesma pessoa pode constar em empresas diferentes. Inativação exige data de saída não anterior à entrada e aceita motivo; reativação remove a data e o motivo atuais, preservando os dados cadastrais e os eventos de inativação em histórico separado. O histórico pode ser consultado em `GET /api/companies/{companyId}/partners/{id}/deactivations`, com a mesma autorização de leitura. Para sócios já inativos ao aplicar a migration, a data e o motivo atuais são recuperados; o responsável é marcado `legacy-unknown` e a data do registro corresponde à última atualização disponível, que pode não ser a data exata da inativação. Ciclos anteriores já apagados não podem ser recuperados. Não há exclusão física.

As rotas autenticadas são `GET` e `POST /api/companies/{companyId}/partners`, `GET` e `PUT /api/companies/{companyId}/partners/{id}`, e `PATCH` nos sufixos `deactivate` e `reactivate`. A listagem aceita `active=true` ou `active=false`. A API verifica a associação à empresa e exige Owner ou Admin para alterações; IDs fora da empresa autorizada retornam 404. A entidade BusinessPartner registra dados cadastrais, situação e timestamps, com chave estrangeira restritiva e índice único filtrado.

Participação será calculada proporcionalmente ao capital efetivamente integralizado, considerando datas efetivas e preservando os percentuais dos fechamentos históricos. Não há percentuais manuais ou fictícios. Compras ou despesas pagas pelo sócio com recursos pessoais gerarão obrigação de reembolso, vinculada ao credor, origem e comprovante, sem constituir aporte, alterar participação, duplicar despesa ou gerar movimentação fictícia no caixa. A fase 2.2 deverá tratar vencimento, pagamentos parciais, saldos, prevenção de duplicidade, liquidação real e histórico; o recebimento de mercadorias pertence ao módulo de compras. Aportes, reembolsos e cálculo de participação estão implementados conforme as seções seguintes.

## Aportes integralizados

Na empresa, acesse **Capital e aportes**, selecione um sócio ativo e informe valor, data efetiva e descrição. A operação cria um aporte e uma entrada de caixa de aportes na mesma transação do EF Core. `POST /api/companies/{companyId}/contributions` exige `operationId` (UUID), `partnerId`, `amount`, `effectiveDate`, `description` e `reference` opcional. A repetição da mesma chave e dados retorna o aporte existente; dados diferentes retornam 409. A unicidade da chave e da entrada por aporte é garantida no SQL Server. Consultas: `GET /contributions`, `GET /contributions/{id}` e `GET /contributions/summary?asOf=AAAA-MM-DD`, sob o mesmo prefixo da empresa. O resumo calcula capital e participação pela data efetiva; o valor de caixa exibido representa apenas entradas por aportes, pois o controle completo de caixa ainda não existe. Não há exclusão ou edição de aportes; é possível registrar estorno com motivo e data, preservando o original. Fechamentos históricos ainda não foram implementados.

## Aplicações iniciais e reembolsos

Em **Aplicações e reembolsos**, uma aplicação registra categoria e natureza econômica. Pagamento pela empresa representa saída do caixa; pagamento por recursos de sócio cria um compromisso de reembolso sem alterar o capital ou o caixa. A obrigação é representada pela própria aplicação vinculada ao sócio. Pagamentos parciais ou integrais são registros separados; o saldo pendente deriva do valor original menos os pagamentos. Pagamentos não criam uma nova despesa. Compra de estoque não é automaticamente custo da mercadoria vendida, e capital não é receita.

A API usa `GET` e `POST /api/companies/{companyId}/expenditures`, `GET /expenditures/cash` e `GET` e `POST /expenditures/{id}/settlements` no mesmo prefixo. Registros exigem UUID de operação; repetição de pagamento com os mesmos dados retorna o registro existente. As gravações de aplicações e pagamentos são serializadas por empresa usando bloqueio transacional no SQL Server; índices únicos preservam a chave de operação. Os dados são identificados por empresa e não há rota de exclusão ou edição. O caixa é calculado das entradas de aportes menos aplicações pagas pela empresa e pagamentos de reembolso efetivos até a data corrente; não há saldo inicial independente ou outros tipos de movimento. O extrato pode ser consultado por período. A saída pode resultar em saldo negativo: ainda não existe política de bloqueio por saldo. Valores pendentes não são saídas realizadas.

Estornos de aportes e pagamentos e cancelamentos de aplicações são registrados com data e motivo; uma aplicação com pagamentos ativos exige o estorno prévio desses pagamentos. O histórico original é preservado. Anexos e snapshots de fechamento permanecem pendentes. Compras e estoque possuem a integração descrita na seção da Fase 3.

## Financeiro unificado

A navegação principal usa **Financeiro → Movimentações** para aportes adicionais, aplicações pagas pela empresa ou sócios, liquidações e ajuste de abertura. O formulário de sócio permite informar capital inicial integralizado opcional; quando positivo, sócio, aporte e entrada são gravados na mesma transação. A chave `operationId` enviada pelo formulário torna o cadastro repetível sem duplicação; clientes antigos sem essa chave permanecem compatíveis, mas não têm essa garantia. Nenhum aporte retroativo é criado para sócios existentes.

O ajuste de abertura representa saldo comprovado ainda não lançado, não receita nem capital. A operação é única por empresa, exige motivo e não verifica automaticamente se o valor já foi incluído por outro lançamento; o usuário deve evitar dupla contagem. Capital e participação permanecem derivados dos aportes. Obrigações pendentes não entram no saldo até o pagamento. As rotas antigas são mantidas para compatibilidade.

Os estornos possuem restrições de banco que vinculam a origem à mesma empresa, para aportes, aplicações e liquidações. A migration `ReversalSourceIntegrity` valida também estornos existentes antes de estabelecer as chaves estrangeiras; se houver dados inconsistentes, ela falha sem apagá-los, exigindo investigação.

## Fase 3 — catálogo, compras e estoque

O catálogo mantém produtos, categorias, fornecedores, associações entre produtos e fornecedores e unidades. O SKU é único por empresa; unidades da mesma dimensão podem ser convertidas, sem conversão entre massa e volume. Produtos e fornecedores podem ser inativados, preservando seu histórico. Os tipos incluem revenda, fabricado, insumo, embalagem, kit e composição variável.

Uma compra começa em rascunho, sem movimentar estoque ou caixa. Na confirmação, pode criar uma obrigação de reembolso ao sócio, vincular um lançamento financeiro existente ou criar parcelas a pagar pela empresa. Parcelas possuem vencimento e admitem pagamentos parciais. O caixa é movimentado apenas pelo pagamento efetivo; uma despesa preexistente vinculada não é lançada novamente. O extrato financeiro permite acessar a compra de origem.

Recebimentos parciais ou totais geram lotes e movimentos de entrada, com custo de aquisição rateado e histórico. Quantidade superior ao saldo do pedido é recusada. O estorno de recebimento preserva o registro original e somente é permitido para lotes ainda não consumidos, respeitando a ordem temporal. Para cancelar uma compra, primeiro devem ser estornados os recebimentos e pagamentos ativos; lançamento financeiro preexistente é desvinculado e preservado. Obrigações criadas pela própria compra são estornadas junto ao cancelamento.

O estoque é mantido por empresa e lote. Saídas normais usam PEPS, não consomem lotes vencidos e não permitem saldo negativo. Ajustes e contagens registram motivo, custo de entrada e lotes consumidos; perdas e descartes podem identificar inclusive lotes vencidos. As operações usam transações, chaves de idempotência e bloqueio por empresa para proteger atualizações concorrentes. Recebimentos retroativos anteriores a movimentos posteriores do mesmo produto são recusados.

## Produção, kits e precificação

Fichas técnicas versionadas definem rendimento, componentes, unidades e perdas previstas. Ordens de produção e montagem de kits preservam a versão utilizada, permitem estimar consumo e custo e registram o consumo efetivo de lotes e o lote acabado com custo realizado. A confirmação é atômica e exige estoque suficiente; mão de obra e embalagens de envio não são adicionadas automaticamente.

A precificação distingue custo histórico dos lotes, custo médio ponderado de referência, custo de reposição e custo estimado ou realizado de produção. Margem, markup e sugestões consideram parâmetros de margem, taxas e tributos. Alterações de preço exigem confirmação e mantêm histórico. Alertas internos abrangem estoque baixo, reposição, validade, aumento de custo e margem; a atualização é solicitada na tela de alertas e não envia notificações externas.

Vendas, devoluções, pedidos de composição variável, notificações externas e snapshots de fechamento não fazem parte desta fase. Não há estorno genérico de produção ou de ajuste de estoque; o estorno implementado é o de recebimento elegível.
