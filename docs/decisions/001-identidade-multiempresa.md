# ADR 001: identidade e isolamento

Usar ASP.NET Core Identity com cookie de primeira parte e token antifalsificação. A associação UserCompany tem chave composta e papel por empresa. Toda consulta e alteração de empresa verifica explicitamente a associação autenticada; o identificador presente na URL é apenas uma seleção solicitada pelo cliente. Um SaveChanges grava empresa, configurações, associação e auditoria atomicamente. Não há permissões granulares nesta fase.
