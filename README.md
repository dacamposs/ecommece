# CommerceManager

Fundação de uma plataforma de gestão comercial multiempresa: API ASP.NET Core 10, EF Core/SQL Server e interface React/TypeScript. O nome é técnico e provisório. A Fase 1 está em desenvolvimento e não deve ser publicada antes das validações e definições descritas em `docs/`.

## Requisitos

.NET 10 SDK, Node.js 24, Docker com Compose e acesso ao NuGet/npm. SQL Server Linux em container exige plataforma x86-64 suportada; para Apple Silicon consulte [ambientes](docs/environments.md). O container usa SQL Server Developer, sujeito à licença correspondente.

## Desenvolvimento local (macOS/Linux)

1. Copie `infra/.env.example` para `infra/.env`; escolha uma senha forte para `MSSQL_SA_PASSWORD` e uma porta local livre para `SQL_PORT`. Confirme e aceite a licença do SQL Server e mantenha o arquivo privado. Inicie somente o banco deste projeto:

   ```sh
   docker compose --env-file infra/.env -f infra/compose.yaml up -d
   ```

   O volume do Compose preserva os dados. Não use comandos que removam volumes para reiniciar o serviço.

2. Em um terminal, configure a conexão com os mesmos valores, sem versioná-los; mantenha a senha fora do histórico do shell. Substitua a porta e informe a senha quando solicitado:

   ```sh
   read -rs SQL_PASSWORD; echo
   export ConnectionStrings__CommerceManager="Server=127.0.0.1,PORTA_ESCOLHIDA;Database=CommerceManagerDev;User Id=sa;Password=${SQL_PASSWORD};Encrypt=True;TrustServerCertificate=True"
   unset SQL_PASSWORD
   dotnet tool restore
   dotnet restore CommerceManager.slnx
   dotnet tool run dotnet-ef database update --project src/backend/CommerceManager.Api
   dotnet dev-certs https --trust
   dotnet run --project src/backend/CommerceManager.Api --launch-profile https
   ```

   A conexão com certificado confiado pelo cliente (`TrustServerCertificate=True`) é somente para desenvolvimento local. Não a reutilize em ambientes remotos. Migrations não são executadas automaticamente ao iniciar a API.

3. Em outro terminal:

   ```sh
   cd src/frontend
   npm ci
   npm run dev
   ```

   Abra o endereço exibido pelo Vite em `localhost`. O proxy local encaminha `/api` para `https://localhost:7246`. Cadastre usuário e empresas. A senha exige pelo menos 12 caracteres, maiúsculas, minúsculas, número e símbolo. A seleção da empresa fica na URL e é novamente autorizada pela API a cada operação.

API OpenAPI de desenvolvimento: `https://localhost:7246/openapi/v1.json`. Health checks: `/health/live` e `/health/ready`.

## Testes

Para testes locais, execute `node scripts/test-local.mjs` com Docker em execução e a licença do SQL Server Developer aceita. O comando cria um container descartável e limpo para cada execução, sem exigir configuração de banco por branch. Para executar `dotnet test` diretamente, use um servidor SQL descartável e exclusivo de testes, configure `COMMERCE_TEST_CONNECTION` e defina `COMMERCE_TEST_DISPOSABLE_SERVER=1`; o teste de atualização cria um banco adicional nesse servidor descartável. Nunca use desenvolvimento, homologação ou produção. A interface é verificada com `npm ci`, `npm run lint` e `npm run build` em `src/frontend`.

O CI foi configurado em `.github/workflows/ci.yml`; sua execução no GitHub ainda depende de push e disponibilidade do runner. Não há deploy remoto automático. Consulte [arquitetura](docs/architecture.md), [testes](docs/testing.md), [ambientes](docs/environments.md) e [publicação](docs/deployment.md).

## Depurar tudo no VS Code

Abra a pasta raiz no VS Code e instale a extensão **C#** da Microsoft. São necessários Node.js 24, .NET 10, Docker Compose e Google Chrome. Execute `npm ci` em `src/frontend`, `dotnet tool restore` na raiz e `dotnet dev-certs https --trust` uma vez.

Em **Executar e Depurar**, selecione **CommerceManager: projeto completo** e pressione **F5**. Se `infra/.env` ainda não existir, a tarefa de preparação pede no terminal a aceitação da licença do SQL Server Developer. Após a confirmação, ela cria o arquivo local com uma senha aleatória e uma porta local disponível. Se já existir, o arquivo é preservado e deve conter `ACCEPT_EULA=Y`, `MSSQL_SA_PASSWORD` e `SQL_PORT` válidos. A tarefa prepara a conexão do debug em `.vscode/connection.local.json`; ambos os arquivos ficam fora do Git e contêm a senha em texto simples, portanto proteja o acesso ao seu usuário e não os compartilhe.

No debug completo e na configuração **CommerceManager: API**, a aplicação e as migrations usam exclusivamente a conexão local gerada para o Compose. Antes de abrir a API, o VS Code compila o backend, inicia o SQL Server, aguarda sua disponibilidade e aplica as migrations no banco `CommerceManagerDev`. Se o banco ainda não existir, o EF Core o cria. Uma falha impede o início da depuração. Fora dessas configurações, a API conserva a precedência normal de variáveis de ambiente e user secrets; não há migrations automáticas em ambientes remotos.

A primeira execução pode demorar para baixar e iniciar a imagem, restaurar a ferramenta EF Core e criar o banco. As portas 7246, 5248 e 5173 precisam estar disponíveis; se a porta SQL escolhida estiver ocupada, escolha outra em `infra/.env`. A opção isolada de frontend não inicia o banco nem a API.
Ao parar a depuração, a API e o Vite são encerrados. O SQL Server permanece em execução, com seu volume preservado; para pará-lo sem remover dados, use `docker compose --env-file infra/.env -f infra/compose.yaml stop`.

