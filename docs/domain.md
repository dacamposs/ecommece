# Domínio

Fase 1: usuário Identity, empresa, configurações iniciais (moeda e fuso), associação usuário-empresa com papel e auditoria. O criador recebe o papel Owner. Empresas podem existir sem sócios. Identificadores de empresas são sempre verificados contra a associação do usuário autenticado.

Domínios planejados, não implementados: Partners, Catalog, Purchasing, Inventory, Manufacturing, Sales, Finance e Reporting. Pedidos surpresa só devem baixar estoque após a composição real, atomicamente; custo e margem permanecem pendentes até então. Valores e quantidades futuros devem usar decimal; históricos financeiros e de estoque não devem sofrer exclusões em cascata.
