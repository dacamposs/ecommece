# Testes

`dotnet test CommerceManager.slnx` requer `COMMERCE_TEST_CONNECTION` apontando para banco SQL Server exclusivo de testes, que será criado/migrado pela suíte. Não use bancos existentes ou compartilhados. O teste cobre registro, login, CSRF, duas empresas, papel do criador, acesso e alteração entre empresas, logout e health checks. O CI prepara um container dedicado e executa migrations por meio do teste. A execução local depende do Docker, de rede para obter a imagem e de recursos suficientes.

A suíte ainda deve evoluir com testes concorrentes, falhas transacionais, segurança aprofundada e testes ponta a ponta. O CI não substitui validação manual da interface.

## Validação local em 26/11/2026

- Build Release, verificação de formatação, lint e build do frontend passaram.
- Dois testes de integração passaram em banco SQL Server novo e isolado; cobrem autenticação, cookies, CSRF, limitação de tentativas, bloqueio de conta, duas empresas, autorização, validação, auditoria, health checks e OpenAPI.
- Um Chrome headless com perfil isolado percorreu cadastro, login, criação e seleção de duas empresas, edição, logout, novo login e persistência; foi verificado o tamanho de tela de 390 px. Esse roteiro foi executado localmente e ainda não integra o CI.
- O modelo não apresentou migrations pendentes e o script SQL idempotente foi gerado. A execução repetida de migration já aplicada foi verificada em banco de teste.
- As consultas NuGet e npm não apontaram vulnerabilidades conhecidas nas dependências na data da verificação.
- O Compose da aplicação foi inspecionado e possui volume persistente. Os dados sobreviveram ao reinício de um container isolado de teste. A recriação do container da aplicação com o volume ainda não foi exercitada; o container e os dados do usuário foram preservados.
- O GitHub Actions está configurado, mas não foi executado no GitHub; a branch local ainda não possui commits. A abertura do Chrome pelo F5 e a avaliação visual no VS Code dependem de confirmação na estação do usuário.

