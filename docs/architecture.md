# Arquitetura

Monólito modular com API ASP.NET Core 10 independente da interface React. A fundação contém Identity e Companies no mesmo projeto; os demais domínios ainda não foram implementados. SQL Server e EF Core fornecem integridade relacional. A criação de empresa, associação do proprietário e auditoria são salvas na mesma transação do `SaveChanges`.

A empresa ativa é representada no endereço da interface; a API verifica a associação ao usuário em cada leitura e escrita por identificador. Não há filtro global como única proteção. O papel inicial é Owner; alterações exigem Owner ou Admin. A API usa cookie HttpOnly/Secure/SameSite Strict e token antifalsificação nas operações mutáveis. Endpoints de autenticação têm limitação por IP e bloqueio de conta pelo Identity.

A auditoria inicial registra ator, empresa, ação e instante para criação e alteração de empresa, sem dados sensíveis. Ainda não captura valores anteriores ou alterações de identidade. O projeto não está pronto para publicação sem validação de segurança, testes e configuração de proteção de chaves Data Protection compartilhadas e persistentes.
